using System.Runtime.InteropServices;

namespace MonitorControl.Mac.Native;

/// <summary>
/// macOS Carbon Event Manager (HIToolbox) を用いたグローバルホットキー API を提供します。
/// </summary>
internal static partial class CarbonHotkeyNative
{
    private const string LibraryPath = "/System/Library/Frameworks/Carbon.framework/Carbon";

    public const uint KEventClassKeyboard = 0x6B657962; // 'keyb'
    public const uint KEventHotKeyPressed = 5;
    public const uint KEventParamDirectObject = 0x2D2D2D2D; // '----'
    public const uint TypeEventHotKeyID = 0x686B6964; // 'hkid'

    // Carbon 修飾キーマスク
    public const uint CmdKey = 1 << 8;     // 0x0100
    public const uint ShiftKey = 1 << 9;   // 0x0200
    public const uint OptionKey = 1 << 11; // 0x0800
    public const uint ControlKey = 1 << 12; // 0x1000

    [StructLayout(LayoutKind.Sequential)]
    public struct EventTypeSpec
    {
        public uint EventClass;
        public uint EventKind;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct EventHotKeyID
    {
        public uint Signature;
        public uint Id;
    }

    [LibraryImport(LibraryPath)]
    public static partial nint GetApplicationEventTarget();

    [LibraryImport(LibraryPath)]
    public static partial int InstallEventHandler(
        nint inTarget,
        nint inHandler,
        uint inNumTypes,
        [In] EventTypeSpec[] inList,
        nint inUserData,
        out nint outRef);

    [LibraryImport(LibraryPath)]
    public static partial int RemoveEventHandler(nint inHandlerRef);

    [LibraryImport(LibraryPath)]
    public static partial int RegisterEventHotKey(
        uint inHotKeyCode,
        uint inHotKeyModifiers,
        EventHotKeyID inHotKeyID,
        nint inTarget,
        uint inOptions,
        out nint outRef);

    [LibraryImport(LibraryPath)]
    public static partial int UnregisterEventHotKey(nint inHotKeyRef);

    [LibraryImport(LibraryPath)]
    public static partial int GetEventParameter(
        nint inEvent,
        uint inName,
        uint inDesiredType,
        nint outActualType,
        uint inBufferSize,
        nint outActualSize,
        out EventHotKeyID outData);
}
