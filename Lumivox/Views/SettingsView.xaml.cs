using System.Globalization;
using System.Windows.Controls;
using System.Windows.Data;
using Lumivox.Shared.Enums;

namespace Lumivox.Views;

public partial class SettingsView : UserControl
{
    public SettingsView()
    {
        InitializeComponent();
    }
}

public sealed class DensityConverter : IValueConverter
{
    public static readonly DensityConverter Comfortable = new(ThemeDensity.Comfortable);
    public static readonly DensityConverter Compact = new(ThemeDensity.Compact);

    private readonly ThemeDensity _target;

    public DensityConverter(ThemeDensity target)
    {
        _target = target;
    }

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is ThemeDensity d && d == _target;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => value is bool b && b ? _target : Binding.DoNothing;
}
