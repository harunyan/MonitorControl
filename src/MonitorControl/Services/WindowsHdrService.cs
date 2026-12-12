using System.Runtime.InteropServices;

namespace MonitorControl.Services;

/// <summary>
/// Win32 DisplayConfig API (Advanced Color / HDR) を用いて
/// モニター個別の HDR 状態の取得・切り替えを行う Windows 固有サービスです。
/// </summary>
public sealed class WindowsHdrService : IHdrService
{
    private const uint QdcOnlyActivePaths = 2;
    private const uint DisplayConfigDeviceInfoGetSourceName = 1;
    private const uint DisplayConfigDeviceInfoGetAdvancedColorInfo = 9;
    private const uint DisplayConfigDeviceInfoSetAdvancedColorState = 10;
    private const uint DisplayConfigDeviceInfoGetAdvancedColorInfo2 = 15;
    private const uint DisplayConfigDeviceInfoSetHdrState = 16;

    /// <summary>
    /// 指定したターゲットの HDR 対応可否および現在の有効状態を取得します。
    /// </summary>
    internal static bool TryGetHdrInfo(
        uint adapterLowPart,
        int adapterHighPart,
        uint targetId,
        out bool isSupported,
        out bool isEnabled)
    {
        isSupported = false;
        isEnabled = false;

        var adapterId = new DisplayConfigLuid { LowPart = adapterLowPart, HighPart = adapterHighPart };

        // Windows 11 24H2 以降は ACM と HDR が分離されたため GetAdvancedColorInfo2 (15) を優先使用する
        var info2 = new DisplayConfigGetAdvancedColorInfo2
        {
            Type = DisplayConfigDeviceInfoGetAdvancedColorInfo2,
            Size = (uint)Marshal.SizeOf<DisplayConfigGetAdvancedColorInfo2>(),
            AdapterId = adapterId,
            Id = targetId
        };

        if (DisplayConfigGetDeviceInfo(ref info2) == 0)
        {
            var limitedByPolicy = (info2.Value & (1u << 3)) != 0;
            var hdrSupported = (info2.Value & (1u << 4)) != 0;
            isSupported = hdrSupported && !limitedByPolicy;
            isEnabled = (info2.Value & (1u << 5)) != 0;
            return true;
        }

        var info = new DisplayConfigGetAdvancedColorInfo
        {
            Type = DisplayConfigDeviceInfoGetAdvancedColorInfo,
            Size = (uint)Marshal.SizeOf<DisplayConfigGetAdvancedColorInfo>(),
            AdapterId = adapterId,
            Id = targetId
        };

        if (DisplayConfigGetDeviceInfo(ref info) != 0)
        {
            return false;
        }

        var supported = (info.Value & 0x1u) != 0;
        var forceDisabled = (info.Value & 0x8u) != 0;
        isSupported = supported && !forceDisabled;
        isEnabled = (info.Value & 0x2u) != 0;
        return true;
    }

    /// <inheritdoc />
    public Task<bool> SetHdrEnabledAsync(
        string deviceName,
        bool enable,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(deviceName))
        {
            return Task.FromResult(false);
        }

