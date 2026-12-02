using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WinForge.SetupCenter.Views;

/// <summary><c>true</c> esconde, <c>false</c> mostra.</summary>
public sealed class InverseBoolToVisibility : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
