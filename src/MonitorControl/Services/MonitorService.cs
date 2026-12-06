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
    private bool _disposed;

    /// <summary>
    /// MonitorService を初期化し、ディスプレイ構成変更イベントを購読します。
    /// </summary>
    public MonitorService(IDdcCiService ddcCiService)
    {
        _ddcCiService = ddcCiService;
        SystemEvents.DisplaySettingsChanged += OnDisplaySettingsChanged;
    }

    /// <inheritdoc />
    public event EventHandler? MonitorsChanged;

    /// <inheritdoc />
    public async Task<IReadOnlyList<DisplayMonitorInfo>> GetMonitorsAsync(CancellationToken cancellationToken = default)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        // Win32 のディスプレイ列挙とフレンドリーネーム取得をバックグラウンドで実行
        var rawMonitors = await Task.Run(EnumerateRawMonitors, cancellationToken).ConfigureAwait(false);
        var monitors = new List<DisplayMonitorInfo>(rawMonitors.Count);

        var index = 1;
        foreach (var raw in rawMonitors)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var info = new DisplayMonitorInfo
            {
                Index = index++,
                Id = $"{raw.DeviceName}#{raw.PhysicalIndex}",
                DeviceName = raw.DeviceName,
                FriendlyName = raw.FriendlyName,
                PhysicalDescription = raw.PhysicalDescription,
                MonitorHandle = raw.MonitorHandle,
                PhysicalMonitorIndex = raw.PhysicalIndex,
                Bounds = raw.Bounds,
                IsPrimary = raw.IsPrimary
            };

            // DDC/CI で輝度を読み取り、対応可否を判定する
            var brightness = await _ddcCiService.GetVcpFeatureAsync(
                info.MonitorHandle,
                info.PhysicalMonitorIndex,
                VcpCode.Brightness,
                cancellationToken).ConfigureAwait(false);

            if (brightness is not null)
            {
                info.IsDdcSupported = true;
                info.Brightness = brightness;

                // 輝度が取得できた場合のみコントラスト・入力ソース・Capabilities も取得
                info.Contrast = await _ddcCiService.GetVcpFeatureAsync(
                    info.MonitorHandle,
                    info.PhysicalMonitorIndex,
                    VcpCode.Contrast,
                    cancellationToken).ConfigureAwait(false);

                info.InputSource = await _ddcCiService.GetVcpFeatureAsync(
                    info.MonitorHandle,
                    info.PhysicalMonitorIndex,
                    VcpCode.InputSource,
                    cancellationToken).ConfigureAwait(false);

                // 連続 VCP 読み取り直後は一部モニターが Capabilities 応答を取りこぼすため短く待機する
                await Task.Delay(80, cancellationToken).ConfigureAwait(false);

                var capabilities = await _ddcCiService.GetCapabilitiesAsync(
                    info.MonitorHandle,
                    info.PhysicalMonitorIndex,
                    cancellationToken).ConfigureAwait(false);

                info.RawCapabilities = capabilities;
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
            else
            {
                info.IsDdcSupported = false;
                info.LastError = "DDC/CI 非対応または応答なし";
            }

            monitors.Add(info);
        }

        return monitors;
    }

    private void OnDisplaySettingsChanged(object? sender, EventArgs e)
    {
        MonitorsChanged?.Invoke(this, EventArgs.Empty);
    }

    private static unsafe List<RawMonitorEntry> EnumerateRawMonitors()
    {
        var friendlyNames = GetFriendlyNamesByDeviceName();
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

                using var scope = PhysicalMonitorScope.TryCreate((nint)hMonitor.Value);
                if (scope is null || scope.Monitors.Count == 0)
                {
                    var fallbackName = friendlyNames.GetValueOrDefault(deviceName, deviceName);
                    entries.Add(new RawMonitorEntry(
                        deviceName,
                        fallbackName,
                        "Generic Monitor",
                        (nint)hMonitor.Value,
                        0,
                        bounds,
                        isPrimary));
                    return true;
                }

                for (uint i = 0; i < scope.Monitors.Count; i++)
                {
                    var physicalDesc = scope.Monitors[(int)i].szPhysicalMonitorDescription.ToString().TrimEnd('\0');
                    var friendlyName = friendlyNames.TryGetValue(deviceName, out var mappedName) && !string.IsNullOrWhiteSpace(mappedName)
                        ? mappedName
                        : (!string.IsNullOrWhiteSpace(physicalDesc) ? physicalDesc : deviceName);

                    entries.Add(new RawMonitorEntry(
                        deviceName,
                        friendlyName,
                        physicalDesc,
                        (nint)hMonitor.Value,
                        i,
                        bounds,
                        isPrimary));
                }

                return true;
            },
            0);

        return entries;
    }

    private static unsafe Dictionary<string, string> GetFriendlyNamesByDeviceName()
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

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

            if (!string.IsNullOrWhiteSpace(gdiDeviceName) && !string.IsNullOrWhiteSpace(friendlyName))
            {
                map[gdiDeviceName] = friendlyName;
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
    }

    private sealed record RawMonitorEntry(
        string DeviceName,
        string FriendlyName,
        string PhysicalDescription,
        nint MonitorHandle,
        uint PhysicalIndex,
        MonitorBounds Bounds,
        bool IsPrimary);
}
