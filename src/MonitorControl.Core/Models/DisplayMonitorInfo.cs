namespace MonitorControl.Models;

/// <summary>
/// 検出されたディスプレイモニターの構成情報および DDC/CI 状態を表します。
/// </summary>
public sealed class DisplayMonitorInfo
{
    /// <summary>画面表示や識別用の連番（1始まり）。</summary>
    public required int Index { get; init; }

    /// <summary>一意なモニター識別子（GDI デバイス名と物理インデックスの組み合わせ）。</summary>
    public required string Id { get; init; }

    /// <summary>GDI デバイス名（例: \\.\DISPLAY1）。</summary>
    public required string DeviceName { get; init; }

    /// <summary>ユーザー向け表示名（例: DELL U2723QE）。</summary>
    public required string FriendlyName { get; init; }

    /// <summary>物理モニターのドライバ説明文。</summary>
    public required string PhysicalDescription { get; init; }

    /// <summary>Windows の HMONITOR ハンドル値。</summary>
    public required nint MonitorHandle { get; init; }

    /// <summary>同一 HMONITOR 内の物理モニターインデックス。</summary>
    public required uint PhysicalMonitorIndex { get; init; }

    /// <summary>仮想デスクトップ上の配置座標と解像度。</summary>
    public required MonitorBounds Bounds { get; init; }

    /// <summary>プライマリモニターかどうか。</summary>
    public required bool IsPrimary { get; init; }

    /// <summary>DDC/CI による制御に対応しているかどうか。</summary>
    public bool IsDdcSupported { get; set; }

    /// <summary>WMI による内蔵ディスプレイ輝度制御に対応しているかどうか。</summary>
    public bool IsWmiBrightnessSupported { get; set; }

    /// <summary>WMI (WmiMonitorBrightness) のインスタンス名。</summary>
    public string? WmiInstanceName { get; set; }

    /// <summary>OS 上で HDR 切り替えに対応しているかどうか。</summary>
    public bool IsHdrSupported { get; set; }

    /// <summary>現在 HDR が有効になっているかどうか。</summary>
    public bool IsHdrEnabled { get; set; }

    /// <summary>現在取得されている輝度（0〜100% 目安、または生値）。</summary>
    public VcpFeatureValue? Brightness { get; set; }

    /// <summary>現在取得されているコントラスト。</summary>
    public VcpFeatureValue? Contrast { get; set; }

    /// <summary>現在取得されている入力ソース (VCP 0x60)。</summary>
    public VcpFeatureValue? InputSource { get; set; }

    /// <summary>Capabilities から解析された対応入力ソース一覧。</summary>
    public IReadOnlyList<InputSourceOption> SupportedInputSources { get; set; } = [];

    /// <summary>モニターから取得した生の Capabilities 文字列（診断用）。</summary>
    public string? RawCapabilities { get; set; }

    /// <summary>最後に発生したエラーメッセージ（未発生時は null）。</summary>
    public string? LastError { get; set; }
}
