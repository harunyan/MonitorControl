using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Mac;

/// <summary>
/// MonitorControl.Mac のメインウィンドウです。
/// </summary>
public partial class MainWindow : Window
{
    private readonly MainWindowViewModel? _viewModel;
    private readonly ISettingsService? _settingsService;
    private readonly DispatcherTimer _saveDebounceTimer;
    private InputSourceItemViewModel? _draggingInputItem;
    private PixelPoint? _lastNormalPosition;
    private Size? _lastNormalSize;

    /// <summary>
    /// デザイナー用にメインウィンドウを初期化します。
    /// </summary>
    public MainWindow()
    {
        InitializeComponent();
        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
    }

    /// <summary>
    /// ViewModel と設定サービスを指定してメインウィンドウを初期化します。
    /// </summary>
    public MainWindow(MainWindowViewModel viewModel, ISettingsService settingsService)
    {
        _viewModel = viewModel;
        _settingsService = settingsService;
        DataContext = viewModel;
        InitializeComponent();

        _saveDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _saveDebounceTimer.Tick += (_, _) =>
        {
            _saveDebounceTimer.Stop();
            SaveWindowPlacement(saveAsync: true);
        };

        RestoreWindowPlacement();

        PositionChanged += OnWindowGeometryChanged;
        SizeChanged += OnWindowGeometryChanged;
        PropertyChanged += (_, e) =>
        {
            if (e.Property == IsVisibleProperty && IsVisible)
            {
                _ = _viewModel?.CheckForUpdateIfNeededAsync();
            }
        };
    }

    private void OnWindowGeometryChanged(object? sender, EventArgs e)
    {
        if (WindowState == WindowState.Normal)
        {
            if (Width >= MinWidth && Height >= MinHeight && double.IsFinite(Width) && double.IsFinite(Height))
            {
                _lastNormalSize = new Size(Width, Height);
            }

            _lastNormalPosition = Position;
        }

        if (IsVisible)
        {
            _saveDebounceTimer.Stop();
            _saveDebounceTimer.Start();
        }
    }

    private void RestoreWindowPlacement()
    {
        if (_settingsService is null)
        {
            return;
        }

        var windowSettings = _settingsService.Current.Window;

        if (windowSettings.Width is double width && double.IsFinite(width) && width >= MinWidth)
        {
            Width = width;
        }

        if (windowSettings.Height is double height && double.IsFinite(height) && height >= MinHeight)
        {
            Height = height;
        }

        _lastNormalSize = new Size(Width, Height);

        if (windowSettings.Left is double left
            && windowSettings.Top is double top
            && double.IsFinite(left)
            && double.IsFinite(top))
        {
            var pixelX = (int)Math.Round(left);
            var pixelY = (int)Math.Round(top);
            if (IsPositionWithinScreens(pixelX, pixelY, Width, Height))
            {
                WindowStartupLocation = WindowStartupLocation.Manual;
                Position = new PixelPoint(pixelX, pixelY);
                _lastNormalPosition = Position;
            }
        }

        if (windowSettings.IsMaximized)
        {
            Opened += (_, _) => WindowState = WindowState.Maximized;
        }

        if (windowSettings.MonitorCanvasHeight is double canvasHeight
            && double.IsFinite(canvasHeight)
            && MonitorControlGrid.RowDefinitions.Count > 0)
        {
            var row = MonitorControlGrid.RowDefinitions[0];
            if (canvasHeight >= row.MinHeight)
            {
                row.Height = new GridLength(canvasHeight, GridUnitType.Pixel);
            }
        }
    }

