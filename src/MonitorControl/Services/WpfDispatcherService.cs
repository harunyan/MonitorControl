using System.Windows;

namespace MonitorControl.Services;

/// <summary>
/// WPF の Application.Current.Dispatcher を用いて UI スレッドへ処理をディスパッチする実装です。
/// </summary>
public sealed class WpfDispatcherService : IDispatcherService
{
    /// <inheritdoc />
    public void InvokeAsync(Func<Task> action)
    {
        Application.Current?.Dispatcher.InvokeAsync(action);
    }
}
