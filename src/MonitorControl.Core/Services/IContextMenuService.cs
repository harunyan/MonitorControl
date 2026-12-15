namespace MonitorControl.Services;

/// <summary>
/// エクスプローラー／デスクトップの右クリックメニューへの登録を管理するサービスインターフェースです。
/// </summary>
public interface IContextMenuService
{
    /// <summary>
    /// 現在のプラットフォームで右クリックメニュー登録機能が利用可能かどうか。
    /// </summary>
    bool IsSupported { get; }

    /// <summary>
    /// 現在右クリックメニューに登録されているかどうか。
    /// </summary>
    bool IsEnabled { get; }

    /// <summary>
    /// 右クリックメニューへの登録状態を設定します。
    /// </summary>
    void SetEnabled(bool enabled);
}
