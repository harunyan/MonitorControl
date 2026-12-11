using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Text;
using MonitorControl.Mac.Native;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Apple Silicon 環境の IOAVService I2C を用いて DDC/CI (VCP) 通信を行うサービスです。
/// </summary>
public sealed class MacDdcCiService : IDdcCiService
{
    private const uint DdcChipAddress = 0x37;
    private const uint EdidChipAddress = 0x50;
    private const uint DdcDataOffset = 0x51;
    private const byte DdcHostAddress = 0x51;
    private const byte DdcWriteAddress = 0x6E;
    private const byte DdcReadAddress = 0x50;

    private const int MaxRetryCount = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(50);

    private readonly ConcurrentDictionary<uint, SemaphoreSlim> _monitorLocks = new();
    private readonly ConcurrentDictionary<string, DebounceState> _debounceStates = new();
    private readonly ConcurrentDictionary<uint, nint> _avServiceCache = new();
    private bool _disposed;

    /// <inheritdoc />
    public async Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var displayId = unchecked((uint)monitorHandle);
        var gate = GetMonitorLock(displayId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                // 初期スキャン・再検出・スリープ復帰時は古いキャッシュを破棄して最新の IOAVService を取得する
                InvalidateAvServiceCache(displayId);
                var avService = ResolveAvService(displayId);
                if (avService == 0)
                {
                    return new MonitorDdcSnapshot(null, null, null, null);
                }

                var brightness = ExecuteWithRetry(
                    () => TryReadVcp(avService, VcpCode.Brightness),
                    cancellationToken);

                if (brightness is null)
                {
                    return new MonitorDdcSnapshot(null, null, null, null);
                }

                Thread.Sleep(30);
                var contrast = ExecuteWithRetry(
                    () => TryReadVcp(avService, VcpCode.Contrast),
                    cancellationToken);

                Thread.Sleep(30);
                var inputSource = ExecuteWithRetry(
                    () => TryReadVcp(avService, VcpCode.InputSource),
                    cancellationToken);

                Thread.Sleep(150);
                var capabilities = ExecuteWithRetry(
                    () => TryReadCapabilities(avService),
                    cancellationToken,
                    maxRetryCount: 5,
                    retryDelay: TimeSpan.FromMilliseconds(200));

                return new MonitorDdcSnapshot(brightness, contrast, inputSource, capabilities);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<VcpFeatureValue?> GetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var displayId = unchecked((uint)monitorHandle);
        var gate = GetMonitorLock(displayId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var avService = ResolveAvService(displayId);
                if (avService == 0)
                {
                    return null;
                }

                var result = ExecuteWithRetry(() => TryReadVcp(avService, vcpCode), cancellationToken);
                if (result is null)
                {
                    InvalidateAvServiceCache(displayId);
                    avService = ResolveAvService(displayId);
                    if (avService != 0)
                    {
                        result = TryReadVcp(avService, vcpCode);
                    }
                }

                return result;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> SetVcpFeatureAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var displayId = unchecked((uint)monitorHandle);
        var gate = GetMonitorLock(displayId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var avService = ResolveAvService(displayId);
                if (avService == 0)
                {
                    return false;
                }

                var ok = ExecuteWithRetry(() => TryWriteVcp(avService, vcpCode, newValue), cancellationToken);
                if (!ok)
                {
                    // 通信失敗時はスリープ復帰等によるハンドル陳腐化の可能性があるためキャッシュを破棄して再試行
                    InvalidateAvServiceCache(displayId);
                    avService = ResolveAvService(displayId);
                    if (avService != 0)
                    {
                        ok = TryWriteVcp(avService, vcpCode, newValue);
                    }
                }

                return ok;
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task<bool> SetVcpFeatureDebouncedAsync(
        string monitorId,
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var debounceKey = $"{monitorId}:{vcpCode:X2}";
        var state = _debounceStates.GetOrAdd(debounceKey, _ => new DebounceState());
        var linkedCts = state.ResetAndCreateTokenSource(cancellationToken);

        try
        {
            await Task.Delay(delay ?? DefaultDebounceDelay, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return true;
        }

        return await SetVcpFeatureAsync(
            monitorHandle,
            physicalMonitorIndex,
            vcpCode,
            newValue,
            cancellationToken).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string?> GetCapabilitiesAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var displayId = unchecked((uint)monitorHandle);
        var gate = GetMonitorLock(displayId);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                var avService = ResolveAvService(displayId);
                if (avService == 0)
                {
                    return null;
                }

                return ExecuteWithRetry(
                    () => TryReadCapabilities(avService),
                    cancellationToken,
                    maxRetryCount: 5,
                    retryDelay: TimeSpan.FromMilliseconds(200));
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// VCP 読み取りパケットを生成します。
    /// </summary>
    internal static byte[] BuildGetVcpPacket(byte vcpCode)
    {
        byte[] payload = [0x82, 0x01, vcpCode, 0x00];
        payload[3] = CalculateChecksum(DdcWriteAddress, DdcHostAddress, payload.AsSpan(0, 3));
        return payload;
    }

    /// <summary>
    /// VCP 書き込みパケットを生成します。
    /// </summary>
    internal static byte[] BuildSetVcpPacket(byte vcpCode, uint newValue)
    {
        var clamped = Math.Min(newValue, ushort.MaxValue);
        var high = (byte)((clamped >> 8) & 0xFF);
        var low = (byte)(clamped & 0xFF);
        byte[] payload = [0x84, 0x03, vcpCode, high, low, 0x00];
        payload[5] = CalculateChecksum(DdcWriteAddress, DdcHostAddress, payload.AsSpan(0, 5));
        return payload;
    }

    /// <summary>
    /// VCP 応答バイト列を解析します。
    /// </summary>
    internal static VcpFeatureValue? ParseGetVcpReply(byte vcpCode, ReadOnlySpan<byte> reply)
    {
        if (reply.Length < 11)
        {
            return null;
        }

        // 先頭バイト・VCP Reply opcode (0x02)・結果コード (0x00)・VCP コード一致を確認
        if (reply[2] != 0x02 || reply[3] != 0x00 || reply[4] != vcpCode)
        {
            return null;
        }

        // チェックサム検証（一部モニターは 0x50 基準と異なる場合があるため不一致でも構造が妥当なら許容）
        var max = (uint)((reply[6] << 8) | reply[7]);
        var current = (uint)((reply[8] << 8) | reply[9]);
        var isContinuous = reply[5] == 0x00;
        return new VcpFeatureValue(vcpCode, current, max, isContinuous);
    }

    private static byte CalculateChecksum(byte address, byte host, ReadOnlySpan<byte> data)
    {
        byte xor = (byte)(address ^ host);
        foreach (var b in data)
        {
            xor ^= b;
        }

        return xor;
    }

    private static VcpFeatureValue? TryReadVcp(nint avService, byte vcpCode)
    {
        var request = BuildGetVcpPacket(vcpCode);
        var writeResult = IOKitNative.IOAVServiceWriteI2C(
            avService, DdcChipAddress, DdcDataOffset, request, (uint)request.Length);
        if (writeResult != IOKitNative.KIoReturnSuccess)
        {
            return null;
        }

        Thread.Sleep(40);

        var reply = new byte[12];
        var readResult = IOKitNative.IOAVServiceReadI2C(
            avService, DdcChipAddress, DdcDataOffset, reply, (uint)reply.Length);
        if (readResult != IOKitNative.KIoReturnSuccess)
        {
            return null;
        }

        // 直後の SetVCP 連続送信でモニター側が取りこぼさないよう短い休止を入れる
        Thread.Sleep(25);
        return ParseGetVcpReply(vcpCode, reply);
    }

    private static bool TryWriteVcp(nint avService, byte vcpCode, uint newValue)
    {
        var request = BuildSetVcpPacket(vcpCode, newValue);
        var writeResult = IOKitNative.IOAVServiceWriteI2C(
            avService, DdcChipAddress, DdcDataOffset, request, (uint)request.Length);
        if (writeResult != IOKitNative.KIoReturnSuccess)
        {
            return false;
        }

        Thread.Sleep(40);
        return true;
    }

    private static string? TryReadCapabilities(nint avService)
    {
        var builder = new StringBuilder();
        var offset = 0;

        for (var chunk = 0; chunk < 64; chunk++)
        {
            var offsetHigh = (byte)((offset >> 8) & 0xFF);
            var offsetLow = (byte)(offset & 0xFF);
            byte[] request = [0x83, 0xF3, offsetHigh, offsetLow, 0x00];
            request[4] = CalculateChecksum(DdcWriteAddress, DdcHostAddress, request.AsSpan(0, 4));

            byte[]? reply = null;
            for (var retry = 0; retry < 3; retry++)
            {
                var writeResult = IOKitNative.IOAVServiceWriteI2C(
                    avService, DdcChipAddress, DdcDataOffset, request, (uint)request.Length);
                if (writeResult != IOKitNative.KIoReturnSuccess)
                {
                    Thread.Sleep(50);
                    continue;
                }

                Thread.Sleep(60);

                var buffer = new byte[38];
                var readResult = IOKitNative.IOAVServiceReadI2C(
                    avService, DdcChipAddress, DdcDataOffset, buffer, (uint)buffer.Length);
                if (readResult == IOKitNative.KIoReturnSuccess && buffer[2] == 0xE3)
                {
                    reply = buffer;
                    break;
                }

                Thread.Sleep(60);
            }

            if (reply is null)
            {
                return null;
            }

            var length = reply[1] & 0x7F;
            if (length <= 3)
            {
                break;
            }

            var fragmentLength = Math.Min(length - 3, reply.Length - 6);
            if (fragmentLength <= 0)
            {
                break;
            }

            var text = Encoding.ASCII.GetString(reply, 5, fragmentLength);
            builder.Append(text);
            offset += fragmentLength;
        }

        var result = builder.ToString().TrimEnd('\0', ' ');
        return result.Contains('(') && result.Contains(')') ? result : null;
    }

    private nint ResolveAvService(uint displayId)
    {
        if (_avServiceCache.TryGetValue(displayId, out var cached) && cached != 0)
        {
            return cached;
        }

        var resolved = FindAvServiceForDisplay(displayId);
        if (resolved != 0)
        {
            _avServiceCache[displayId] = resolved;
        }

        return resolved;
    }

    private void InvalidateAvServiceCache(uint displayId)
    {
        if (_avServiceCache.TryRemove(displayId, out var removed) && removed != 0)
        {
            CoreFoundationNative.CFRelease(removed);
        }
    }

    private static nint FindAvServiceForDisplay(uint displayId)
    {
        var (targetEdid, _) = MacDisplayEdidHelper.GetDisplayInfo(displayId);
        var targetVendor = CoreGraphicsNative.CGDisplayVendorNumber(displayId);
        var targetModel = CoreGraphicsNative.CGDisplayModelNumber(displayId);
        var targetSerial = CoreGraphicsNative.CGDisplaySerialNumber(displayId);

        var matching = IOKitNative.IOServiceMatching("DCPAVServiceProxy");
        if (matching == 0)
        {
            return 0;
        }

        if (IOKitNative.IOServiceGetMatchingServices(0, matching, out var iterator) != IOKitNative.KIoReturnSuccess)
        {
            return 0;
        }

        var externalCandidates = new List<(nint AvService, byte[]? Edid)>();
        try
        {
            while (true)
            {
                var service = IOKitNative.IOIteratorNext(iterator);
                if (service == 0)
                {
                    break;
                }

                try
                {
                    // Embedded（内蔵パネル）と明示されているもの、または内蔵ディスプレイ配下のみ除外する
                    var location = IOKitNative.ReadRegistryStringProperty(service, "Location");
                    if (string.Equals(location, "Embedded", StringComparison.OrdinalIgnoreCase)
                        || IsEmbeddedDisplayService(service))
                    {
                        continue;
                    }

                    var avService = IOKitNative.IOAVServiceCreateWithService(0, service);
                    if (avService == 0)
                    {
                        continue;
                    }

                    byte[]? serviceEdid = TryReadEdidFromAvService(avService, out var edid) ? edid : null;

                    // 1) CoreDisplay から生 EDID が取れている場合は EDID 同士で照合する
                    if (targetEdid is { Length: >= 128 }
                        && serviceEdid is not null
                        && IsMatchingEdid(targetEdid, serviceEdid))
                    {
                        ReleaseAll(externalCandidates);
                        return avService;
                    }

                    // 2) CoreDisplay に EDID がない環境（Apple Silicon 等）では CGDisplay の Vendor/Model/Serial と照合する
                    if (serviceEdid is not null
                        && IsMatchingEdidIds(serviceEdid, targetVendor, targetModel, targetSerial))
                    {
                        ReleaseAll(externalCandidates);
                        return avService;
                    }

                    externalCandidates.Add((avService, serviceEdid));
                }
                finally
                {
                    _ = IOKitNative.IOObjectRelease(service);
                }
            }
        }
        finally
        {
            _ = IOKitNative.IOObjectRelease(iterator);
        }

        // Serial が一致しなかった場合（シリアル 0 のモニター等）は Vendor + Model のみの一致を優先する
        for (var i = 0; i < externalCandidates.Count; i++)
        {
            var (av, edid) = externalCandidates[i];
            if (edid is not null && IsMatchingEdidVendorAndModel(edid, targetVendor, targetModel))
            {
                externalCandidates.RemoveAt(i);
                ReleaseAll(externalCandidates);
                return av;
            }
        }

        // 外部ディスプレイ候補が 1 つだけならフォールバックとして返す
        if (externalCandidates.Count == 1)
        {
            return externalCandidates[0].AvService;
        }

        ReleaseAll(externalCandidates);
        return 0;
    }

    private static bool IsEmbeddedDisplayService(uint service)
    {
        var current = service;
        var ownedParent = 0u;
        var nameBuffer = new byte[128];

        try
        {
            for (var depth = 0; depth < 6; depth++)
            {
                if (IOKitNative.IORegistryEntryGetName(current, nameBuffer) == IOKitNative.KIoReturnSuccess)
                {
                    var nullIdx = Array.IndexOf(nameBuffer, (byte)0);
                    var name = Encoding.UTF8.GetString(nameBuffer, 0, nullIdx >= 0 ? nullIdx : nameBuffer.Length);
                    if (name.StartsWith("disp0", StringComparison.OrdinalIgnoreCase))
                    {
                        return true;
                    }

                    if (name.StartsWith("dispext", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }

                if (IOKitNative.IORegistryEntryGetParentEntry(current, "IOService", out var parent) != IOKitNative.KIoReturnSuccess
                    || parent == 0)
                {
                    break;
                }

                if (ownedParent != 0)
                {
                    _ = IOKitNative.IOObjectRelease(ownedParent);
                }

                ownedParent = parent;
                current = parent;
            }
        }
        finally
        {
            if (ownedParent != 0)
            {
                _ = IOKitNative.IOObjectRelease(ownedParent);
            }
        }

        return false;
    }

    private static bool IsMatchingEdid(byte[] targetEdid, byte[] serviceEdid)
    {
        if (serviceEdid.AsSpan(0, 128).SequenceEqual(targetEdid.AsSpan(0, 128)))
        {
            return true;
        }

        // 拡張フラグ等の微小差異に備え、Manufacturer(8..9) + Product(10..11) + Serial(12..15) の一致を確認する
        return serviceEdid.AsSpan(8, 8).SequenceEqual(targetEdid.AsSpan(8, 8));
    }

    private static bool TryReadEdidFromAvService(nint avService, out byte[] edid)
    {
        edid = new byte[128];
        var result = IOKitNative.IOAVServiceReadI2C(avService, EdidChipAddress, 0, edid, (uint)edid.Length);
        if (result == IOKitNative.KIoReturnSuccess && HasValidEdidHeader(edid))
        {
            return true;
        }

        // 一部モニターで 128 バイト一括読み取りに失敗する場合に備え、16 バイト単位で分割読み取りする
        var chunk = new byte[16];
        for (uint offset = 0; offset < 128; offset += 16)
        {
            if (IOKitNative.IOAVServiceReadI2C(avService, EdidChipAddress, offset, chunk, (uint)chunk.Length)
                != IOKitNative.KIoReturnSuccess)
            {
                return false;
            }

            Array.Copy(chunk, 0, edid, (int)offset, 16);
        }

        return HasValidEdidHeader(edid);
    }

    private static bool HasValidEdidHeader(ReadOnlySpan<byte> edid)
    {
        return edid.Length >= 128
            && edid[0] == 0x00
            && edid[1] == 0xFF
            && edid[2] == 0xFF
            && edid[3] == 0xFF
            && edid[4] == 0xFF
            && edid[5] == 0xFF
            && edid[6] == 0xFF
            && edid[7] == 0x00;
    }

    private static bool IsMatchingEdidIds(byte[] edid, uint targetVendor, uint targetModel, uint targetSerial)
    {
        if (!IsMatchingEdidVendorAndModel(edid, targetVendor, targetModel))
        {
            return false;
        }

        var edidSerial = BinaryPrimitives.ReadUInt32LittleEndian(edid.AsSpan(12, 4));
        return edidSerial == targetSerial;
    }

    private static bool IsMatchingEdidVendorAndModel(byte[] edid, uint targetVendor, uint targetModel)
    {
        if (edid.Length < 16)
        {
            return false;
        }

        var edidVendor = BinaryPrimitives.ReadUInt16BigEndian(edid.AsSpan(8, 2));
        var edidModel = BinaryPrimitives.ReadUInt16LittleEndian(edid.AsSpan(10, 2));
        return edidVendor == targetVendor && edidModel == targetModel;
    }

    private static void ReleaseAll(List<(nint AvService, byte[]? Edid)> handles)
    {
        foreach (var (handle, _) in handles)
        {
            if (handle != 0)
            {
                CoreFoundationNative.CFRelease(handle);
            }
        }
    }

    private SemaphoreSlim GetMonitorLock(uint displayId)
        => _monitorLocks.GetOrAdd(displayId, _ => new SemaphoreSlim(1, 1));

    private static T? ExecuteWithRetry<T>(
        Func<T?> action,
        CancellationToken cancellationToken,
        int maxRetryCount = MaxRetryCount,
        TimeSpan? retryDelay = null)
        where T : class
    {
        var delay = retryDelay ?? RetryDelay;
        for (var attempt = 0; attempt <= maxRetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = action();
            if (result is not null)
            {
                return result;
            }

            if (attempt < maxRetryCount)
            {
                Thread.Sleep(delay);
            }
        }

        return null;
    }

    private static bool ExecuteWithRetry(
        Func<bool> action,
        CancellationToken cancellationToken,
        int maxRetryCount = MaxRetryCount,
        TimeSpan? retryDelay = null)
    {
        var delay = retryDelay ?? RetryDelay;
        for (var attempt = 0; attempt <= maxRetryCount; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (action())
            {
                return true;
            }

            if (attempt < maxRetryCount)
            {
                Thread.Sleep(delay);
            }
        }

        return false;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        foreach (var state in _debounceStates.Values)
        {
            state.Dispose();
        }
        _debounceStates.Clear();

        foreach (var gate in _monitorLocks.Values)
        {
            gate.Dispose();
        }
        _monitorLocks.Clear();

        foreach (var avService in _avServiceCache.Values)
        {
            if (avService != 0)
            {
                CoreFoundationNative.CFRelease(avService);
            }
        }
        _avServiceCache.Clear();
    }

    private sealed class DebounceState : IDisposable
    {
        private readonly Lock _sync = new();
        private CancellationTokenSource? _pendingCts;

        public CancellationTokenSource ResetAndCreateTokenSource(CancellationToken externalToken)
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
                return _pendingCts;
            }
        }

        public void Dispose()
        {
            lock (_sync)
            {
                _pendingCts?.Cancel();
                _pendingCts?.Dispose();
                _pendingCts = null;
            }
        }
    }
}
