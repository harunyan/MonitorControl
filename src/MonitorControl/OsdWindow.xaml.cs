using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using MonitorControl.Models;
using MonitorControl.Services;
using Wpf.Ui.Controls;

namespace MonitorControl;

/// <summary>
/// ホットキー操作時に対象モニターへ半透明の視覚フィードバックを表示する OSD ウィンドウです。
/// </summary>
public partial class OsdWindow : Window
{
    private static readonly TimeSpan DisplayDuration = TimeSpan.FromMilliseconds(1400);
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(220);

    private readonly DispatcherTimer _hideTimer;

    /// <summary>
    /// OsdWindow を初期化します。
    /// </summary>
    public OsdWindow()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer { Interval = DisplayDuration };
        _hideTimer.Tick += OnHideTimerTick;
    }

    /// <summary>
    /// 輝度・コントラストなどの数値変更 OSD を表示します。
    /// </summary>
    public void ShowLevel(
        string monitorName,
        string actionLabel,
        double percentage,
        SymbolRegular icon,
        MonitorBounds targetBounds)
    {
        MonitorNameText.Text = monitorName;
        ActionIcon.Symbol = icon;
        ActionLabelText.Text = actionLabel;
        ValueText.Text = $"{percentage:0.#}%";
        LevelProgressBar.Value = Math.Clamp(percentage, 0, 100);
        LevelProgressBar.Visibility = Visibility.Visible;

        ShowOnMonitor(targetBounds);
    }

    /// <summary>
    /// 入力ソース切り替えの OSD を表示します。
    /// </summary>
    public void ShowInputSwitch(
        string monitorName,
        string inputName,
        MonitorBounds targetBounds)
    {
        MonitorNameText.Text = monitorName;
        ActionIcon.Symbol = SymbolRegular.PlugConnected24;
        ActionLabelText.Text = LocalizationService.Current["OsdInputSwitch"];
        ValueText.Text = inputName;
        LevelProgressBar.Visibility = Visibility.Collapsed;

        ShowOnMonitor(targetBounds);
    }

    private void ShowOnMonitor(MonitorBounds bounds)
    {
        _hideTimer.Stop();

        // 実行中のフェードアウトアニメーションを解除して不透明度を戻す
        BeginAnimation(OpacityProperty, null);
        Opacity = 0.96;

        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();

        // 対象モニターの物理ピクセル座標を現在の DPI スケールで WPF 論理座標へ変換する
        var dpiScale = VisualTreeHelper.GetDpi(this);
        var scaleX = dpiScale.DpiScaleX <= 0 ? 1.0 : dpiScale.DpiScaleX;
        var scaleY = dpiScale.DpiScaleY <= 0 ? 1.0 : dpiScale.DpiScaleY;

        var dipLeft = bounds.Left / scaleX;
        var dipTop = bounds.Top / scaleY;
        var dipWidth = bounds.Width / scaleX;
        var dipHeight = bounds.Height / scaleY;

        Left = dipLeft + (dipWidth - ActualWidth) / 2.0;
        Top = dipTop + dipHeight - ActualHeight - 72.0;

        _hideTimer.Start();
    }

    private void OnHideTimerTick(object? sender, EventArgs e)
    {
        _hideTimer.Stop();

        var fadeOut = new DoubleAnimation(Opacity, 0.0, FadeOutDuration);
        fadeOut.Completed += (_, _) =>
        {
            if (Opacity <= 0.01)
            {
                Hide();
            }
        };
        BeginAnimation(OpacityProperty, fadeOut);
    }
}
