using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using MonitorControl.Models;
using MonitorControl.Services;

namespace MonitorControl.Mac;

/// <summary>
/// ホットキー操作時に対象モニターへ半透明の視覚フィードバックを表示する OSD ウィンドウです。
/// </summary>
public partial class OsdWindow : Window
{
    private static readonly TimeSpan DisplayDuration = TimeSpan.FromMilliseconds(1400);
    private static readonly TimeSpan FadeOutDuration = TimeSpan.FromMilliseconds(240);

    private readonly DispatcherTimer _hideTimer;
    private readonly DispatcherTimer _closeAfterFadeTimer;

    /// <summary>
    /// OsdWindow を初期化します。
    /// </summary>
    public OsdWindow()
    {
        InitializeComponent();

        _hideTimer = new DispatcherTimer { Interval = DisplayDuration };
        _hideTimer.Tick += OnHideTimerTick;

        _closeAfterFadeTimer = new DispatcherTimer { Interval = FadeOutDuration };
        _closeAfterFadeTimer.Tick += OnCloseAfterFadeTick;
    }

    /// <summary>
    /// 輝度・コントラストなどの数値変更 OSD を表示します。
    /// </summary>
    public void ShowLevel(
        string monitorName,
        string actionLabel,
        double percentage,
        OsdIconKind iconKind,
        MonitorBounds targetBounds)
    {
        MonitorNameText.Text = monitorName;
        ActionIconText.Text = iconKind switch
        {
            OsdIconKind.Brightness => "☀",
            OsdIconKind.Contrast => "◐",
            _ => "☀"
        };
        ActionLabelText.Text = actionLabel;
        ValueText.Text = $"{percentage:0.#}%";
        LevelProgressBar.Value = Math.Clamp(percentage, 0, 100);
        LevelProgressBar.IsVisible = true;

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
        ActionIconText.Text = "⇄";
        ActionLabelText.Text = LocalizationService.Current["OsdInputSwitch"];
        ValueText.Text = inputName;
        LevelProgressBar.IsVisible = false;

        ShowOnMonitor(targetBounds);
    }

    private void ShowOnMonitor(MonitorBounds bounds)
    {
        _hideTimer.Stop();
        _closeAfterFadeTimer.Stop();

        Opacity = 0.96;
        if (!IsVisible)
        {
            Show();
        }

        UpdateLayout();

        var scaling = ResolveMonitorScaling(bounds);
        var osdWidthPx = (int)Math.Round(Width * scaling);
        var heightDip = Bounds.Height > 0 ? Bounds.Height : 92.0;
        var osdHeightPx = (int)Math.Round(heightDip * scaling);

        var monitorLeftPx = (int)Math.Round(bounds.Left * scaling);
        var monitorTopPx = (int)Math.Round(bounds.Top * scaling);
        var monitorWidthPx = (int)Math.Round(bounds.Width * scaling);
        var monitorHeightPx = (int)Math.Round(bounds.Height * scaling);

        var x = monitorLeftPx + (monitorWidthPx - osdWidthPx) / 2;
        var y = monitorTopPx + monitorHeightPx - osdHeightPx - (int)Math.Round(72.0 * scaling);
        Position = new PixelPoint(x, y);

        _hideTimer.Start();
    }

    private double ResolveMonitorScaling(MonitorBounds bounds)
    {
        var screens = Screens.All;
        if (screens.Count == 0)
        {
            return RenderScaling > 0 ? RenderScaling : 1.0;
        }

        var centerDipX = bounds.Left + bounds.Width / 2.0;
        var centerDipY = bounds.Top + bounds.Height / 2.0;

        foreach (var screen in screens)
        {
            var scale = screen.Scaling > 0 ? screen.Scaling : 1.0;
            var screenDipLeft = screen.Bounds.X / scale;
            var screenDipTop = screen.Bounds.Y / scale;
            var screenDipRight = (screen.Bounds.X + screen.Bounds.Width) / scale;
            var screenDipBottom = (screen.Bounds.Y + screen.Bounds.Height) / scale;

            if (centerDipX >= screenDipLeft && centerDipX <= screenDipRight
                && centerDipY >= screenDipTop && centerDipY <= screenDipBottom)
            {
                return scale;
            }
        }

        return RenderScaling > 0 ? RenderScaling : 1.0;
    }

    private void OnHideTimerTick(object? sender, EventArgs e)
    {
        _hideTimer.Stop();
        Opacity = 0.0;
        _closeAfterFadeTimer.Start();
    }

    private void OnCloseAfterFadeTick(object? sender, EventArgs e)
    {
        _closeAfterFadeTimer.Stop();
        if (Opacity <= 0.01)
        {
            Hide();
        }
    }
}
