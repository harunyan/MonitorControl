using Avalonia.Threading;

namespace MonitorControl.Services;

/// <summary>
/// Avalonia の Dispatcher.UIThread を用いて UI スレッドへ処理をディスパッチする実装です。
/// </summary>
public sealed class AvaloniaDispatcherService : IDispatcherService
{
    /// <inheritdoc />
    public void InvokeAsync(Func<Task> action)
    {
        Dispatcher.UIThread.Post(() => _ = action());
    }
}
