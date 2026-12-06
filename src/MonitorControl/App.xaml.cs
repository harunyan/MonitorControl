using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using MonitorControl.Services;
using MonitorControl.ViewModels;
using Wpf.Ui.Appearance;

namespace MonitorControl;

/// <summary>
/// アプリケーションのエントリポイントおよび DI コンテナ管理クラスです。
/// </summary>
public partial class App : Application
{
    private readonly ServiceProvider _serviceProvider;

    /// <summary>
    /// アプリケーションを初期化し、依存関係注入コンテナを構築します。
    /// </summary>
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        var services = new ServiceCollection();
        ConfigureServices(services);
        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>
    /// サービス・ViewModel・ウィンドウの登録を行います。
    /// </summary>
    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<ISettingsService, JsonSettingsService>();
        services.AddSingleton<IDdcCiService, DdcCiService>();
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddSingleton<MainWindowViewModel>();
        services.AddSingleton<MainWindow>();
    }

    /// <summary>
    /// アプリケーション起動時にメインウィンドウを表示します。
    /// </summary>
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // 起動直後から OS のライト / ダークテーマに合わせて全ブラシを適用する
        ApplicationThemeManager.ApplySystemTheme();

        var mainWindow = _serviceProvider.GetRequiredService<MainWindow>();
        mainWindow.Show();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"予期しないエラーが発生しました:\n\n{e.Exception}",
            "MonitorControl エラー",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;

        // 起動直後でメインウィンドウが表示できていない場合はプロセスを確実に終了する
        if (MainWindow is null || !MainWindow.IsVisible)
        {
            Shutdown(-1);
        }
    }

    /// <summary>
    /// アプリケーション終了時に DI コンテナを破棄します。
    /// </summary>
    protected override void OnExit(ExitEventArgs e)
    {
        _serviceProvider.Dispose();
        base.OnExit(e);
    }
}
