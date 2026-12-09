using System.Runtime.InteropServices;
using System.Text;

namespace MonitorControl.Mac.Native;

/// <summary>
/// macOS CoreFoundation フレームワークのネイティブ呼び出しと変換ヘルパーを提供します。
/// </summary>
internal static partial class CoreFoundationNative
{
    private const string LibraryPath = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    public const uint EncodingUtf8 = 0x08000100;
    public const int CfNumberSInt32Type = 3;

    [LibraryImport(LibraryPath)]
    public static partial void CFRelease(nint cf);

    [LibraryImport(LibraryPath)]
    public static partial nint CFRetain(nint cf);

    [LibraryImport(LibraryPath)]
    public static partial nuint CFGetTypeID(nint cf);

    [LibraryImport(LibraryPath)]
    public static partial nuint CFStringGetTypeID();

    [LibraryImport(LibraryPath)]
    public static partial nuint CFDataGetTypeID();

    [LibraryImport(LibraryPath)]
    public static partial nuint CFNumberGetTypeID();

    [LibraryImport(LibraryPath)]
    public static partial nuint CFDictionaryGetTypeID();

    [LibraryImport(LibraryPath, StringMarshalling = StringMarshalling.Utf8)]
    public static partial nint CFStringCreateWithCString(nint alloc, string cStr, uint encoding);

    [LibraryImport(LibraryPath)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static partial bool CFStringGetCString(nint theString, byte[] buffer, nint bufferSize, uint encoding);

    [LibraryImport(LibraryPath)]
    public static partial nint CFStringGetLength(nint theString);

    [LibraryImport(LibraryPath)]
    public static partial nint CFDictionaryGetValue(nint theDict, nint key);

    [LibraryImport(LibraryPath)]
    public static partial nint CFDictionaryGetCount(nint theDict);

    [LibraryImport(LibraryPath)]
    public static partial void CFDictionaryGetKeysAndValues(
        nint theDict,
        [Out] nint[]? keys,
        [Out] nint[]? values);

    [LibraryImport(LibraryPath)]
    public static partial nint CFDataGetLength(nint theData);

    [LibraryImport(LibraryPath)]
    public static partial nint CFDataGetBytePtr(nint theData);

    [LibraryImport(LibraryPath)]
    [return: MarshalAs(UnmanagedType.I1)]
    public static partial bool CFNumberGetValue(nint number, int theType, out int valuePtr);

    /// <summary>
    /// CFStringRef からマネージド文字列を読み取ります。
    /// </summary>
    public static string? ReadString(nint cfString)
    {
        if (cfString == 0 || CFGetTypeID(cfString) != CFStringGetTypeID())
        {
            return null;
        }

        var length = CFStringGetLength(cfString);
        var bufferSize = Math.Max(256, (int)length * 4 + 1);
        var buffer = new byte[bufferSize];
        if (!CFStringGetCString(cfString, buffer, bufferSize, EncodingUtf8))
        {
            return null;
        }

        var nullIndex = Array.IndexOf(buffer, (byte)0);
        var byteCount = nullIndex >= 0 ? nullIndex : buffer.Length;
        return Encoding.UTF8.GetString(buffer, 0, byteCount);
    }

    /// <summary>
    /// CFDataRef からバイト配列を読み取ります。
    /// </summary>
    public static byte[]? ReadData(nint cfData)
    {
        if (cfData == 0 || CFGetTypeID(cfData) != CFDataGetTypeID())
        {
            return null;
        }

        var length = (int)CFDataGetLength(cfData);
        if (length <= 0)
        {
            return null;
        }

        var ptr = CFDataGetBytePtr(cfData);
        if (ptr == 0)
        {
            return null;
        }

        var bytes = new byte[length];
        Marshal.Copy(ptr, bytes, 0, length);
        return bytes;
    }

    /// <summary>
    /// CFNumberRef から 32bit 整数を読み取ります。
    /// </summary>
    public static int? ReadInt32(nint cfNumber)
    {
        if (cfNumber == 0 || CFGetTypeID(cfNumber) != CFNumberGetTypeID())
        {
            return null;
        }

        return CFNumberGetValue(cfNumber, CfNumberSInt32Type, out var value) ? value : null;
    }

    /// <summary>
    /// CFDictionaryRef から指定キーの値を取得します。
    /// </summary>
    public static nint GetDictionaryValue(nint dict, string key)
    {
        if (dict == 0 || CFGetTypeID(dict) != CFDictionaryGetTypeID())
        {
            return 0;
        }

        var cfKey = CFStringCreateWithCString(0, key, EncodingUtf8);
        if (cfKey == 0)
        {
            return 0;
        }

        try
        {
            return CFDictionaryGetValue(dict, cfKey);
        }
        finally
        {
            CFRelease(cfKey);
        }
    }
}
