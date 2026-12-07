namespace MonitorControl.Services;

/// <summary>
/// WMI (WmiMonitorBrightness) から取得した内蔵ディスプレイの輝度情報です。
/// </summary>
/// <param name="InstanceName">WMI インスタンス名（例: DISPLAY\LEN4037\4&amp;..._0）。</param>
/// <param name="CurrentBrightness">現在の輝度（0〜100）。</param>
public sealed record WmiBrightnessMonitorInfo(string InstanceName, byte CurrentBrightness);

/// <summary>
/// ノート PC 内蔵ディスプレイなどの輝度を WMI 経由で制御するサービスインターフェースです。
/// </summary>
public interface IWmiBrightnessService : IDisposable
{
    /// <summary>
    /// WMI 輝度制御に対応している内蔵ディスプレイ一覧と現在輝度を取得します。
    /// </summary>
    Task<IReadOnlyList<WmiBrightnessMonitorInfo>> GetBrightnessMonitorsAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// デバウンス付きで指定インスタンスの WMI 輝度 (0〜100) を設定します。
    /// </summary>
    Task<bool> SetBrightnessDebouncedAsync(
        string monitorId,
        string instanceName,
        byte brightness,
        TimeSpan? delay = null,
        CancellationToken cancellationToken = default);
}
