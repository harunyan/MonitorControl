using System.Runtime.InteropServices;

namespace MonitorControl.Mac.Native;

/// <summary>
/// macOS DisplayServices フレームワークによる内蔵・Apple製ディスプレイ輝度制御 API を提供します。
/// </summary>
internal static partial class DisplayServicesNative
{
    private const string LibraryPath = "/System/Library/PrivateFrameworks/DisplayServices.framework/DisplayServices";

    [LibraryImport(LibraryPath)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static partial bool DisplayServicesCanChangeBrightness(uint display);

    [LibraryImport(LibraryPath)]
    public static partial int DisplayServicesGetBrightness(uint display, out float brightness);

    [LibraryImport(LibraryPath)]
    public static partial int DisplayServicesSetBrightness(uint display, float brightness);
}
