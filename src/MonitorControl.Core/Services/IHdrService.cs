namespace MonitorControl.Services;

/// <summary>
/// モニター単位の HDR (High Dynamic Range) 有効 / 無効を制御するサービスインターフェースです。
/// </summary>
public interface IHdrService
{
    /// <summary>
    /// 指定したディスプレイデバイス名（例: \\.\DISPLAY1）の HDR 状態を切り替えます。
    /// </summary>
    Task<bool> SetHdrEnabledAsync(
        string deviceName,
        bool enable,
        CancellationToken cancellationToken = default);
}
