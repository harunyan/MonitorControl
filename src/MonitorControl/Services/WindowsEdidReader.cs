using Microsoft.Win32;

namespace MonitorControl.Services;

/// <summary>
/// Windows レジストリからモニターの EDID バイナリを読み取り、
/// 安定ハードウェアキーを生成する Windows 固有ヘルパーです。
/// </summary>
internal static class WindowsEdidReader
{
    /// <summary>
    /// monitorDevicePath（例: \\?\DISPLAY#BNQ796D#5&amp;...#{guid}）から
    /// 「メーカーID-製品コード-シリアル番号」形式の一意キーを生成します。
    /// 取得できない場合は null を返します。
    /// </summary>
    public static string? TryGetStableHardwareKey(string? monitorDevicePath)
    {
        if (!EdidParser.TryExtractDeviceIds(monitorDevicePath, out var hardwareId, out var instanceId))
        {
            return null;
        }

        var edidBytes = ReadEdidFromRegistry(hardwareId, instanceId);
        if (edidBytes is null || edidBytes.Length < 128)
        {
            return null;
        }

        return EdidParser.ParseHardwareKeyFromEdid(edidBytes, instanceId);
    }

    private static byte[]? ReadEdidFromRegistry(string hardwareId, string instanceId)
    {
        try
        {
            var subKeyPath = $@"SYSTEM\CurrentControlSet\Enum\DISPLAY\{hardwareId}\{instanceId}\Device Parameters";
            using var key = Registry.LocalMachine.OpenSubKey(subKeyPath, writable: false);
            return key?.GetValue("EDID") as byte[];
        }
        catch
        {
            return null;
        }
    }
}
