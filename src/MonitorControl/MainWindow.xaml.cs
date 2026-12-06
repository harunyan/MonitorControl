using System.Windows;
using System.Windows.Input;
using MonitorControl.ViewModels;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace MonitorControl;

/// <summary>
/// アプリケーションのメインウィンドウです。
/// </summary>
public partial class MainWindow : FluentWindow
{
    private readonly MainWindowViewModel _viewModel;
    private InputSourceItemViewModel? _draggingInputItem;

    /// <summary>
    /// メインウィンドウを初期化し、OS のテーマ変更を自動監視します。
    /// </summary>
    public MainWindow(MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        DataContext = viewModel;
        InitializeComponent();

        // OS のライト / ダークテーマ切り替えに自動追従させる
        SystemThemeWatcher.Watch(this);
    }

    /// <summary>
    /// 配置図キャンバスのサイズ変更に合わせてモニターの配置矩形を再計算します。
    /// </summary>
    private void MonitorCanvas_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        _viewModel.UpdateLayout(e.NewSize.Width, e.NewSize.Height);
    }

    /// <summary>
    /// 入力ソース行のドラッグハンドルを掴んだ際にリアルタイム並び替えを開始します。
    /// </summary>
    private void InputDragHandle_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: InputSourceItemViewModel item } element)
        {
            _draggingInputItem = item;
            _draggingInputItem.IsDragging = true;
            element.CaptureMouse();
            e.Handled = true;
        }
    }

    /// <summary>
    /// ドラッグ中のマウス位置に応じて入力ソースの並び順をリアルタイムに入れ替えます。
    /// </summary>
    private void InputDragHandle_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingInputItem is null || e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var count = InputSourcesItemsControl.Items.Count;
        for (var i = 0; i < count; i++)
        {
            if (InputSourcesItemsControl.ItemContainerGenerator.ContainerFromIndex(i) is not FrameworkElement container)
            {
                continue;
            }

            var pos = e.GetPosition(container);
            if (pos.Y >= 0 && pos.Y <= container.ActualHeight)
            {
                if (container.DataContext is InputSourceItemViewModel targetItem
                    && !ReferenceEquals(targetItem, _draggingInputItem))
                {
                    _viewModel.SelectedMonitor?.MoveInputSource(_draggingInputItem, targetItem);
                }

                break;
            }
        }
    }

    /// <summary>
    /// マウスを離した際に入力ソースの並び替えを確定し、設定を保存します。
    /// </summary>
    private void InputDragHandle_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        EndInputDrag(sender as UIElement);
        e.Handled = true;
    }

    /// <summary>
    /// マウスキャプチャ喪失時にも安全にドラッグ状態を終了します。
    /// </summary>
    private void InputDragHandle_LostMouseCapture(object sender, MouseEventArgs e)
    {
        EndInputDrag(sender as UIElement);
    }

    private void EndInputDrag(UIElement? element)
    {
        if (_draggingInputItem is null)
        {
            return;
        }

        _draggingInputItem.IsDragging = false;
        _draggingInputItem = null;

        if (element?.IsMouseCaptured == true)
        {
            element.ReleaseMouseCapture();
        }

        _viewModel.SelectedMonitor?.SaveInputOrder();
    }
}
