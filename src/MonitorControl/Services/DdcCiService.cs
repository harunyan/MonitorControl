using System.Collections.Concurrent;
using System.Text;
using MonitorControl.Models;
using Windows.Win32;
using Windows.Win32.Devices.Display;

namespace MonitorControl.Services;

/// <summary>
/// dxva2.dll を用いて DDC/CI コマンドを実行するサービス実装です。
/// モニター単位の排他制御、リトライ、デバウンス送信を行います。
/// </summary>
public sealed class DdcCiService : IDdcCiService
{
    private const int MaxRetryCount = 2;
    private static readonly TimeSpan RetryDelay = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan DefaultDebounceDelay = TimeSpan.FromMilliseconds(50);

    private readonly ConcurrentDictionary<string, SemaphoreSlim> _monitorLocks = new();
    private readonly DebouncedExecutor _debouncer = new();
    private bool _disposed;

    /// <inheritdoc />
    public async Task<MonitorDdcSnapshot> ReadInitialSnapshotAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var gate = GetMonitorLock(monitorHandle, physicalMonitorIndex);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                using var scope = PhysicalMonitorScope.TryCreate(monitorHandle);
                if (scope is null || !scope.TryGetHandle(physicalMonitorIndex, out var physicalHandle))
                {
                    return new MonitorDdcSnapshot(null, null, null, null);
                }

                var brightness = DdcRetryHelper.Execute(
                    () => TryReadVcpFromHandle(physicalHandle, VcpCode.Brightness),
                    cancellationToken,
                    MaxRetryCount,
                    RetryDelay);

                if (brightness is null)
                {
                    return new MonitorDdcSnapshot(null, null, null, null);
                }

                Thread.Sleep(30);
                var contrast = DdcRetryHelper.Execute(
                    () => TryReadVcpFromHandle(physicalHandle, VcpCode.Contrast),
                    cancellationToken,
                    MaxRetryCount,
                    RetryDelay);

                Thread.Sleep(30);
                var inputSource = DdcRetryHelper.Execute(
                    () => TryReadVcpFromHandle(physicalHandle, VcpCode.InputSource),
                    cancellationToken,
                    MaxRetryCount,
                    RetryDelay);

                // 連続 VCP 読み取り後に十分な間隔を空けてから Capabilities を取得する
                Thread.Sleep(150);
                var capabilities = DdcRetryHelper.Execute(
                    () => TryReadCapabilitiesFromHandle(physicalHandle),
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

        var gate = GetMonitorLock(monitorHandle, physicalMonitorIndex);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                return DdcRetryHelper.Execute(
                    () => TryReadVcp(monitorHandle, physicalMonitorIndex, vcpCode),
                    cancellationToken,
                    MaxRetryCount,
                    RetryDelay);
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

        var gate = GetMonitorLock(monitorHandle, physicalMonitorIndex);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(() =>
            {
                return DdcRetryHelper.Execute(
                    () => TryWriteVcp(monitorHandle, physicalMonitorIndex, vcpCode, newValue),
                    cancellationToken,
                    MaxRetryCount,
                    RetryDelay);
            }, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public Task<bool> SetVcpFeatureDebouncedAsync(
        string monitorId,
        nint monitorHandle,
        uint physicalMonitorIndex,
        byte vcpCode,
        uint newValue,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var key = $"{monitorId}:{vcpCode}";
        return _debouncer.ExecuteAsync(
            key,
            delay ?? DefaultDebounceDelay,
            ct => SetVcpFeatureAsync(monitorHandle, physicalMonitorIndex, vcpCode, newValue, ct),
            cancellationToken);
    }

    /// <inheritdoc />
    public async Task<string?> GetCapabilitiesAsync(
        nint monitorHandle,
        uint physicalMonitorIndex,
        CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var gate = GetMonitorLock(monitorHandle, physicalMonitorIndex);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            return await Task.Run(
                () => DdcRetryHelper.Execute(
                    () => TryReadCapabilities(monitorHandle, physicalMonitorIndex),
                    cancellationToken,
                    maxRetryCount: 5,
                    retryDelay: TimeSpan.FromMilliseconds(180)),
                cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            gate.Release();
        }
    }

    private SemaphoreSlim GetMonitorLock(nint monitorHandle, uint physicalMonitorIndex)
    {
        var key = $"{monitorHandle}:{physicalMonitorIndex}";
        return _monitorLocks.GetOrAdd(key, _ => new SemaphoreSlim(1, 1));
    }

    private static unsafe VcpFeatureValue? TryReadVcp(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode)
    {
        using var scope = PhysicalMonitorScope.TryCreate(monitorHandle);
        if (scope is null || !scope.TryGetHandle(physicalMonitorIndex, out var physicalHandle))
        {
            return null;
        }

        return TryReadVcpFromHandle(physicalHandle, vcpCode);
    }

    private static unsafe VcpFeatureValue? TryReadVcpFromHandle(
        Windows.Win32.Foundation.HANDLE physicalHandle,
        byte vcpCode)
    {
        MC_VCP_CODE_TYPE vcpType;
        uint currentValue = 0;
        uint maxValue = 0;

        var success = PInvoke.GetVCPFeatureAndVCPFeatureReply(
            physicalHandle,
            vcpCode,
            &vcpType,
            &currentValue,
            &maxValue);

        if (success == 0)
        {
            return null;
        }

        var isContinuous = vcpType == MC_VCP_CODE_TYPE.MC_MOMENTARY
            ? false
            : vcpType == MC_VCP_CODE_TYPE.MC_SET_PARAMETER;

        return new VcpFeatureValue(vcpCode, currentValue, maxValue, isContinuous);
    }

    private static bool TryWriteVcp(nint monitorHandle, uint physicalMonitorIndex, byte vcpCode, uint newValue)
    {
        using var scope = PhysicalMonitorScope.TryCreate(monitorHandle);
        if (scope is null || !scope.TryGetHandle(physicalMonitorIndex, out var physicalHandle))
        {
            return false;
        }

        return PInvoke.SetVCPFeature(physicalHandle, vcpCode, newValue) != 0;
    }

    private static unsafe string? TryReadCapabilities(nint monitorHandle, uint physicalMonitorIndex)
    {
        using var scope = PhysicalMonitorScope.TryCreate(monitorHandle);
        if (scope is null || !scope.TryGetHandle(physicalMonitorIndex, out var physicalHandle))
        {
            return null;
        }

        return TryReadCapabilitiesFromHandle(physicalHandle);
    }

    private static unsafe string? TryReadCapabilitiesFromHandle(Windows.Win32.Foundation.HANDLE physicalHandle)
    {
        uint length = 0;
        if (PInvoke.GetCapabilitiesStringLength(physicalHandle, &length) == 0 || length == 0)
        {
            return null;
        }

        var buffer = new byte[length + 1];
        fixed (byte* pBuffer = buffer)
        {
            if (PInvoke.CapabilitiesRequestAndCapabilitiesReply(
                    physicalHandle,
                    new Windows.Win32.Foundation.PSTR(pBuffer),
                    length) == 0)
            {
                return null;
            }
        }

        // NULL 終端を除いて ASCII 文字列へ変換
        return Encoding.ASCII.GetString(buffer, 0, (int)length).TrimEnd('\0');
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _debouncer.Dispose();

        foreach (var gate in _monitorLocks.Values)
        {
            gate.Dispose();
        }
        _monitorLocks.Clear();
    }
}
