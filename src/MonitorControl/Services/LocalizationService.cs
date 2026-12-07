using System.ComponentModel;
using System.Globalization;
using MonitorControl.Models;
using MonitorControl.Resources;

namespace MonitorControl.Services;

/// <summary>
/// アプリケーションの表示言語（System / English / Japanese）を管理し、
/// 言語切り替え時に UI バインディングへ即時通知するローカライズサービスです。
/// </summary>
public sealed class LocalizationService : INotifyPropertyChanged
{
    /// <summary>
    /// シングルトンインスタンスを取得します。
    /// </summary>
    public static LocalizationService Current { get; } = new();

    private AppLanguage _languageSetting = AppLanguage.System;
    private bool _isJapanese = IsSystemJapanese();

    private LocalizationService()
    {
    }

    /// <inheritdoc />
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// 表示言語が変更された際に発生します。
    /// </summary>
    public event EventHandler? LanguageChanged;

    /// <summary>
    /// 現在設定されている言語モードを取得します。
    /// </summary>
    public AppLanguage LanguageSetting => _languageSetting;

    /// <summary>
    /// 現在の実効言語が日本語かどうかを取得します。
    /// </summary>
    public bool IsJapanese => _isJapanese;

    /// <summary>
    /// 指定されたキーに対応するローカライズ文字列を取得します（XAML バインディング用インデクサ）。
    /// </summary>
    public string this[string key] => GetString(key);

    /// <summary>
    /// 表示言語を切り替え、すべての UI へ変更を通知します。
    /// </summary>
    public void SetLanguage(AppLanguage language)
    {
        _languageSetting = language;
        _isJapanese = language switch
        {
            AppLanguage.Japanese => true,
            AppLanguage.English => false,
            _ => IsSystemJapanese()
        };

        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        LanguageChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// 指定されたキーのローカライズ文字列を取得します。
    /// </summary>
    public string GetString(string key)
    {
        var dict = _isJapanese ? AppStrings.Japanese : AppStrings.English;
        if (dict.TryGetValue(key, out var value))
        {
            return value;
        }

        return AppStrings.English.TryGetValue(key, out var fallback) ? fallback : key;
    }

    /// <summary>
    /// 指定されたキーのフォーマット文字列を適用して返します。
    /// </summary>
    public string Format(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, GetString(key), args);

    private static bool IsSystemJapanese() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ja", StringComparison.OrdinalIgnoreCase);
}
