using System.Runtime.InteropServices;

namespace MonitorControl.Mac.Native;

/// <summary>
/// macOS IOKit / CoreDisplay のネイティブ呼び出しと I2C (IOAVService) 操作を提供します。
/// </summary>
internal static partial class IOKitNative
{
    private const string IoKitPath = "/System/Library/Frameworks/IOKit.framework/IOKit";
    private const string CoreDisplayPath = "/System/Library/Frameworks/CoreDisplay.framework/CoreDisplay";

    public const uint KIoReturnSuccess = 0;

    [LibraryImport(IoKitPath, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint IOServiceMatching(string name);

    [LibraryImport(IoKitPath)]
    public static partial int IOServiceGetMatchingServices(uint mainPort, nint matching, out uint existing);

    [LibraryImport(IoKitPath)]
    public static partial uint IOIteratorNext(uint iterator);

    [LibraryImport(IoKitPath)]
    public static partial int IOObjectRelease(uint obj);

    [LibraryImport(IoKitPath)]
    public static partial nint IORegistryEntryCreateCFProperty(
        uint entry,
        nint key,
        nint allocator,
        uint options);

    [LibraryImport(IoKitPath, StringMarshalling = StringMarshalling.Utf8)]
    public static partial int IORegistryEntryGetParentEntry(uint entry, string plane, out uint parent);

    [LibraryImport(IoKitPath)]
    public static partial int IORegistryEntryGetName(uint entry, [Out] byte[] name);

    [LibraryImport(IoKitPath)]
    public static partial nint IOAVServiceCreateWithService(nint allocator, uint service);

    [LibraryImport(IoKitPath)]
    public static partial int IOAVServiceReadI2C(
        nint service,
        uint chipAddress,
        uint offset,
        [Out] byte[] outputBuffer,
        uint outputBufferSize);

    [LibraryImport(IoKitPath)]
    public static partial int IOAVServiceWriteI2C(
        nint service,
        uint chipAddress,
        uint offset,
        [In] byte[] inputBuffer,
        uint inputBufferSize);

    [LibraryImport(CoreDisplayPath)]
    public static partial nint CoreDisplay_DisplayCreateInfoDictionary(uint display);

    /// <summary>
    /// IORegistryEntry から文字列プロパティを読み取ります。
    /// </summary>
    public static string? ReadRegistryStringProperty(uint entry, string key)
    {
        var cfKey = CoreFoundationNative.CFStringCreateWithCString(
            0, key, CoreFoundationNative.EncodingUtf8);
        if (cfKey == 0)
        {
            return null;
        }

        try
        {
            var cfValue = IORegistryEntryCreateCFProperty(entry, cfKey, 0, 0);
            if (cfValue == 0)
            {
                return null;
            }

            try
            {
                return CoreFoundationNative.ReadString(cfValue);
            }
            finally
            {
                CoreFoundationNative.CFRelease(cfValue);
            }
        }
        finally
        {
            CoreFoundationNative.CFRelease(cfKey);
        }
    }

    /// <summary>
    /// IORegistryEntry からバイト配列プロパティを読み取ります。
    /// </summary>
    public static byte[]? ReadRegistryDataProperty(uint entry, string key)
    {
        var cfKey = CoreFoundationNative.CFStringCreateWithCString(
            0, key, CoreFoundationNative.EncodingUtf8);
        if (cfKey == 0)
        {
            return null;
        }

        try
        {
            var cfValue = IORegistryEntryCreateCFProperty(entry, cfKey, 0, 0);
            if (cfValue == 0)
            {
                return null;
            }

            try
            {
                return CoreFoundationNative.ReadData(cfValue);
            }
            finally
            {
                CoreFoundationNative.CFRelease(cfValue);
            }
        }
        finally
        {
            CoreFoundationNative.CFRelease(cfKey);
        }
    }
}
