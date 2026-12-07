using Avalonia;
using Avalonia.Styling;
using MonitorControl.Models;

namespace MonitorControl.Services;

/// <summary>
/// Avalonia アプリケーション全体のテーマ（System / Light / Dark）を適用するサービス実装です。
/// </summary>
public sealed class AvaloniaThemeService : IThemeService
{
    /// <inheritdoc />
    public void ApplyTheme(AppThemeMode mode)
    {
        if (Application.Current is null)
        {
            return;
        }

        Application.Current.RequestedThemeVariant = mode switch
        {
            AppThemeMode.Light => ThemeVariant.Light,
            AppThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default
        };
    }
}
