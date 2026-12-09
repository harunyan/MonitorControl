using MonitorControl.Mac.Native;

namespace MonitorControl.Services;

/// <summary>
/// CoreDisplay からディスプレイの EDID および表示名を取得するヘルパーです。
/// </summary>
internal static class MacDisplayEdidHelper
{
    /// <summary>
    /// 指定された CGDirectDisplayID の EDID バイト列と製品名を取得します。
    /// </summary>
    public static (byte[]? Edid, string? ProductName) GetDisplayInfo(uint displayId)
    {
        try
        {
            var dict = IOKitNative.CoreDisplay_DisplayCreateInfoDictionary(displayId);
            if (dict == 0)
            {
                return (null, null);
            }

            try
            {
                var edidRef = CoreFoundationNative.GetDictionaryValue(dict, "IODisplayEDID");
                if (edidRef == 0)
                {
                    edidRef = CoreFoundationNative.GetDictionaryValue(dict, "IODisplayEDIDOriginal");
                }

                var edid = CoreFoundationNative.ReadData(edidRef);
                var productName = ReadLocalizedProductName(dict);
                return (edid, productName);
            }
            finally
            {
                CoreFoundationNative.CFRelease(dict);
            }
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException)
        {
            return (null, null);
        }
    }

    private static string? ReadLocalizedProductName(nint displayInfoDict)
    {
        var namesDict = CoreFoundationNative.GetDictionaryValue(displayInfoDict, "DisplayProductName");
        if (namesDict == 0
            || CoreFoundationNative.CFGetTypeID(namesDict) != CoreFoundationNative.CFDictionaryGetTypeID())
        {
            return null;
        }

        // まず英語表記を優先し、存在しない場合は辞書の先頭エントリを使用する
        var enName = CoreFoundationNative.ReadString(
            CoreFoundationNative.GetDictionaryValue(namesDict, "en_US"));
        if (!string.IsNullOrWhiteSpace(enName))
        {
            return enName;
        }

        var count = (int)CoreFoundationNative.CFDictionaryGetCount(namesDict);
        if (count <= 0)
        {
            return null;
        }

        var keys = new nint[count];
        var values = new nint[count];
        CoreFoundationNative.CFDictionaryGetKeysAndValues(namesDict, keys, values);
        for (var i = 0; i < count; i++)
        {
            var text = CoreFoundationNative.ReadString(values[i]);
            if (!string.IsNullOrWhiteSpace(text))
            {
                return text;
            }
        }

        return null;
    }
}