    private bool IsPositionWithinScreens(int left, int top, double widthDip, double heightDip)
    {
        var screens = Screens.All;
        if (screens.Count == 0)
        {
            return true;
        }

        const int minVisibleMargin = 80;
        foreach (var screen in screens)
        {
            var scale = screen.Scaling > 0 ? screen.Scaling : 1.0;
            var widthPx = (int)Math.Round(widthDip * scale);
            var heightPx = (int)Math.Round(heightDip * scale);
            var bounds = screen.Bounds;

            if (left + widthPx >= bounds.X + minVisibleMargin
                && left <= bounds.X + bounds.Width - minVisibleMargin
                && top + heightPx >= bounds.Y + minVisibleMargin
                && top <= bounds.Y + bounds.Height - minVisibleMargin)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// 現在のウィンドウサイズ・位置・最大化状態・配置図エリアの高さを設定へ保存します。
    /// </summary>
    public void SaveWindowPlacement(bool saveAsync = false)
    {
        if (_settingsService is null)
        {
            return;
        }

        _saveDebounceTimer.Stop();

        var windowSettings = _settingsService.Current.Window;
        var currentSize = WindowState == WindowState.Normal
            ? new Size(Width, Height)
            : _lastNormalSize;

        if (currentSize is { } size
            && double.IsFinite(size.Width) && double.IsFinite(size.Height)
            && size.Width >= MinWidth && size.Height >= MinHeight)
        {
            windowSettings.Width = size.Width;
            windowSettings.Height = size.Height;
        }

        var currentPos = WindowState == WindowState.Normal
            ? Position
            : _lastNormalPosition;

        if (currentPos is { } pos)
        {
            windowSettings.Left = pos.X;
            windowSettings.Top = pos.Y;
        }

        windowSettings.IsMaximized = WindowState == WindowState.Maximized;

        if (MonitorControlGrid.RowDefinitions.Count > 0)
        {
            var row = MonitorControlGrid.RowDefinitions[0];
            var actualHeight = row.ActualHeight;
            if (double.IsFinite(actualHeight) && actualHeight >= row.MinHeight)
            {
                windowSettings.MonitorCanvasHeight = actualHeight;
            }
        }

        if (saveAsync)
        {
            _ = _settingsService.SaveAsync();
        }
        else
        {
            _settingsService.Save();
        }
    }

    private void MonitorCanvas_SizeChanged(object? sender, SizeChangedEventArgs e)
    {
        _viewModel?.UpdateLayout(e.NewSize.Width, e.NewSize.Height);
    }

    private void InputDragHandle_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is Control { DataContext: InputSourceItemViewModel item } control
            && e.GetCurrentPoint(control).Properties.IsLeftButtonPressed)
        {
            var itemsControl = control.FindAncestorOfType<ItemsControl>();
            if (itemsControl is null)
            {
                return;
            }

            _draggingInputItem = item;
            _draggingInputItem.IsDragging = true;
            // 行の Move 時にコンテナが再生成されてもキャプチャが切れないよう、親の ItemsControl でポインターを捕捉する
            e.Pointer.Capture(itemsControl);
            e.Handled = true;
        }
    }

    private void InputSourcesItemsControl_PointerMoved(object? sender, PointerEventArgs e)
    {
        if (_draggingInputItem is null
            || _viewModel is null
            || sender is not ItemsControl itemsControl
            || !e.GetCurrentPoint(itemsControl).Properties.IsLeftButtonPressed)
        {
            return;
        }

        for (var i = 0; i < itemsControl.ItemCount; i++)
        {
            if (itemsControl.ContainerFromIndex(i) is not Control container)
            {
                continue;
            }

            var pos = e.GetPosition(container);
            if (pos.Y >= -2 && pos.Y <= container.Bounds.Height + 2)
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

    private void InputSourcesItemsControl_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        if (_draggingInputItem is null)
        {
            return;
        }

        EndInputDrag(e.Pointer);
        e.Handled = true;
    }

    private void InputSourcesItemsControl_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        EndInputDrag(e.Pointer);
    }

    private void EndInputDrag(IPointer? pointer)
    {
        if (_draggingInputItem is null)
        {
            return;
        }

        _draggingInputItem.IsDragging = false;
        _draggingInputItem = null;

        if (pointer?.Captured is not null)
        {
            pointer.Capture(null);
        }

        _viewModel?.SelectedMonitor?.SaveInputOrder();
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
