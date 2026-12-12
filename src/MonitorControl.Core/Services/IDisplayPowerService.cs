namespace MonitorControl.Services;

/// <summary>
/// 全ディスプレイの省電力モード（画面 OFF）を制御するサービスインターフェースです。
/// </summary>
public interface IDisplayPowerService
{
    /// <summary>
    /// 現在のプラットフォームで画面 OFF 機能が利用可能かどうか。
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// すべてのディスプレイを省電力モード（画面 OFF）へ移行します。
    /// </summary>
    /// <param name="delay">キーを離す操作等で即座に復帰しないよう待機する遅延時間（null の場合は既定値を使用）。</param>
    /// <param name="cancellationToken">キャンセルトークン。</param>
    Task TurnOffDisplaysAsync(TimeSpan? delay = null, CancellationToken cancellationToken = default);
}
