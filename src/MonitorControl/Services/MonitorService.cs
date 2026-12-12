using System.Runtime.InteropServices;
using Microsoft.Win32;
using MonitorControl.Models;
using Windows.Win32;
using Windows.Win32.Devices.Display;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace MonitorControl.Services;

/// <summary>
/// Win32 Display API および DDC/CI を組み合わせてモニター一覧と配置情報を取得するサービスです。
/// </summary>
public sealed class MonitorService : IMonitorService
{
    private const uint MonitorInfoPrimaryFlag = 0x00000001;

    private readonly IDdcCiService _ddcCiService;
    private readonly IWmiBrightnessService _wmiBrightnessService;
    private bool _disposed;

    /// <summary>
    /// MonitorService を初期化し、ディスプレイ構成変更および電源復帰イベントを購読します。
    /// </summary>
    public MonitorService(IDdcCiService ddcCiService, IWmiBrightnessService wmiBrightnessService)
    {
        _ddcCiService = ddcCiService;
        _wmiBrightnessService = wmiBrightnessService;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged += OnPowerModeChanged;
    }

    /// <inheritdoc />
    public event EventHandler? MonitorsChanged;

    /// <inheritdoc />
    public event EventHandler? PowerResumed;

    /// <inheritdoc />
    public async Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Win32 のディスプレイ列挙と WMI 内蔵ディスプレイ輝度取得を並列で開始する
        var rawMonitorsTask = Task.Run(EnumerateRawMonitors, cancellationToken);
        var wmiMonitorsTask = _wmiBrightnessService.GetBrightnessMonitorsAsync(cancellationToken);

        var rawMonitors = await rawMonitorsTask.ConfigureAwait(false);
        var wmiMonitors = await wmiMonitorsTask.ConfigureAwait(false);
        var monitors = new List<DisplayMonitorInfo>(rawMonitors.Count);

        var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var index = 1;
        foreach (var raw in rawMonitors)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var baseKey = !string.IsNullOrWhiteSpace(raw.StableHardwareKey)
                ? raw.StableHardwareKey
                : raw.DeviceName;
            var candidateId = $"{baseKey}#{raw.PhysicalIndex}";
            var uniqueId = candidateId;
            var suffix = 2;
            while (!usedIds.Add(uniqueId))
            {
                uniqueId = $"{candidateId}-{suffix++}";
            }

            var info = new DisplayMonitorInfo
            {
                Index = index++,
                Id = uniqueId,
                DeviceName = raw.DeviceName,
                FriendlyName = raw.FriendlyName,
                PhysicalDescription = raw.PhysicalDescription,
                MonitorHandle = raw.MonitorHandle,
                PhysicalMonitorIndex = raw.PhysicalIndex,
                Bounds = raw.Bounds,
                IsPrimary = raw.IsPrimary,
                IsHdrSupported = raw.IsHdrSupported,
                IsHdrEnabled = raw.IsHdrEnabled
            };

            // 単一の物理モニターセッションで輝度・コントラスト・入力ソース・Capabilities をまとめて取得する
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

