using MonitorControl.Models;
using Wpf.Ui.Controls;

namespace MonitorControl.Services;

/// <summary>
/// WPF の OsdWindow を用いて OSD 表示を行うサービス実装です。
/// </summary>
public sealed class WpfOsdService : IOsdService
{
    private readonly OsdWindow _osdWindow;

    /// <summary>
    /// WpfOsdService を初期化します。
    /// </summary>
    public WpfOsdService(OsdWindow osdWindow)
    {
        _osdWindow = osdWindow;
    }

    /// <inheritdoc />
    public void ShowLevel(
        string monitorName,
        string actionLabel,
        double value,
        OsdIconKind iconKind,
        MonitorBounds targetBounds)
    {
        var symbol = iconKind switch
        {
            OsdIconKind.Brightness => SymbolRegular.BrightnessHigh24,
            OsdIconKind.Contrast => SymbolRegular.DarkTheme24,
            _ => SymbolRegular.BrightnessHigh24
        };

        _osdWindow.ShowLevel(monitorName, actionLabel, value, symbol, targetBounds);
    }

    /// <inheritdoc />
    public void ShowInputSwitch(
        string monitorName,
        string inputName,
        MonitorBounds targetBounds)
    {
        _osdWindow.ShowInputSwitch(monitorName, inputName, targetBounds);
    }
}
