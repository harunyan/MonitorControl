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

            var themeService = _serviceProvider.GetRequiredService<IThemeService>();
            themeService.ApplyTheme(settingsService.Current.Theme);

            var viewModel = _serviceProvider.GetRequiredService<MainWindowViewModel>();
            viewModel.ExitForUpdateRequested += (_, _) => ExitApplication(desktop);

            _mainWindow = new MainWindow(viewModel);
            _mainWindow.Closing += (_, e) =>
            {
                if (!_isExplicitExit)
                {
                    // 閉じるボタンでは終了せずメニューバー / トレイへ格納する
                    e.Cancel = true;
                    _mainWindow.Hide();
                }
            };

            InitializeTrayIcon(desktop);

            desktop.MainWindow = _mainWindow;
            _mainWindow.Show();
            _ = viewModel.RefreshMonitorsAsync();
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<IThemeService, AvaloniaThemeService>();
        services.AddSingleton<IStartupService, StubStartupService>();
        services.AddSingleton<IUpdateService, GitHubUpdateService>();
        services.AddSingleton<IDispatcherService, AvaloniaDispatcherService>();
        services.AddSingleton<IDdcCiService, StubDdcCiService>();
        services.AddSingleton<IWmiBrightnessService, StubWmiBrightnessService>();
        services.AddSingleton<IMonitorService, StubMonitorService>();
        services.AddSingleton<IHotkeyService, StubHotkeyService>();
        services.AddSingleton<IOsdService, StubOsdService>();
        services.AddSingleton<HotkeySettingsViewModel>();
        services.AddSingleton<MainWindowViewModel>();
    }

    private void InitializeTrayIcon(IClassicDesktopStyleApplicationLifetime desktop)
    {
        var showItem = new NativeMenuItem("MonitorControl を開く");
        showItem.Click += (_, _) => ShowMainWindow();

        var exitItem = new NativeMenuItem("終了");
        exitItem.Click += (_, _) => ExitApplication(desktop);

        var menu = new NativeMenu();
        menu.Add(showItem);
        menu.Add(new NativeMenuItemSeparator());
        menu.Add(exitItem);

        using var iconStream = AssetLoader.Open(new Uri("avares://MonitorControl.Mac/Assets/app.ico"));
        _trayIcon = new TrayIcon
        {
            Icon = new WindowIcon(iconStream),
            ToolTipText = "MonitorControl",
            Menu = menu,
            IsVisible = true
        };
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
        _trayIcon?.Dispose();
        _serviceProvider?.Dispose();
        desktop.Shutdown();
    }
}
