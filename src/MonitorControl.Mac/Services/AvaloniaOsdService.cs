using Avalonia.Threading;
using MonitorControl.Mac;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Avalonia の OsdWindow を用いて OSD 表示を行うサービス実装です。
/// </summary>
public sealed class AvaloniaOsdService : IOsdService
{
    private OsdWindow? _osdWindow;

    /// <inheritdoc />
    public void ShowLevel(
        string monitorName,
        string actionLabel,
        double value,
        OsdIconKind iconKind,
        MonitorBounds targetBounds)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var window = GetOrCreateWindow();
            window.ShowLevel(monitorName, actionLabel, value, iconKind, targetBounds);
        });
    }

    /// <inheritdoc />
    public void ShowInputSwitch(
        string monitorName,
        string inputName,
        MonitorBounds targetBounds)
    {
        Dispatcher.UIThread.Post(() =>
        {
            var window = GetOrCreateWindow();
            window.ShowInputSwitch(monitorName, inputName, targetBounds);
        });
    }

    private OsdWindow GetOrCreateWindow()
    {
        _osdWindow ??= new OsdWindow();
        return _osdWindow;
    }
}
