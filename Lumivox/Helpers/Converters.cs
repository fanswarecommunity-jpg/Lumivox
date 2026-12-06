using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Lumivox.Shared.Enums;

namespace Lumivox.Helpers;

public sealed class BoolToVisConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool b = value is bool flag && flag;
        if (parameter?.ToString() == "Invert") b = !b;
        return b ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is Visibility v && v == Visibility.Visible;
}

public sealed class NullOrEmptyToVisConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        bool hasValue = value switch
        {
            string s => !string.IsNullOrWhiteSpace(s),
            int n => n > 0,
            _ => value is not null
        };
        if (parameter?.ToString() == "Invert") hasValue = !hasValue;
        return hasValue ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class InitialLetterConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var s = value?.ToString()?.Trim();
        return string.IsNullOrEmpty(s) ? "?" : s[..1].ToUpperInvariant();
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class HexToAvatarBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var hex = value?.ToString() ?? "#8B5CFF";
        var tone = AnimationHelper.C(hex);
        return new LinearGradientBrush(AnimationHelper.Shade(tone, 0.2), AnimationHelper.Shade(tone, -0.3), 45);
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class HexToNameBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var hex = value?.ToString() ?? "#8B5CFF";
        return new SolidColorBrush(AnimationHelper.Shade(AnimationHelper.C(hex), 0.25));
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class PresenceToBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is PresenceStatus status && status != PresenceStatus.Offline)
            return Application.Current.FindResource("SuccessBrush");
        return Application.Current.FindResource("MutedBrush");
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class FormatTimeConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is DateTimeOffset dto)
            return dto.LocalDateTime.ToString("h:mm tt", CultureInfo.InvariantCulture);
        return string.Empty;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public sealed class ServerGradientConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var a = values.Length > 0 ? values[0]?.ToString() ?? "#29D3C5" : "#29D3C5";
        var b = values.Length > 1 ? values[1]?.ToString() ?? "#1B8E9A" : "#1B8E9A";
        return new LinearGradientBrush(AnimationHelper.C(a), AnimationHelper.C(b), 35);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
