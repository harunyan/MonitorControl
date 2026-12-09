using System.Runtime.InteropServices;

namespace MonitorControl.Mac.Native;

/// <summary>
/// macOS CoreGraphics フレームワークのディスプレイ管理 API を提供します。
/// </summary>
internal static partial class CoreGraphicsNative
{
    private const string LibraryPath = "/System/Library/Frameworks/CoreGraphics.framework/CoreGraphics";

    [StructLayout(LayoutKind.Sequential)]
    public struct CGPoint
    {
        public double X;
        public double Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CGSize
    {
        public double Width;
        public double Height;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct CGRect
    {
        public CGPoint Origin;
        public CGSize Size;
    }

    [LibraryImport(LibraryPath)]
    public static partial int CGGetActiveDisplayList(
        uint maxDisplays,
        [Out] uint[]? activeDisplays,
        out uint displayCount);

    [LibraryImport(LibraryPath)]
    public static partial uint CGMainDisplayID();

    [LibraryImport(LibraryPath)]
    public static partial CGRect CGDisplayBounds(uint display);

    [LibraryImport(LibraryPath)]
    public static partial int CGDisplayIsBuiltin(uint display);

    [LibraryImport(LibraryPath)]
    public static partial uint CGDisplayVendorNumber(uint display);

    [LibraryImport(LibraryPath)]
    public static partial uint CGDisplayModelNumber(uint display);

    [LibraryImport(LibraryPath)]
    public static partial uint CGDisplaySerialNumber(uint display);

    [LibraryImport(LibraryPath)]
    public static partial int CGDisplayRegisterReconfigurationCallback(nint callback, nint userInfo);

    [LibraryImport(LibraryPath)]
    public static partial int CGDisplayRemoveReconfigurationCallback(nint callback, nint userInfo);
}
