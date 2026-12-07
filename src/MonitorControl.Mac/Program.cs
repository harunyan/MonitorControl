using Avalonia;

namespace MonitorControl.Mac;

/// <summary>
/// MonitorControl.Mac のアプリケーションエントリポイントです。
/// </summary>
internal static class Program
{
    /// <summary>
    /// アプリケーションを起動します。
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
    }

    /// <summary>
    /// Avalonia アプリケーションビルダーを構成します。
    /// </summary>
    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .WithInterFont()
            .LogToTrace();
}
