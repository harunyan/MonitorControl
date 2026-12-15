using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using H.NotifyIcon;
using Microsoft.Extensions.DependencyInjection;
using MonitorControl.Services;
using MonitorControl.ViewModels;
using Wpf.Ui.Appearance;

namespace MonitorControl;

/// <summary>
/// アプリケーションのエントリポイントおよび DI コンテナ・トレイ常駐管理クラスです。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private SingleInstanceGuard? _singleInstanceGuard;
    private TaskbarIcon? _taskbarIcon;
    private TrayPopupWindow? _trayPopupWindow;
    private bool _isStartupComplete;

    /// <summary>
    /// アプリケーションを初期化し、未処理例外ハンドラを登録します。
    /// </summary>
    public App()
    {
        ShutdownMode = ShutdownMode.OnExplicitShutdown;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    /// <summary>
    /// サービス・ViewModel・ウィンドウの登録を行います。
    /// </summary>
    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<ThemeService>();
        services.AddSingleton<IThemeService>(sp => sp.GetRequiredService<ThemeService>());
        services.AddSingleton<IStartupService, RegistryStartupService>();
        services.AddSingleton<IContextMenuService, RegistryContextMenuService>();
        services.AddSingleton<IUpdateService, GitHubUpdateService>();
        services.AddSingleton<IDispatcherService, WpfDispatcherService>();
        services.AddSingleton<IDdcCiService, DdcCiService>();
        services.AddSingleton<IWmiBrightnessService, WmiBrightnessService>();
        services.AddSingleton<IHdrService, WindowsHdrService>();
        services.AddSingleton<IDisplayPowerService, WindowsDisplayPowerService>();
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddSingleton<IHotkeyService, HotkeyService>();
        services.AddSingleton<OsdWindow>();
        services.AddSingleton<IOsdService, WpfOsdService>();
        services.AddSingleton<HotkeySettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
    }

    /// <summary>
    /// 二重起動をチェックしたうえで DI コンテナを構築し、トレイアイコンとメインウィンドウを初期化します。
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var openAtCursor = e.Args.Any(arg => string.Equals(arg, "--at-cursor", StringComparison.OrdinalIgnoreCase));

        _singleInstanceGuard = new SingleInstanceGuard();
        if (!_singleInstanceGuard.TryAcquire(
                ActivateExistingWindow,
                ActivateExistingWindowAtCursor,
                activateAtCursor: openAtCursor))
        {
            // すでに別インスタンスが起動中のため、通知のみ行って終了する
            _singleInstanceGuard.Dispose();
            _singleInstanceGuard = null;
            Shutdown(0);
            return;
        }

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();

        // 保存された言語設定およびテーマ設定を起動直後に適用する
        var settingsService = _serviceProvider.GetRequiredService<ISettingsService>();
        LocalizationService.Current.SetLanguage(settingsService.Current.Language);

        if (_serviceProvider.GetRequiredService<IStartupService>() is RegistryStartupService registryStartup)
        {
            registryStartup.SyncRegisteredPathIfEnabled();
        }

        if (_serviceProvider.GetRequiredService<IContextMenuService>() is RegistryContextMenuService registryContextMenu)
        {
            registryContextMenu.SyncRegisteredEntryIfEnabled();
            LocalizationService.Current.LanguageChanged += (_, _) => registryContextMenu.SyncRegisteredEntryIfEnabled();
        }

        var themeService = _serviceProvider.GetRequiredService<ThemeService>();
        themeService.ApplyTheme(settingsService.Current.Theme);

        var viewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
        viewModel.ExitForUpdateRequested += (_, _) => ExitApplication();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        themeService.AttachWindow(mainWindow);
        MainWindow = mainWindow;

        _trayPopupWindow = new TrayPopupWindow(viewModel, () => ShowMainWindow());
        InitializeTrayIcon(viewModel);

        // --minimized 指定時はメインウィンドウを開かずタスクトレイにのみ常駐させる
        var startMinimized = e.Args.Any(arg => string.Equals(arg, "--minimized", StringComparison.OrdinalIgnoreCase));
        if (!startMinimized)
        {
            if (openAtCursor)
            {
                mainWindow.PlaceNearCursor();
            }

            mainWindow.Show();
        }

        _isStartupComplete = true;
    }

    private void InitializeTrayIcon(MainWindowViewModel viewModel)
    {
        var menu = new ContextMenu();

        var openItem = new MenuItem { Header = LocalizationService.Current["TrayMenuOpenSettings"] };
        openItem.Click += (_, _) => ShowMainWindow();

        var refreshItem = new MenuItem { Header = LocalizationService.Current["TrayMenuRefresh"] };
        refreshItem.Click += (_, _) => _ = viewModel.RefreshMonitorsAsync();

        var exitItem = new MenuItem { Header = LocalizationService.Current["TrayMenuExit"] };
        exitItem.Click += (_, _) => ExitApplication();

        menu.Opened += (_, _) =>
        {
            var isDark = ApplicationThemeManager.GetAppTheme() == ApplicationTheme.Dark;
            var bg = new System.Windows.Media.SolidColorBrush(
                isDark
                    ? System.Windows.Media.Color.FromRgb(44, 44, 44)
                    : System.Windows.Media.Color.FromRgb(255, 255, 255));
            var fg = new System.Windows.Media.SolidColorBrush(
                isDark
                    ? System.Windows.Media.Color.FromRgb(245, 245, 245)
                    : System.Windows.Media.Color.FromRgb(17, 17, 17));
            var border = new System.Windows.Media.SolidColorBrush(
                isDark
                    ? System.Windows.Media.Color.FromRgb(68, 68, 68)
                    : System.Windows.Media.Color.FromRgb(184, 184, 184));

            menu.Background = bg;
            menu.Foreground = fg;
            menu.BorderBrush = border;
            openItem.Foreground = fg;
            refreshItem.Foreground = fg;
            exitItem.Foreground = fg;
        };

        LocalizationService.Current.LanguageChanged += (_, _) =>
        {
            Dispatcher.InvokeAsync(() =>
            {
                openItem.Header = LocalizationService.Current["TrayMenuOpenSettings"];
                refreshItem.Header = LocalizationService.Current["TrayMenuRefresh"];
                exitItem.Header = LocalizationService.Current["TrayMenuExit"];
            });
        };

        menu.Items.Add(openItem);
        menu.Items.Add(refreshItem);
        menu.Items.Add(new Separator());
        menu.Items.Add(exitItem);

        _taskbarIcon = new TaskbarIcon
        {
            ToolTipText = "MonitorControl",
            IconSource = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
            ContextMenu = menu
        };

        _taskbarIcon.TrayLeftMouseUp += (_, _) => _trayPopupWindow?.TogglePopup();
        _taskbarIcon.TrayMouseDoubleClick += (_, _) => ShowMainWindow();
        _taskbarIcon.ForceCreate();
    }

    private void ShowMainWindow(bool atCursor = false)
    {
        var window = MainWindow ?? _serviceProvider?.GetService<MainWindow>();
        if (window is null)
        {
            return;
        }

        if (atCursor && window is MainWindow mw)
        {
            mw.PlaceNearCursor();
        }

        if (!window.IsVisible)
        {
            window.Show();
        }

        if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();

        var wasTopmost = window.Topmost;
        window.Topmost = true;
        window.Topmost = wasTopmost;
    }

    private void ExitApplication()
    {
        if (MainWindow is MainWindow mainWindow)
        {
            mainWindow.AllowCloseAndClose();
        }

        _trayPopupWindow?.Close();
        _serviceProvider?.GetService<OsdWindow>()?.Close();
        _taskbarIcon?.Dispose();
        _taskbarIcon = null;

        Shutdown(0);
    }

    /// <summary>
    /// 2 つ目のプロセスから再表示要求を受け取った際、既存メインウィンドウを前面へ復元します。
    /// </summary>
    private void ActivateExistingWindow()
    {
        Dispatcher.InvokeAsync(() => ShowMainWindow(atCursor: false));
    }

    private void ActivateExistingWindowAtCursor()
    {
        Dispatcher.InvokeAsync(() => ShowMainWindow(atCursor: true));
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            LocalizationService.Current.Format("UnhandledErrorBody", e.Exception),
            LocalizationService.Current["UnhandledErrorTitle"],
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;

        // 起動完了前にエラーが起きた場合のみプロセスを確実に終了する
        if (!_isStartupComplete)
        {
            Shutdown(-1);
        }
    }

    /// <summary>
    /// アプリケーション終了時に DI コンテナ・トレイアイコン・単一インスタンスロックを破棄します。
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        _taskbarIcon?.Dispose();
        _serviceProvider?.Dispose();
        _singleInstanceGuard?.Dispose();
        base.OnExit(e);
    }
}
