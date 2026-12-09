using MonitorControl.Services;

namespace MonitorControl.Tests;

/// <summary>
/// VcpCapabilitiesParser の Capabilities 解析および入力名マッピングの単体テストです。
/// </summary>
public sealed class VcpCapabilitiesParserTests
{
    [Fact]
    public void ParseInputSources_ExtractsAllInputsFromRealBenqCapabilities()
    {
        const string cap =
            "(prot(monitor)type(LCD)model(EW2780U)cmds(01 02 03 07 0C E3 F3)" +
            "vcp(02 04 05 08 0B 0C 10 12 14(04 05 08 0B) 16 18 1A 52 60(0F 10 11 12) 62 " +
            "CC(01 02 03) D6(01 05) F9)mswhql(1)asset_eep(40)mccs_ver(2.2))";

        var inputs = VcpCapabilitiesParser.ParseInputSources(cap);

        Assert.Collection(
            inputs,
            x => Assert.Equal((0x0Fu, "DisplayPort-1"), (x.Code, x.Name)),
            x => Assert.Equal((0x10u, "DisplayPort-2"), (x.Code, x.Name)),
            x => Assert.Equal((0x11u, "HDMI-1"), (x.Code, x.Name)),
            x => Assert.Equal((0x12u, "HDMI-2"), (x.Code, x.Name)));
    }

    [Fact]
    public void ParseInputSources_DeduplicatesRepeatedCodes()
    {
        const string cap = "(vcp(10 60(11 12 11 0F)))";

        var inputs = VcpCapabilitiesParser.ParseInputSources(cap);

        Assert.Equal([0x11u, 0x12u, 0x0Fu], inputs.Select(i => i.Code));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("(vcp(10 12))")]
    public void ParseInputSources_ReturnsEmpty_WhenInputListMissing(string? cap)
    {
        Assert.Empty(VcpCapabilitiesParser.ParseInputSources(cap));
    }

    [Theory]
    [InlineData(0x01u, "VGA-1")]
    [InlineData(0x0Fu, "DisplayPort-1")]
    [InlineData(0x11u, "HDMI-1")]
    [InlineData(0x99u, "Input-99")]
    public void GetInputSourceName_ReturnsExpectedLabel(uint code, string expected)
    {
        Assert.Equal(expected, VcpCapabilitiesParser.GetInputSourceName(code));
    }

    [Fact]
    public void TryGetMonitorInputOverrides_ReturnsCustomInputs_ForRegzaRmG277R()
    {
        var matched = VcpCapabilitiesParser.TryGetMonitorInputOverrides(
            "TSB-1B63-37G31059#0",
            "RM-G277R",
            out var overrides);

        Assert.True(matched);
        Assert.Collection(
            overrides,
            x => Assert.Equal((0x05u, "HDMI-1"), (x.Code, x.Name)),
            x => Assert.Equal((0x06u, "HDMI-2"), (x.Code, x.Name)),
            x => Assert.Equal((0x07u, "DisplayPort"), (x.Code, x.Name)),
            x => Assert.Equal((0x08u, "USB-C"), (x.Code, x.Name)));
    }

    [Fact]
    public void TryGetMonitorInputOverrides_ReturnsFalse_ForOtherMonitors()
    {
        var matched = VcpCapabilitiesParser.TryGetMonitorInputOverrides(
            "BNQ-7953-L2M00614019#0",
            "BenQ EW2780U",
            out var overrides);

        Assert.False(matched);
        Assert.Empty(overrides);
    }
}
