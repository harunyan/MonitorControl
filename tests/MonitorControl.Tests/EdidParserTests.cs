using System.Buffers.Binary;
using System.Text;
using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// EdidParser の EDID バイナリ解析および PnP プレフィックス抽出の単体テストです。
/// </summary>
public sealed class EdidParserTests
{
    [Fact]
    public void TryExtractPnpPrefix_ParsesValidDevicePath()
    {
        const string path = @"\\?\DISPLAY#BNQ7953#5&1970c1db&0&UID37124#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}";

        var prefix = EdidParser.TryExtractPnpPrefix(path);

        Assert.Equal(@"DISPLAY\BNQ7953\5&1970c1db&0&UID37124", prefix);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(@"\\?\USB#VID_1234#5678")]
    public void TryExtractPnpPrefix_ReturnsNull_ForInvalidPaths(string? path)
    {
        Assert.Null(EdidParser.TryExtractPnpPrefix(path));
    }

    [Fact]
    public void ParseHardwareKeyFromEdid_ExtractsManufacturerProductAndAsciiSerial()
    {
        var edid = BuildEdid(manufacturer: "BNQ", productCode: 0x7953, numericSerial: 0x12345678, asciiSerial: "L2M00614019");

        var key = EdidParser.ParseHardwareKeyFromEdid(edid, "fallback_instance");

        Assert.Equal("BNQ-7953-L2M00614019", key);
    }

    [Fact]
    public void ParseHardwareKeyFromEdid_FallsBackToNumericSerial_WhenAsciiDescriptorAbsent()
    {
        var edid = BuildEdid(manufacturer: "DEL", productCode: 0x422C, numericSerial: 0x0A0B0C0D, asciiSerial: null);

        var key = EdidParser.ParseHardwareKeyFromEdid(edid, "fallback_instance");

        Assert.Equal("DEL-422C-0A0B0C0D", key);
    }

    [Fact]
    public void ParseHardwareKeyFromEdid_FallsBackToInstanceId_WhenAllSerialsEmpty()
    {
        var edid = BuildEdid(manufacturer: "IOD", productCode: 0x1B20, numericSerial: 0, asciiSerial: null);

        var key = EdidParser.ParseHardwareKeyFromEdid(edid, "5&30bd20f&1&UID41219");

        Assert.Equal("IOD-1B20-5&30bd20f&1&UID41219", key);
    }

    [Fact]
    public void TryExtractDeviceIds_ParsesValidAndRejectsInvalidPaths()
    {
        Assert.True(EdidParser.TryExtractDeviceIds(
            @"\\?\DISPLAY#TSB1B63#5&30bd20f&1&UID41221#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}",
            out var hw,
            out var inst));
        Assert.Equal("TSB1B63", hw);
        Assert.Equal("5&30bd20f&1&UID41221", inst);

        Assert.True(EdidParser.TryExtractDeviceIds("DISPLAY#BNQ7953#12345", out hw, out inst));
        Assert.Equal("BNQ7953", hw);
        Assert.Equal("12345", inst);

        Assert.False(EdidParser.TryExtractDeviceIds(null, out _, out _));
        Assert.False(EdidParser.TryExtractDeviceIds("", out _, out _));
        Assert.False(EdidParser.TryExtractDeviceIds(@"\\?\USB#VID_1234#1", out _, out _));
        Assert.False(EdidParser.TryExtractDeviceIds(@"DISPLAY#ONLYTWO", out _, out _));
    }

    [Fact]
    public void ParseHardwareKeyFromEdid_UsesNumericSerialAndHexManufacturerFallback()
    {
        var edid = new byte[128];
        // 無効なメーカービット (0x0000) -> "0000" フォールバック
        BinaryPrimitives.WriteUInt16LittleEndian(edid.AsSpan(10, 2), 0x1234);
        BinaryPrimitives.WriteUInt32LittleEndian(edid.AsSpan(12, 4), 0x00ABCDEF);

        var key = EdidParser.ParseHardwareKeyFromEdid(edid, "FALLBACK");
        Assert.Equal("0000-1234-00ABCDEF", key);
    }

    private static byte[] BuildEdid(string manufacturer, ushort productCode, uint numericSerial, string? asciiSerial)
    {
        var edid = new byte[128];

        // 3文字の PnP ID を 5bit×3 にパック (1='A' .. 26='Z')
        var packedMfg = (ushort)(
            ((manufacturer[0] - 'A' + 1) << 10) |
            ((manufacturer[1] - 'A' + 1) << 5) |
            (manufacturer[2] - 'A' + 1));

        BinaryPrimitives.WriteUInt16BigEndian(edid.AsSpan(8, 2), packedMfg);
        BinaryPrimitives.WriteUInt16LittleEndian(edid.AsSpan(10, 2), productCode);
        BinaryPrimitives.WriteUInt32LittleEndian(edid.AsSpan(12, 4), numericSerial);

        if (!string.IsNullOrEmpty(asciiSerial))
        {
            // Descriptor 1 (Offset 54) に 0xFF シリアルブロックを書き込む
            edid[54] = 0x00;
            edid[55] = 0x00;
            edid[56] = 0x00;
            edid[57] = 0xFF;
            var bytes = Encoding.ASCII.GetBytes(asciiSerial.PadRight(13, ' '));
            Array.Copy(bytes, 0, edid, 59, Math.Min(13, bytes.Length));
        }

        return edid;
    }
}
