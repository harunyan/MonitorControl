using System.Windows;
using System.Windows.Media;
using MonitorControl.Models;
using Wpf.Ui.Appearance;
using Wpf.Ui.Controls;

namespace MonitorControl.Services;

/// <summary>
/// WPF-UI の ApplicationThemeManager および SystemThemeWatcher を用いて
/// テーマの適用と OS テーマ追従、高コントラスト補助ブラシの更新を制御するサービス実装です。
/// </summary>
public sealed class ThemeService : IThemeService
{
    private static readonly Color LightSecondaryTextColor = Color.FromRgb(0x3D, 0x3D, 0x3D);
    private static readonly Color DarkSecondaryTextColor = Color.FromRgb(0xC8, 0xC8, 0xC8);

    private Window? _attachedWindow;
    private bool _isWatchingSystemTheme;
    private AppThemeMode _currentMode = AppThemeMode.System;

    /// <summary>
    /// ThemeService を初期化し、テーマ変更イベントを購読します。
    /// </summary>
    public ThemeService()
    {
        ApplicationThemeManager.Changed += OnApplicationThemeChanged;
    }

    /// <inheritdoc />
    public void AttachWindow(Window window)
    {
        _attachedWindow = window;
        UpdateSystemThemeWatcher();
        UpdateSecondaryTextBrush(ApplicationThemeManager.GetAppTheme());
    }

    /// <inheritdoc />
    public void ApplyTheme(AppThemeMode mode)
    {
        _currentMode = mode;

        switch (mode)
        {
            case AppThemeMode.Light:
                ApplicationThemeManager.Apply(ApplicationTheme.Light, WindowBackdropType.Mica, updateAccent: true);
                break;

            case AppThemeMode.Dark:
                ApplicationThemeManager.Apply(ApplicationTheme.Dark, WindowBackdropType.Mica, updateAccent: true);
                break;

            default:
                ApplicationThemeManager.ApplySystemTheme();
                break;
        }

        UpdateSystemThemeWatcher();
        UpdateSecondaryTextBrush(ApplicationThemeManager.GetAppTheme());
    }

    private void OnApplicationThemeChanged(ApplicationTheme currentApplicationTheme, Color systemAccent)
    {
        UpdateSecondaryTextBrush(currentApplicationTheme);
    }

    private static void UpdateSecondaryTextBrush(ApplicationTheme theme)
    {
        if (Application.Current is null)
        {
            return;
        }

        var color = theme == ApplicationTheme.Dark
            ? DarkSecondaryTextColor
            : LightSecondaryTextColor;

        Application.Current.Resources["AppSecondaryTextBrush"] = new SolidColorBrush(color);
    }

    private void UpdateSystemThemeWatcher()
    {
        if (_attachedWindow is null)
        {
            return;
        }

        if (_currentMode == AppThemeMode.System)
        {
            if (!_isWatchingSystemTheme)
            {
                SystemThemeWatcher.Watch(_attachedWindow);
                _isWatchingSystemTheme = true;
            }
        }
        else if (_isWatchingSystemTheme)
        {
            SystemThemeWatcher.UnWatch(_attachedWindow);
            _isWatchingSystemTheme = false;
        }
    }
}
