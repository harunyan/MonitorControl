namespace MonitorControl.Models;

/// <summary>
/// DDC/CI から取得した VCP 機能の現在値・最大値・種別を表します。
/// </summary>
/// <param name="Code">VCP コード。</param>
/// <param name="CurrentValue">現在の設定値。</param>
/// <param name="MaximumValue">設定可能な最大値。</param>
/// <param name="IsContinuous">連続値（スライダー等で調整可能）かどうか。</param>
public sealed record VcpFeatureValue(
    byte Code,
    uint CurrentValue,
    uint MaximumValue,
    bool IsContinuous)
{
    /// <summary>
    /// 0〜100 のパーセンテージに正規化した現在値を取得します。
    /// </summary>
    public int Percentage => MaximumValue == 0
        ? 0
        : (int)Math.Clamp(Math.Round((double)CurrentValue / MaximumValue * 100.0), 0, 100);
}
