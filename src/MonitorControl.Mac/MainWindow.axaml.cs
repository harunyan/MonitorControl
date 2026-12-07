using Avalonia.Controls;
using Avalonia.Input;
using MonitorControl.ViewModels;

namespace MonitorControl.Mac;

/// <summary>
/// MonitorControl.Mac のメインウィンドウです。
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel? _viewModel;

    /// <summary>
    /// デザイナー用にメインウィンドウを初期化します。
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
    }

    /// <summary>
    /// ViewModel を指定してメインウィンドウを初期化します。
    /// </summary>
    public MainWindow(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();
    }

    private void MonitorCanvas_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        _viewModel?.UpdateLayout(e.NewSize.Width, e.NewSize.Height);
    }

    private void HotkeyCaptureBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (_viewModel is null)
        {
            return;
        }

        // 修飾キー単体の押下はキャプチャ対象外にする
        if (e.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        uint modifiers = 0;
        if (e.KeyModifiers.HasFlag(KeyModifiers.Alt))
        {
            modifiers |= 0x0001;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            modifiers |= 0x0002;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            modifiers |= 0x0004;
        }
        if (e.KeyModifiers.HasFlag(KeyModifiers.Meta))
        {
            modifiers |= 0x0008;
        }

        if (modifiers == 0)
        {
            return;
        }

        var parts = new List<string>();
        if ((modifiers & 0x0002) != 0) parts.Add("Ctrl");
        if ((modifiers & 0x0001) != 0) parts.Add("Alt");
        if ((modifiers & 0x0004) != 0) parts.Add("Shift");
        if ((modifiers & 0x0008) != 0) parts.Add("Cmd/Win");
        parts.Add(e.Key.ToString());

        _viewModel.HotkeySettings.SetCapturedKey(modifiers, (uint)e.Key, string.Join(" + ", parts));
        e.Handled = true;
    }
}
