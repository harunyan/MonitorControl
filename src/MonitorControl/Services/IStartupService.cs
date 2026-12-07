namespace MonitorControl.Services;

/// <summary>
/// Windows サインイン時のアプリケーション自動起動設定を管理するサービスインターフェースです。
/// </summary>
public interface IStartupService
{
    /// <summary>自動起動が現在有効になっているかどうかを取得します。</summary>
    bool IsEnabled { get; }

    /// <summary>自動起動の有効 / 無効を切り替えます。</summary>
    void SetEnabled(bool enabled);
}
