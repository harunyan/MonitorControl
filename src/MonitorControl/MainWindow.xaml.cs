using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Shell;
using MonitorControl.Services;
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
    private readonly ISettingsService _settingsService;
    private InputSourceItemViewModel? _draggingInputItem;
    private bool _allowClose;
    private bool _suppressInitialMaximize;
    private bool _isUpdatingChrome;
    private DependencyPropertyDescriptor? _windowChromeDescriptor;
    private CancellationTokenSource? _iconClickCts;

    /// <summary>
    /// メインウィンドウを初期化し、保存されたウィンドウサイズ・位置の復元およびテーマ監視を行います。
    /// </summary>
    public MainWindow(MainWindowViewModel viewModel, ISettingsService settingsService)
    {
        _viewModel = viewModel;
        _settingsService = settingsService;
        DataContext = viewModel;
        InitializeComponent();

        RestoreWindowPlacement();
        SourceInitialized += OnWindowSourceInitialized;
        Loaded += OnWindowLoaded;
        StateChanged += (_, _) => ApplyNativeCaptionChrome();
        IsVisibleChanged += OnWindowIsVisibleChanged;

        _windowChromeDescriptor = DependencyPropertyDescriptor.FromProperty(WindowChrome.WindowChromeProperty, typeof(Window));
        _windowChromeDescriptor?.AddValueChanged(this, OnWindowChromeChanged);
        Closed += (_, _) =>
        {
            _iconClickCts?.Cancel();
            _iconClickCts?.Dispose();
            _iconClickCts = null;
            _windowChromeDescriptor?.RemoveValueChanged(this, OnWindowChromeChanged);
            _windowChromeDescriptor = null;
        };
    }

    private void OnWindowSourceInitialized(object? sender, EventArgs e)
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == nint.Zero)
        {
            return;
        }

        HwndSource.FromHwnd(hwnd)?.AddHook(WindowProcHook);
        ApplyNativeCaptionChrome();
    }

    private void OnWindowLoaded(object sender, RoutedEventArgs e)
    {
        ApplyNativeCaptionChrome();
    }

    private async void TitleBarIcon_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;

        if (e.ClickCount >= 2)
        {
            _iconClickCts?.Cancel();
            Close();
            return;
        }

        _iconClickCts?.Cancel();
        _iconClickCts?.Dispose();
        var cts = new CancellationTokenSource();
        _iconClickCts = cts;

        try
        {
            await Task.Delay(220, cts.Token);
            if (!cts.IsCancellationRequested)
            {
                ShowTitleBarSystemMenu();
            }
        }
        catch (OperationCanceledException)
        {
            // ダブルクリック等でキャンセルされた場合はメニューを表示しない
        }
    }

    private void TitleBarIcon_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        _iconClickCts?.Cancel();
        ShowTitleBarSystemMenu();
    }

    private void ShowTitleBarSystemMenu()
    {
        var screenPoint = PointToScreen(new Point(10, 32));
        if (PresentationSource.FromVisual(this)?.CompositionTarget is { } target)
        {
            // SystemCommands.ShowSystemMenu は論理ピクセル座標を期待するため変換する
            var transform = target.TransformFromDevice;
            var logicalPoint = transform.Transform(screenPoint);
            SystemCommands.ShowSystemMenu(this, logicalPoint);
            return;
        }

        SystemCommands.ShowSystemMenu(this, screenPoint);
    }

    private void MinimizeButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState.Minimized;
    }

    private void MaximizeRestoreButton_Click(object sender, RoutedEventArgs e)
    {
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;
    }

    private void CloseButton_Click(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnWindowChromeChanged(object? sender, EventArgs e)
    {
        ApplyNativeCaptionChrome();
    }

    private void ApplyNativeCaptionChrome()
    {
        if (_isUpdatingChrome)
        {
            return;
        }

        _isUpdatingChrome = true;
        try
        {
            if (WindowChrome.GetWindowChrome(this) is { } chrome)
            {
                if (Math.Abs(chrome.CaptionHeight - 32) > 0.1)
                {
                    chrome.CaptionHeight = 32;
                }

                if (chrome.UseAeroCaptionButtons)
                {
                    chrome.UseAeroCaptionButtons = false;
                }
            }

            var hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != nint.Zero)
            {
                EnsureSystemMenuStyle(hwnd);
            }
        }
        finally
        {
            _isUpdatingChrome = false;
        }
    }

    private nint WindowProcHook(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        // タスクバーのシステムメニューを維持しつつ、DWM ネイティブボタンの二重描画を防ぐため WS_DLGFRAME を外す
        if (msg == WmStyleChanging && wParam == GwlStyle && lParam != nint.Zero)
        {
            var styles = Marshal.PtrToStructure<StyleStruct>(lParam);
            var desired = (styles.StyleNew & ~WsDlgFrame) | WsSysMenu;
            if (desired != styles.StyleNew)
            {
                styles.StyleNew = desired;
                Marshal.StructureToPtr(styles, lParam, fDeleteOld: false);
            }
        }

        return nint.Zero;
    }

    private static void EnsureSystemMenuStyle(nint hwnd)
    {
        var currentStyle = GetWindowLongPtr(hwnd, GwlStyle);
        var updatedStyle = (currentStyle & ~(nint)WsDlgFrame) | (nint)WsSysMenu;
        if (updatedStyle != currentStyle)
        {
            _ = SetWindowLongPtr(hwnd, GwlStyle, updatedStyle);
            _ = SetWindowPos(
                hwnd,
                nint.Zero,
                0,
                0,
                0,
                0,
                SwpNoMove | SwpNoSize | SwpNoZOrder | SwpNoActivate | SwpFrameChanged);
        }
    }

    private void OnWindowIsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (IsVisible)
        {
            ApplyNativeCaptionChrome();
            _ = Dispatcher.BeginInvoke(ApplyNativeCaptionChrome, System.Windows.Threading.DispatcherPriority.Loaded);
            _ = _viewModel.CheckForUpdateIfNeededAsync();
        }
    }

    /// <summary>
    /// 保存されているウィンドウサイズ・位置・最大化状態を復元します。
    /// </summary>
    private void RestoreWindowPlacement()
    {
        var windowSettings = _settingsService.Current.Window;

        if (windowSettings.Width is double width && double.IsFinite(width) && width >= MinWidth)
        {
            Width = width;
        }

        if (windowSettings.Height is double height && double.IsFinite(height) && height >= MinHeight)
        {
            Height = height;
        }

        if (windowSettings.Left is double left
            && windowSettings.Top is double top
            && double.IsFinite(left)
            && double.IsFinite(top)
            && IsPositionWithinVirtualScreen(left, top, Width, Height))
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Left = left;
            Top = top;
        }

        if (windowSettings.IsMaximized)
        {
            // ハンドル生成後・表示直前に最大化を適用する（--at-cursor 指定時は通常表示を優先）
            SourceInitialized += (_, _) =>
            {
                if (!_suppressInitialMaximize)
                {
                    WindowState = WindowState.Maximized;
                }
            };
        }

        if (windowSettings.MonitorCanvasHeight is double canvasHeight
            && double.IsFinite(canvasHeight)
            && canvasHeight >= MonitorCanvasRow.MinHeight)
        {
            MonitorCanvasRow.Height = new GridLength(canvasHeight, GridUnitType.Pixel);
        }
    }

    private static bool IsPositionWithinVirtualScreen(double left, double top, double width, double height)
    {
        var virtualLeft = SystemParameters.VirtualScreenLeft;
        var virtualTop = SystemParameters.VirtualScreenTop;
        var virtualRight = virtualLeft + SystemParameters.VirtualScreenWidth;
        var virtualBottom = virtualTop + SystemParameters.VirtualScreenHeight;

        const double minVisibleMargin = 80.0;
        return left + width >= virtualLeft + minVisibleMargin
            && left <= virtualRight - minVisibleMargin
            && top + height >= virtualTop + minVisibleMargin
            && top <= virtualBottom - minVisibleMargin;
    }

    /// <summary>
    /// 現在のマウスカーソル近辺（対象モニターの作業領域内）にウィンドウを配置します。
    /// </summary>
    public void PlaceNearCursor()
    {
        _suppressInitialMaximize = true;
        if (WindowState != WindowState.Normal)
        {
            WindowState = WindowState.Normal;
        }

        if (!GetCursorPos(out var cursor))
        {
            return;
        }

        var hMonitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
        if (hMonitor == nint.Zero)
        {
            return;
        }

        var mi = new MonitorInfoStruct { Size = Marshal.SizeOf<MonitorInfoStruct>() };
        if (!GetMonitorInfoW(hMonitor, ref mi))
        {
            return;
        }

        uint dpiX = 96;
        uint dpiY = 96;
        try
        {
            if (GetDpiForMonitor(hMonitor, MdtEffectiveDpi, out var dx, out var dy) == 0 && dx > 0 && dy > 0)
            {
                dpiX = dx;
                dpiY = dy;
            }
        }
        catch
        {
            // GetDpiForMonitor 非対応環境では既定 96 DPI を使用
        }

        var scaleX = dpiX / 96.0;
        var scaleY = dpiY / 96.0;

        var cursorX = cursor.X / scaleX;
        var cursorY = cursor.Y / scaleY;
        var workLeft = mi.Work.Left / scaleX;
        var workTop = mi.Work.Top / scaleY;
        var workRight = mi.Work.Right / scaleX;
        var workBottom = mi.Work.Bottom / scaleY;

        var winWidth = ActualWidth > 0 ? ActualWidth : Width;
        var winHeight = ActualHeight > 0 ? ActualHeight : Height;

        var maxLeft = Math.Max(workLeft, workRight - winWidth);
        var maxTop = Math.Max(workTop, workBottom - winHeight);

        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = Math.Clamp(cursorX + 8, workLeft, maxLeft);
        Top = Math.Clamp(cursorY + 8, workTop, maxTop);
    }

    /// <summary>
    /// タスクトレイからの終了指示などにより、トレイ最小化をバイパスしてウィンドウを閉じます。
    /// </summary>
    public void AllowCloseAndClose()
    {
        _allowClose = true;
        Close();
    }

    /// <summary>
    /// ウィンドウ終了時に現在のサイズ・位置・最大化状態を保存し、通常時はトレイへ最小化します。
    /// </summary>
    protected override void OnClosing(CancelEventArgs e)
    {
        var windowSettings = _settingsService.Current.Window;
        var bounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;

        if (bounds.Width >= MinWidth && bounds.Height >= MinHeight)
        {
            windowSettings.Width = bounds.Width;
            windowSettings.Height = bounds.Height;
            windowSettings.Left = bounds.Left;
            windowSettings.Top = bounds.Top;
        }

        windowSettings.IsMaximized = WindowState == WindowState.Maximized;

        var canvasHeight = MonitorCanvasRow.ActualHeight;
        if (double.IsFinite(canvasHeight) && canvasHeight >= MonitorCanvasRow.MinHeight)
        {
            windowSettings.MonitorCanvasHeight = canvasHeight;
        }

        _settingsService.Save();

        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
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

    /// <summary>
    /// ショートカットキー入力欄で押されたキーと修飾キーをキャプチャします。
    /// </summary>
    private void HotkeyCaptureBox_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        e.Handled = true;

        var key = e.Key == Key.System ? e.SystemKey : e.Key;

        // 修飾キー単体の押下は確定させない
        if (key is Key.LeftCtrl or Key.RightCtrl
            or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift
            or Key.LWin or Key.RWin)
        {
            return;
        }

        var mod = Keyboard.Modifiers;
        if (mod == ModifierKeys.None && key is Key.Escape or Key.Back)
        {
            _viewModel.HotkeySettings.ClearCapturedKeyCommand.Execute(null);
            return;
        }

        uint win32Modifiers = 0;
        var parts = new List<string>(4);

        if (mod.HasFlag(ModifierKeys.Control))
        {
            win32Modifiers |= 0x0002;
            parts.Add("Ctrl");
        }

        if (mod.HasFlag(ModifierKeys.Alt))
        {
            win32Modifiers |= 0x0001;
            parts.Add("Alt");
        }

        if (mod.HasFlag(ModifierKeys.Shift))
        {
            win32Modifiers |= 0x0004;
            parts.Add("Shift");
        }

        if (mod.HasFlag(ModifierKeys.Windows))
        {
            win32Modifiers |= 0x0008;
            parts.Add("Win");
        }

        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0)
        {
            return;
        }

        parts.Add(key.ToString());
        _viewModel.HotkeySettings.SetCapturedKey(win32Modifiers, vk, string.Join(" + ", parts));
    }

    private const int GwlStyle = -16;
    private const int WmStyleChanging = 0x007C;
    private const uint WsSysMenu = 0x00080000;
    private const uint WsDlgFrame = 0x00400000;
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoZOrder = 0x0004;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpFrameChanged = 0x0020;
    private const uint MonitorDefaultToNearest = 2;
    private const int MdtEffectiveDpi = 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct PointStruct
    {
        public int X;
        public int Y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectStruct
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfoStruct
    {
        public int Size;
        public RectStruct Monitor;
        public RectStruct Work;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct StyleStruct
    {
        public uint StyleOld;
        public uint StyleNew;
    }

    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    private static extern nint GetWindowLongPtr(nint hWnd, int nIndex);

    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    private static extern nint SetWindowLongPtr(nint hWnd, int nIndex, nint dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetWindowPos(
        nint hWnd,
        nint hWndInsertAfter,
        int x,
        int y,
        int cx,
        int cy,
        uint uFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetCursorPos(out PointStruct lpPoint);

    [DllImport("user32.dll")]
    private static extern nint MonitorFromPoint(PointStruct pt, uint dwFlags);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetMonitorInfoW(nint hMonitor, ref MonitorInfoStruct lpmi);

    [DllImport("shcore.dll")]
    private static extern int GetDpiForMonitor(nint hmonitor, int dpiType, out uint dpiX, out uint dpiY);
}
