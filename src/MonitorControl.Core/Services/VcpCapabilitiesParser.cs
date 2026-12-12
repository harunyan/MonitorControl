using System.Globalization;
using System.Text.RegularExpressions;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// DDC/CI の Capabilities 文字列を解析し、対応 VCP や入力ソース一覧を抽出するパーサーです。
/// </summary>
public static partial class VcpCapabilitiesParser
{
    private static readonly IReadOnlyDictionary<uint, string> StandardInputNames = new Dictionary<uint, string>
    {
        [0x01] = "VGA-1",
        [0x02] = "VGA-2",
        [0x03] = "DVI-1",
        [0x04] = "DVI-2",
        [0x05] = "Composite-1",
        [0x06] = "Composite-2",
        [0x07] = "S-Video-1",
        [0x08] = "S-Video-2",
        [0x09] = "Tuner-1",
        [0x0A] = "Tuner-2",
        [0x0B] = "Tuner-3",
        [0x0C] = "Component-1",
        [0x0D] = "Component-2",
        [0x0E] = "Component-3",
        [0x0F] = "DisplayPort-1",
        [0x10] = "DisplayPort-2",
        [0x11] = "HDMI-1",
        [0x12] = "HDMI-2",
        [0x13] = "HDMI-3",
        [0x1B] = "USB-C / DisplayPort-3"
    };

    [GeneratedRegex(@"vcp\s*\((.*)\)", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex VcpSectionRegex();

    [GeneratedRegex(@"\b60\s*\(([^)]*)\)", RegexOptions.IgnoreCase)]
    private static partial Regex InputSourceListRegex();

    /// <summary>
    /// 入力ソースコードに対応する表示名を取得します。
    /// </summary>
    public static string GetInputSourceName(uint code) =>
        StandardInputNames.TryGetValue(code, out var name)
            ? name
            : $"Input-{code:X2}";

    /// <summary>
    /// Capabilities の標準 VCP 0x60 ではなく独自コードを使用する既知機種向けの入力ソース一覧を取得します。
    /// </summary>
    public static bool TryGetMonitorInputOverrides(
        string? monitorId,
        string? friendlyName,
        out IReadOnlyList<InputSourceOption> overrides)
    {
        // REGZA RM-G277R (TSB-1B63) は Capabilities 上の 0x0F..0x12 に反応せず、
        // 実機では 0x05 (HDMI-1) / 0x06 (HDMI-2) / 0x07 (DisplayPort) / 0x08 (USB-C・仮) で動作する
        var isRegzaRmG277R =
            (!string.IsNullOrWhiteSpace(monitorId)
                && monitorId.StartsWith("TSB-1B63-", StringComparison.OrdinalIgnoreCase))
            || (!string.IsNullOrWhiteSpace(friendlyName)
                && friendlyName.Contains("RM-G277R", StringComparison.OrdinalIgnoreCase));

        if (isRegzaRmG277R)
        {
            overrides =
            [
                new InputSourceOption(0x05, "HDMI-1"),
                new InputSourceOption(0x06, "HDMI-2"),
                new InputSourceOption(0x07, "DisplayPort"),
                new InputSourceOption(0x08, "USB-C")
            ];
            return true;
        }

        overrides = [];
        return false;
    }

    /// <summary>
    /// 機種別の上書き定義または Capabilities 文字列から、モニターが対応する入力ソース一覧を解決します。
    /// </summary>
    public static IReadOnlyList<InputSourceOption> ResolveSupportedInputSources(
        DisplayMonitorInfo info,
        string? capabilities)
    {
        if (TryGetMonitorInputOverrides(info.Id, info.FriendlyName, out var overriddenInputs))
        {
            return overriddenInputs;
        }

        var parsedInputs = ParseInputSources(capabilities).ToList();
        if (info.InputSource is not null
            && parsedInputs.All(opt => opt.Code != info.InputSource.CurrentValue))
        {
            var currentCode = info.InputSource.CurrentValue;
            parsedInputs.Insert(0, new InputSourceOption(
                currentCode,
                GetInputSourceName(currentCode)));
        }

        return parsedInputs;
    }

    /// <summary>
    /// Capabilities 文字列から VCP 0x60（入力ソース）の対応値一覧を抽出します。
    /// </summary>
    public static IReadOnlyList<InputSourceOption> ParseInputSources(string? capabilities)
    {
        if (string.IsNullOrWhiteSpace(capabilities))
        {
            return [];
        }

        // vcp(...) セクション内の 60(...) を探索する
        var vcpMatch = VcpSectionRegex().Match(capabilities);
        var searchTarget = vcpMatch.Success ? vcpMatch.Groups[1].Value : capabilities;

        var inputMatch = InputSourceListRegex().Match(searchTarget);
        if (!inputMatch.Success)
        {
            return [];
        }

        var tokens = inputMatch.Groups[1].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var result = new List<InputSourceOption>(tokens.Length);
        var seen = new HashSet<uint>();

        foreach (var token in tokens)
        {
            if (uint.TryParse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)
                && seen.Add(code))
            {
                result.Add(new InputSourceOption(code, GetInputSourceName(code)));
            }
        }

        return result;
    }
}
