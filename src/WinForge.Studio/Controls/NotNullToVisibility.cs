using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WinForge.Studio.Controls;

public sealed class NotNullToVisibility : IValueConverter
{
    public static NotNullToVisibility Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
