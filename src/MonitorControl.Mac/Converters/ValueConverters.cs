using System.Globalization;
using Avalonia.Data.Converters;

namespace MonitorControl.Mac.Converters;

/// <summary>
/// 整数値が指定されたパラメーターと一致するかを判定するコンバーターです（タブ切り替え等に使用）。
/// </summary>
public sealed class IntEqualsConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int intValue && parameter is string paramText && int.TryParse(paramText, out var target))
        {
            return intValue == target;
        }

        return false;
    }

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>
/// 文字列が空でないかを判定するコンバーターです。
/// </summary>
public sealed class StringNotEmptyConverter : IValueConverter
{
    /// <inheritdoc />
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is string s && !string.IsNullOrWhiteSpace(s);

    /// <inheritdoc />
    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
