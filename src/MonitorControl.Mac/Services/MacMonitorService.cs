using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using MonitorControl.Mac.Native;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// CoreGraphics・CoreDisplay・DisplayServices・DDC/CI を組み合わせて
/// macOS 上のディスプレイ一覧と構成変更を監視するサービスです。
/// </summary>
public sealed class MacMonitorService : IMonitorService
{
    private const uint DisplayBeginConfigurationFlag = 1u << 0;

    private readonly IDdcCiService _ddcCiService;
    private readonly Lock _debounceLock = new();
    private CancellationTokenSource? _reconfigDebounceCts;
    private GCHandle _selfHandle;
    private bool _callbackRegistered;
    private bool _disposed;

    /// <summary>
    /// MacMonitorService を初期化し、ディスプレイ再構成コールバックを登録します。
    /// </summary>
    public MacMonitorService(IDdcCiService ddcCiService)
    {
        _ddcCiService = ddcCiService;
        RegisterReconfigurationCallback();
    }

    /// <inheritdoc />
    public event EventHandler? MonitorsChanged;

    /// <inheritdoc />
    public event EventHandler? PowerResumed
    {
        add { }
        remove { }
    }

    /// <inheritdoc />
    public async Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        var rawDisplays = await Task.Run(EnumerateDisplays, cancellationToken).ConfigureAwait(false);
        var monitors = new List<DisplayMonitorInfo>(rawDisplays.Count);
        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        var index = 1;
        foreach (var raw in rawDisplays)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var uniqueId = EnsureUniqueId(raw.HardwareKey, usedIds);
            var info = new DisplayMonitorInfo
            {
                Index = index++,
                Id = uniqueId,
                DeviceName = $"DISPLAY-{raw.DisplayId}",
                FriendlyName = raw.FriendlyName,
                PhysicalDescription = raw.IsBuiltin ? "Apple Built-in Display" : "External Display",
                MonitorHandle = (nint)raw.DisplayId,
                PhysicalMonitorIndex = 0,
                Bounds = raw.Bounds,
                IsPrimary = raw.IsPrimary
            };

            // まず DisplayServices（内蔵ディスプレイや Apple 製ディスプレイ）で輝度制御できるか確認する
            if (MacDisplayBrightnessService.TryGetBrightnessPercent(raw.DisplayId, out var builtinBrightness))
            {
                info.IsWmiBrightnessSupported = true;
                info.WmiInstanceName = raw.DisplayId.ToString(CultureInfo.InvariantCulture);
                info.Brightness = new VcpFeatureValue(VcpCode.Brightness, builtinBrightness, 100, true);
            }

            // 外部モニターの場合は DDC/CI スナップショットを取得する
            if (!raw.IsBuiltin)
            {
                var snapshot = await _ddcCiService.ReadInitialSnapshotAsync(
                    info.MonitorHandle,
                    info.PhysicalMonitorIndex,
                    cancellationToken).ConfigureAwait(false);

                if (snapshot.Brightness is not null)
                {
                    info.IsDdcSupported = true;
                    info.Brightness = snapshot.Brightness;
                    info.Contrast = snapshot.Contrast;
                    info.InputSource = snapshot.InputSource;
                    info.RawCapabilities = snapshot.Capabilities;
                    ApplySupportedInputs(info, snapshot.Capabilities);
                }
            }

