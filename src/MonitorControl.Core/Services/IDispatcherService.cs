namespace MonitorControl.Services;

/// <summary>
/// バックグラウンドスレッドから UI スレッドへ処理をディスパッチするサービスインターフェースです。
/// </summary>
public interface IDispatcherService
{
    /// <summary>
    /// 指定された非同期処理を UI スレッド上で実行します。
    /// </summary>
    void InvokeAsync(Func<Task> action);
}