                info.SupportedInputSources = VcpCapabilitiesParser.ResolveSupportedInputSources(info, snapshot.Capabilities);
            }
            else
            {
                info.IsDdcSupported = false;

                // DDC/CI 非対応のモニターに対して WMI（ノート PC 内蔵ディスプレイ）での輝度制御を試みる
                var matchedWmi = FindMatchingWmiMonitor(raw.PnpPrefix, wmiMonitors);
                if (matchedWmi is not null)
                {
                    info.IsWmiBrightnessSupported = true;
                    info.WmiInstanceName = matchedWmi.InstanceName;
                    info.Brightness = new VcpFeatureValue(
                        VcpCode.Brightness,
                        matchedWmi.CurrentBrightness,
                        100,
                        IsContinuous: true);
                }
                else
                {
                    info.LastError = LocalizationService.Current["DdcNotSupported"];
                }
            }

            monitors.Add(info);
        }

        return monitors;
    }

    private static WmiBrightnessMonitorInfo? FindMatchingWmiMonitor(
        string? pnpPrefix,
        IReadOnlyList<WmiBrightnessMonitorInfo> wmiMonitors)
    {
        if (wmiMonitors.Count == 0)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(pnpPrefix))
        {
            var matched = wmiMonitors.FirstOrDefault(
                w => w.InstanceName.StartsWith(pnpPrefix, StringComparison.OrdinalIgnoreCase));
            if (matched is not null)
            {
                return matched;
            }
        }

        // PnP プレフィックスで照合できない場合、WMI モニターが 1 台のみであればそれを採用する
        return wmiMonitors.Count == 1 ? wmiMonitors[0] : null;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        MonitorsChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnPowerModeChanged(object? sender, PowerModeChangedEventArgs e)
    {
        if (e.Mode == PowerModes.Resume)
        {
            PowerResumed?.Invoke(this, EventArgs.Empty);
        }
    }

    private static unsafe List<RawMonitorEntry> EnumerateRawMonitors()
    {
        var targetMetadata = GetTargetMetadataByDeviceName();
        var entries = new List<RawMonitorEntry>();

        PInvoke.EnumDisplayMonitors(
            HDC.Null,
            (RECT*)null,
            (hMonitor, _, _, _) =>
            {
                var monitorInfo = new MONITORINFOEXW();
                monitorInfo.monitorInfo.cbSize = (uint)Marshal.SizeOf<MONITORINFOEXW>();

                if (!PInvoke.GetMonitorInfo(hMonitor, (MONITORINFO*)&monitorInfo))
                {
                    return true;
                }

                var rect = monitorInfo.monitorInfo.rcMonitor;
                var bounds = new MonitorBounds(
                    rect.left,
                    rect.top,
                    rect.right - rect.left,
                    rect.bottom - rect.top);

                var deviceName = monitorInfo.szDevice.ToString().TrimEnd('\0');
                var isPrimary = (monitorInfo.monitorInfo.dwFlags & MonitorInfoPrimaryFlag) != 0;
                targetMetadata.TryGetValue(deviceName, out var meta);

                using var scope = PhysicalMonitorScope.TryCreate((nint)hMonitor.Value);
                if (scope is null || scope.Monitors.Count == 0)
                {
                    var fallbackName = !string.IsNullOrWhiteSpace(meta?.FriendlyName) ? meta.FriendlyName : deviceName;
                    entries.Add(new RawMonitorEntry(
                        deviceName,
                        fallbackName,
                        "Generic Monitor",
                        meta?.StableHardwareKey,
                        meta?.PnpPrefix,
                        (nint)hMonitor.Value,
                        0,
                        bounds,
                        isPrimary,
                        meta?.IsHdrSupported ?? false,
                        meta?.IsHdrEnabled ?? false));
                    return true;
                }

                for (uint i = 0; i < scope.Monitors.Count; i++)
                {
                    var physicalDesc = scope.Monitors[(int)i].szPhysicalMonitorDescription.ToString().TrimEnd('\0');
                    var friendlyName = !string.IsNullOrWhiteSpace(meta?.FriendlyName)
                        ? meta.FriendlyName
                        : (!string.IsNullOrWhiteSpace(physicalDesc) ? physicalDesc : deviceName);

                    entries.Add(new RawMonitorEntry(
                        deviceName,
                        friendlyName,
                        physicalDesc,
                        meta?.StableHardwareKey,
                        meta?.PnpPrefix,
                        (nint)hMonitor.Value,
                        i,
                        bounds,
                        isPrimary,
                        meta?.IsHdrSupported ?? false,
                        meta?.IsHdrEnabled ?? false));
                }

                return true;
            },
            0);

        return entries;
    }

    private static unsafe Dictionary<string, DisplayTargetMetadata> GetTargetMetadataByDeviceName()
    {
        var map = new Dictionary<string, DisplayTargetMetadata>(StringComparer.OrdinalIgnoreCase);

        if (PInvoke.GetDisplayConfigBufferSizes(
                QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS,
                out var pathCount,
                out var modeCount) != 0)
        {
            return map;
        }

        var paths = new DISPLAYCONFIG_PATH_INFO[pathCount];
        var modes = new DISPLAYCONFIG_MODE_INFO[modeCount];

        fixed (DISPLAYCONFIG_PATH_INFO* pPaths = paths)
        fixed (DISPLAYCONFIG_MODE_INFO* pModes = modes)
        {
            if (PInvoke.QueryDisplayConfig(
                    QUERY_DISPLAY_CONFIG_FLAGS.QDC_ONLY_ACTIVE_PATHS,
                    &pathCount,
                    pPaths,
                    &modeCount,
                    pModes,
                    null) != 0)
            {
                return map;
            }
        }

        for (var i = 0; i < pathCount; i++)
        {
            var path = paths[i];

            var sourceName = new DISPLAYCONFIG_SOURCE_DEVICE_NAME
            {
                header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME,
                    size = (uint)Marshal.SizeOf<DISPLAYCONFIG_SOURCE_DEVICE_NAME>(),
                    adapterId = path.sourceInfo.adapterId,
                    id = path.sourceInfo.id
                }
            };

            if (PInvoke.DisplayConfigGetDeviceInfo(&sourceName.header) != 0)
            {
                continue;
            }

            var targetName = new DISPLAYCONFIG_TARGET_DEVICE_NAME
            {
                header = new DISPLAYCONFIG_DEVICE_INFO_HEADER
                {
                    type = DISPLAYCONFIG_DEVICE_INFO_TYPE.DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME,
                    size = (uint)Marshal.SizeOf<DISPLAYCONFIG_TARGET_DEVICE_NAME>(),
                    adapterId = path.targetInfo.adapterId,
                    id = path.targetInfo.id
                }
            };

            if (PInvoke.DisplayConfigGetDeviceInfo(&targetName.header) != 0)
            {
                continue;
            }

            var gdiDeviceName = sourceName.viewGdiDeviceName.ToString().TrimEnd('\0');
            var friendlyName = targetName.monitorFriendlyDeviceName.ToString().TrimEnd('\0');
            var devicePath = targetName.monitorDevicePath.ToString().TrimEnd('\0');
            var stableKey = WindowsEdidReader.TryGetStableHardwareKey(devicePath);
            var pnpPrefix = EdidParser.TryExtractPnpPrefix(devicePath);
            WindowsHdrService.TryGetHdrInfo(
                path.targetInfo.adapterId.LowPart,
                path.targetInfo.adapterId.HighPart,
                path.targetInfo.id,
                out var isHdrSupported,
                out var isHdrEnabled);

            if (!string.IsNullOrWhiteSpace(gdiDeviceName))
            {
                map[gdiDeviceName] = new DisplayTargetMetadata(
                    friendlyName,
                    stableKey,
                    pnpPrefix,
                    isHdrSupported,
                    isHdrEnabled);
            }
        }

        return map;
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        SystemEvents.DisplaySettingsChanged -= OnDisplaySettingsChanged;
        SystemEvents.PowerModeChanged -= OnPowerModeChanged;
    }

    private sealed record DisplayTargetMetadata(
        string? FriendlyName,
        string? StableHardwareKey,
        string? PnpPrefix,
        bool IsHdrSupported,
        bool IsHdrEnabled);

    private sealed record RawMonitorEntry(
        string DeviceName,
        string FriendlyName,
        string PhysicalDescription,
        string? StableHardwareKey,
        string? PnpPrefix,
        nint MonitorHandle,
        uint PhysicalIndex,
        MonitorBounds Bounds,
        bool IsPrimary,
        bool IsHdrSupported,
        bool IsHdrEnabled);
}
