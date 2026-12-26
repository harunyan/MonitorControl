using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Platform;
using Microsoft.Extensions.DependencyInjection;
using MonitorControl.Services;
using MonitorControl.ViewModels;

namespace MonitorControl.Mac;

/// <summary>
/// Avalonia アプリケーションのライフサイクルおよび DI・メニューバー常駐アイコンを管理します。
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _serviceProvider;
    private MainWindow? _mainWindow;
    private TrayIcon? _trayIcon;
    private bool _isExplicitExit;

    /// <inheritdoc />
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    /// <inheritdoc />
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            var services = new ServiceCollection();
            ConfigureServices(services);
            _serviceProvider = services.BuildServiceProvider();

            var settingsService = _serviceProvider.GetRequiredService<ISettingsService>();
            LocalizationService.Current.SetLanguage(settingsService.Current.Language);

            if (_serviceProvider.GetRequiredService<IStartupService>() is MacStartupService macStartup)
            {
                macStartup.SyncRegisteredPathIfEnabled();
            }

            var themeService = _serviceProvider.GetRequiredService<IThemeService>();
            themeService.ApplyTheme(settingsService.Current.Theme);

            var viewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
            viewModel.ExitForUpdateRequested += (_, _) => ExitApplication(desktop);

            desktop.ShutdownRequested += (_, _) =>
            {
                // OS 再起動・シャットダウン・Cmd+Q 等による終了要求時はキャンセルせずクリーンアップして終了する
                _isExplicitExit = true;
                _mainWindow?.SaveWindowPlacement();
                _trayIcon?.Dispose();
                _trayIcon = null;
                _serviceProvider?.Dispose();
                _serviceProvider = null;
            };

            _mainWindow = new MainWindow(viewModel, settingsService);
            _mainWindow.Closing += (_, e) =>
            {
                _mainWindow.SaveWindowPlacement();
                if (e.CloseReason is WindowCloseReason.OSShutdown or WindowCloseReason.ApplicationShutdown)
                {
                    _isExplicitExit = true;
                    return;
                }

                if (!_isExplicitExit)
                {
                    // 閉じるボタンでは終了せずメニューバー / トレイへ格納する
                    e.Cancel = true;
                    _mainWindow.Hide();
                }
            };

            InitializeTrayIcon(desktop, viewModel);

            desktop.MainWindow = _mainWindow;
            var startMinimized = desktop.Args?.Contains("--minimized", StringComparer.OrdinalIgnoreCase) == true;
            if (!startMinimized)
            {
                _mainWindow.Show();
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<IThemeService, AvaloniaThemeService>();
        services.AddSingleton<IStartupService, MacStartupService>();
        services.AddSingleton<IContextMenuService, StubContextMenuService>();
        services.AddSingleton<IUpdateService, GitHubUpdateService>();
        services.AddSingleton<IDispatcherService, AvaloniaDispatcherService>();
        services.AddSingleton<IDdcCiService, MacDdcCiService>();
        services.AddSingleton<IWmiBrightnessService, MacDisplayBrightnessService>();
        services.AddSingleton<IHdrService, StubHdrService>();
        services.AddSingleton<IDisplayPowerService, MacDisplayPowerService>();
        services.AddSingleton<IMonitorService, MacMonitorService>();
        services.AddSingleton<IHotkeyService, MacHotkeyService>();
        services.AddSingleton<IOsdService, AvaloniaOsdService>();
        services.AddSingleton<HotkeySettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
    }

    private void InitializeTrayIcon(IClassicDesktopStyleApplicationLifetime desktop, MainWindowViewModel viewModel)
    {
        var showItem = new NativeMenuItem("MoniCon を開く");
        showItem.Click += (_, _) => ShowMainWindow();

        var refreshItem = new NativeMenuItem("モニター再検出");
        refreshItem.Click += (_, _) => _ = viewModel.RefreshMonitorsAsync();

        var turnOffItem = new NativeMenuItem(LocalizationService.Current["TurnOffDisplaysButton"]);
        turnOffItem.Click += (_, _) => viewModel.TurnOffDisplaysCommand.Execute(null);

        var exitItem = new NativeMenuItem("終了");
        exitItem.Click += (_, _) => ExitApplication(desktop);

        var menu = new NativeMenu();
        menu.Add(showItem);
        menu.Add(refreshItem);
        menu.Add(turnOffItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(exitItem);

        using var iconStream = AssetLoader.Open(new Uri("avares://MonitorControl.Mac/Assets/tray-icon.png"));
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(iconStream),
            ToolTipText = "MoniCon",
            Menu = menu,
            IsVisible = true
        };
        MacOSProperties.SetIsTemplateIcon(_trayIcon, true);
        _trayIcon.Clicked += (_, _) => ShowMainWindow();

        TrayIcon.SetIcons(this, [_trayIcon]);
    }

    private void ShowMainWindow()
    {
        if (_mainWindow is null)
        {
            return;
        }

        _mainWindow.Show();
        _mainWindow.WindowState = WindowState.Normal;
        _mainWindow.Activate();
    }

    private void ExitApplication(IClassicDesktopStyleApplicationLifetime desktop)
    {
        _isExplicitExit = true;
        _mainWindow?.SaveWindowPlacement();
        _trayIcon?.Dispose();
        _trayIcon = null;
        _serviceProvider?.Dispose();
        _serviceProvider = null;
        desktop.Shutdown();
    }
}
