using System.Windows;
using System.Windows.Input;
using MonitorControl.ViewModels;

namespace MonitorControl;

/// <summary>
/// タスクトレイアイコンのクリックで開くクイック操作ポップアップウィンドウです。
/// </summary>
public partial class TrayPopupWindow : Window
{
    private readonly Action _openSettingsAction;

    /// <summary>
    /// TrayPopupWindow を初期化します。
    /// </summary>
    public TrayPopupWindow(MainWindowViewModel viewModel, Action openSettingsAction)
    {
        DataContext = viewModel;
        _openSettingsAction = openSettingsAction;
        InitializeComponent();
    }

    /// <summary>
    /// ポップアップの表示 / 非表示を切り替えます。
    /// </summary>
    public void TogglePopup()
    {
        if (IsVisible)
        {
            Hide();
            return;
        }

        ShowAtTrayCorner();
    }

    /// <summary>
    /// プライマリ画面の右下（タスクバー上）へ配置して表示します。
    /// </summary>
    public void ShowAtTrayCorner()
    {
        // レイアウトサイズと最新テーマリソースを確定させて表示前に位置を計算
        Show();
        InvalidateVisual();
        UpdateLayout();

        var workArea = SystemParameters.WorkArea;
        const double margin = 8.0;

        Left = workArea.Right - ActualWidth - margin;
        Top = workArea.Bottom - ActualHeight - margin;

        Activate();
    }

    /// <summary>
    /// ポップアップ外がクリックされ非アクティブになった場合は自動的に閉じます。
    /// </summary>
    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (IsVisible)
        {
            Hide();
        }
    }

    /// <summary>
    /// Esc キーでポップアップを閉じます。
    /// </summary>
    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            Hide();
            e.Handled = true;
        }

        base.OnPreviewKeyDown(e);
    }

    private void OpenSettingsButton_Click(object sender, RoutedEventArgs e)
    {
        Hide();
        _openSettingsAction();
    }
}