        return Task.Run(() => SetHdrEnabledCore(deviceName, enable), cancellationToken);
    }

    private static bool SetHdrEnabledCore(string deviceName, bool enable)
    {
        if (GetDisplayConfigBufferSizes(QdcOnlyActivePaths, out var pathCount, out var modeCount) != 0
            || pathCount == 0)
        {
            return false;
        }

        var paths = new DisplayConfigPathInfo[pathCount];
        var modes = new DisplayConfigModeInfo[modeCount];
        if (QueryDisplayConfig(QdcOnlyActivePaths, ref pathCount, paths, ref modeCount, modes, IntPtr.Zero) != 0)
        {
            return false;
        }

        for (var i = 0; i < pathCount; i++)
        {
            var sourceName = new DisplayConfigSourceDeviceName
            {
                Type = DisplayConfigDeviceInfoGetSourceName,
                Size = (uint)Marshal.SizeOf<DisplayConfigSourceDeviceName>(),
                AdapterId = paths[i].SourceInfo.AdapterId,
                Id = paths[i].SourceInfo.Id
            };

            if (DisplayConfigGetDeviceInfo(ref sourceName) != 0)
            {
                continue;
            }

            var gdiName = sourceName.ViewGdiDeviceName?.TrimEnd('\0');
            if (!string.Equals(gdiName, deviceName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            // Windows 11 24H2 以降は SetHdrState (16) を優先使用する
            var setHdrState = new DisplayConfigSetHdrState
            {
                Type = DisplayConfigDeviceInfoSetHdrState,
                Size = (uint)Marshal.SizeOf<DisplayConfigSetHdrState>(),
                AdapterId = paths[i].TargetInfo.AdapterId,
                Id = paths[i].TargetInfo.Id,
                EnableHdr = enable ? 1u : 0u
            };

            if (DisplayConfigSetDeviceInfo(ref setHdrState) == 0)
            {
                return true;
            }

            var setState = new DisplayConfigSetAdvancedColorState
            {
                Type = DisplayConfigDeviceInfoSetAdvancedColorState,
                Size = (uint)Marshal.SizeOf<DisplayConfigSetAdvancedColorState>(),
                AdapterId = paths[i].TargetInfo.AdapterId,
                Id = paths[i].TargetInfo.Id,
                EnableAdvancedColor = enable ? 1u : 0u
            };

            return DisplayConfigSetDeviceInfo(ref setState) == 0;
        }

        return false;
    }

    [DllImport("user32.dll")]
    private static extern int GetDisplayConfigBufferSizes(
        uint flags,
        out uint numPathArrayElements,
        out uint numModeInfoArrayElements);

    [DllImport("user32.dll")]
    private static extern int QueryDisplayConfig(
        uint flags,
        ref uint numPathArrayElements,
        [Out] DisplayConfigPathInfo[] pathArray,
        ref uint numModeInfoArrayElements,
        [Out] DisplayConfigModeInfo[] modeInfoArray,
        IntPtr currentTopologyId);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigSourceDeviceName requestPacket);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigGetAdvancedColorInfo requestPacket);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigGetDeviceInfo(ref DisplayConfigGetAdvancedColorInfo2 requestPacket);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigSetDeviceInfo(ref DisplayConfigSetAdvancedColorState setPacket);

    [DllImport("user32.dll")]
    private static extern int DisplayConfigSetDeviceInfo(ref DisplayConfigSetHdrState setPacket);

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigLuid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathSourceInfo
    {
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigRational
    {
        public uint Numerator;
        public uint Denominator;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathTargetInfo
    {
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint ModeInfoIdx;
        public uint OutputTechnology;
        public uint Rotation;
        public uint Scaling;
        public DisplayConfigRational RefreshRate;
        public uint ScanLineOrdering;
        [MarshalAs(UnmanagedType.Bool)]
        public bool TargetAvailable;
        public uint StatusFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigPathInfo
    {
        public DisplayConfigPathSourceInfo SourceInfo;
        public DisplayConfigPathTargetInfo TargetInfo;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigModeInfo
    {
        public uint InfoType;
        public uint Id;
        public DisplayConfigLuid AdapterId;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 48)]
        public byte[] Data;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayConfigSourceDeviceName
    {
        public uint Type;
        public uint Size;
        public DisplayConfigLuid AdapterId;
        public uint Id;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)]
        public string ViewGdiDeviceName;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigGetAdvancedColorInfo
    {
        public uint Type;
        public uint Size;
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigSetAdvancedColorState
    {
        public uint Type;
        public uint Size;
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint EnableAdvancedColor;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigGetAdvancedColorInfo2
    {
        public uint Type;
        public uint Size;
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint Value;
        public uint ColorEncoding;
        public uint BitsPerColorChannel;
        public uint ActiveColorMode;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DisplayConfigSetHdrState
    {
        public uint Type;
        public uint Size;
        public DisplayConfigLuid AdapterId;
        public uint Id;
        public uint EnableHdr;
    }
}
