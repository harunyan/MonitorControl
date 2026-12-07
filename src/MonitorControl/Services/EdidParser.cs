using System.Buffers.Binary;
using System.Text;
using Microsoft.Win32;

namespace MonitorControl.Services;

/// <summary>
/// Windows レジストリからモニターの EDID バイナリを取得し、
/// メーカー ID・製品コード・シリアル番号を抽出するヘルパークラスです。
/// </summary>
internal static class EdidParser
{
    /// <summary>
    /// monitorDevicePath（例: \\?\DISPLAY#LEN4037#4&amp;...#{guid}）から
    /// WMI InstanceName の照合に使える PnP プレフィックス（例: DISPLAY\LEN4037\4&amp;...）を抽出します。
    /// </summary>
    public static string? TryExtractPnpPrefix(string? monitorDevicePath)
    {
        if (string.IsNullOrWhiteSpace(monitorDevicePath))
        {
            return null;
        }

        var trimmed = monitorDevicePath;
        if (trimmed.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            trimmed = trimmed[4..];
        }

        var parts = trimmed.Split('#', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !parts[0].Equals("DISPLAY", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return $@"{parts[0]}\{parts[1]}\{parts[2]}";
    }

    /// <summary>
    /// monitorDevicePath（例: \\?\DISPLAY#BNQ796D#5&amp;...#{guid}）から
    /// 「メーカーID-製品コード-シリアル番号」形式の一意キーを生成します。
    /// 取得できない場合は null を返します。
    /// </summary>
    public static string? TryGetStableHardwareKey(string? monitorDevicePath)
    {
        if (string.IsNullOrWhiteSpace(monitorDevicePath))
        {
            return null;
        }

        // \\?\DISPLAY#<HardwareId>#<InstanceId>#{Guid} の形式を分解する
        var trimmed = monitorDevicePath;
        if (trimmed.StartsWith(@"\\?\", StringComparison.Ordinal))
        {
            trimmed = trimmed[4..];
        }

        var parts = trimmed.Split('#', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !parts[0].Equals("DISPLAY", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var hardwareId = parts[1];
        var instanceId = parts[2];

        var edidBytes = ReadEdidFromRegistry(hardwareId, instanceId);
        if (edidBytes is null || edidBytes.Length < 128)
        {
            return null;
        }

        return ParseHardwareKeyFromEdid(edidBytes, instanceId);
    }

    /// <summary>
    /// 生の EDID バイナリから「メーカーID-製品コード-シリアル番号」形式の一意キーを生成します。
    /// </summary>
    internal static string ParseHardwareKeyFromEdid(byte[] edidBytes, string fallbackInstanceId)
    {
        var manufacturer = ParseManufacturerId(edidBytes);
        var productCode = BinaryPrimitives.ReadUInt16LittleEndian(edidBytes.AsSpan(10, 2));
        var serial = ParseSerialNumber(edidBytes);

        // シリアル番号が空・0 のみの機種ではインスタンス ID で区別する
        var serialPart = !string.IsNullOrWhiteSpace(serial)
            ? serial
            : fallbackInstanceId;

        return $"{manufacturer}-{productCode:X4}-{serialPart}";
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

    private static string ParseManufacturerId(byte[] edid)
    {
        // Offset 8..9 (Big Endian): 上位から 1bit 予約 + 5bit×3文字 (1='A' .. 26='Z')
        var raw = BinaryPrimitives.ReadUInt16BigEndian(edid.AsSpan(8, 2));
        var c1 = (char)(((raw >> 10) & 0x1F) + 'A' - 1);
        var c2 = (char)(((raw >> 5) & 0x1F) + 'A' - 1);
        var c3 = (char)((raw & 0x1F) + 'A' - 1);

        if (c1 is >= 'A' and <= 'Z' && c2 is >= 'A' and <= 'Z' && c3 is >= 'A' and <= 'Z')
        {
            return new string([c1, c2, c3]);
        }

        return $"{raw:X4}";
    }

    private static string? ParseSerialNumber(byte[] edid)
    {
        // Detailed Timing / Monitor Descriptor (Offset 54..125, 各 18 バイト×4) から 0xFF (シリアル文字列) を探す
        for (var offset = 54; offset <= 108; offset += 18)
        {
            if (edid[offset] == 0x00
                && edid[offset + 1] == 0x00
                && edid[offset + 2] == 0x00
                && edid[offset + 3] == 0xFF)
            {
                var rawText = Encoding.ASCII.GetString(edid, offset + 5, 13);
                var cleaned = rawText.Split('\n', '\r', '\0')[0].Trim();
                if (!string.IsNullOrWhiteSpace(cleaned))
                {
                    return SanitizeIdSegment(cleaned);
                }
            }
        }

        // 文字列ディスクリプタがない場合は Offset 12..15 の 32bit 数値シリアルを使う
        var numericSerial = BinaryPrimitives.ReadUInt32LittleEndian(edid.AsSpan(12, 4));
        return numericSerial != 0 ? $"{numericSerial:X8}" : null;
    }

    private static string SanitizeIdSegment(string value)
    {
        var sb = new StringBuilder(value.Length);
        foreach (var ch in value)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
            {
                sb.Append(ch);
            }
        }

        return sb.ToString();
    }
}