            monitors.Add(info);
        }

        return monitors;
    }

    private static void ApplySupportedInputs(DisplayMonitorInfo info, string? capabilities)
    {
        if (VcpCapabilitiesParser.TryGetMonitorInputOverrides(info.Id, info.FriendlyName, out var overriddenInputs))
        {
            info.SupportedInputSources = overriddenInputs;
            return;
        }

        var parsedInputs = VcpCapabilitiesParser.ParseInputSources(capabilities).ToList();
        if (info.InputSource is not null
            && parsedInputs.All(opt => opt.Code != info.InputSource.CurrentValue))
        {
            var currentCode = info.InputSource.CurrentValue;
            parsedInputs.Insert(0, new InputSourceOption(
                currentCode,
                VcpCapabilitiesParser.GetInputSourceName(currentCode)));
        }

        info.SupportedInputSources = parsedInputs;
    }

    private static List<RawMacDisplay> EnumerateDisplays()
    {
        if (CoreGraphicsNative.CGGetActiveDisplayList(0, null, out var count) != 0 || count == 0)
        {
            return [];
        }

        var displayIds = new uint[count];
        if (CoreGraphicsNative.CGGetActiveDisplayList(count, displayIds, out var actualCount) != 0)
        {
            return [];
        }

        var mainDisplayId = CoreGraphicsNative.CGMainDisplayID();
        var result = new List<RawMacDisplay>((int)actualCount);

        for (var i = 0; i < actualCount; i++)
        {
            var displayId = displayIds[i];
            var cgBounds = CoreGraphicsNative.CGDisplayBounds(displayId);
            var bounds = new MonitorBounds(
                (int)Math.Round(cgBounds.Origin.X),
                (int)Math.Round(cgBounds.Origin.Y),
                (int)Math.Round(cgBounds.Size.Width),
                (int)Math.Round(cgBounds.Size.Height));

            var isBuiltin = CoreGraphicsNative.CGDisplayIsBuiltin(displayId) != 0;
            var isPrimary = displayId == mainDisplayId;

            var vendor = CoreGraphicsNative.CGDisplayVendorNumber(displayId);
            var model = CoreGraphicsNative.CGDisplayModelNumber(displayId);
            var serial = CoreGraphicsNative.CGDisplaySerialNumber(displayId);
            var fallbackKey = $"MAC-{vendor:X4}-{model:X4}-{serial:X8}";

            var (edid, productName) = MacDisplayEdidHelper.GetDisplayInfo(displayId);
            var hardwareKey = edid is { Length: >= 128 }
                ? EdidParser.ParseHardwareKeyFromEdid(edid, fallbackKey)
                : fallbackKey;

            var friendlyName = !string.IsNullOrWhiteSpace(productName)
                ? productName
                : isBuiltin
                    ? "Built-in Display"
                    : $"External Display ({vendor:X4}:{model:X4})";

            result.Add(new RawMacDisplay(
                displayId,
                hardwareKey,
                friendlyName,
                bounds,
                isPrimary,
                isBuiltin));
        }

        return result;
    }

    private static string EnsureUniqueId(string baseKey, HashSet<string> usedIds)
    {
        var candidate = $"{baseKey}#0";
        var uniqueId = candidate;
        var suffix = 2;
        while (!usedIds.Add(uniqueId))
        {
            uniqueId = $"{candidate}-{suffix++}";
        }

        return uniqueId;
    }

    private unsafe void RegisterReconfigurationCallback()
    {
        _selfHandle = GCHandle.Alloc(this);
        delegate* unmanaged[Cdecl]<uint, uint, nint, void> callbackPtr = &OnDisplayReconfigured;
        var status = CoreGraphicsNative.CGDisplayRegisterReconfigurationCallback(
            (nint)callbackPtr,
            GCHandle.ToIntPtr(_selfHandle));
        _callbackRegistered = status == 0;
        if (!_callbackRegistered && _selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static void OnDisplayReconfigured(uint display, uint flags, nint userInfo)
    {
        // 再構成の開始通知は無視し、完了通知のみを扱う
        if ((flags & DisplayBeginConfigurationFlag) != 0 || userInfo == 0)
        {
            return;
        }

        var handle = GCHandle.FromIntPtr(userInfo);
        if (handle.Target is MacMonitorService service)
        {
            service.ScheduleMonitorsChanged();
        }
    }

    private void ScheduleMonitorsChanged()
    {
        if (_disposed)
        {
            return;
        }

        CancellationTokenSource cts;
        lock (_debounceLock)
        {
            _reconfigDebounceCts?.Cancel();
            _reconfigDebounceCts?.Dispose();
            _reconfigDebounceCts = new CancellationTokenSource();
            cts = _reconfigDebounceCts;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(350, cts.Token).ConfigureAwait(false);
                if (!_disposed)
                {
                    MonitorsChanged?.Invoke(this, EventArgs.Empty);
                }
            }
            catch (OperationCanceledException)
            {
            }
        });
    }

    /// <inheritdoc />
    public unsafe void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        lock (_debounceLock)
        {
            _reconfigDebounceCts?.Cancel();
            _reconfigDebounceCts?.Dispose();
            _reconfigDebounceCts = null;
        }

        if (_callbackRegistered && _selfHandle.IsAllocated)
        {
            delegate* unmanaged[Cdecl]<uint, uint, nint, void> callbackPtr = &OnDisplayReconfigured;
            _ = CoreGraphicsNative.CGDisplayRemoveReconfigurationCallback(
                (nint)callbackPtr,
                GCHandle.ToIntPtr(_selfHandle));
            _callbackRegistered = false;
        }

        if (_selfHandle.IsAllocated)
        {
            _selfHandle.Free();
        }
    }

    private sealed record RawMacDisplay(
        uint DisplayId,
        string HardwareKey,
        string FriendlyName,
        MonitorBounds Bounds,
        bool IsPrimary,
        bool IsBuiltin);
}
