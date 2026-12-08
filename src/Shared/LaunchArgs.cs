using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace WinForge.Shared;

/// <summary>
/// Argumentos comuns aos três apps, para tirar prints:
/// <c>--lang en|es|pt</c> usa o idioma sem salvar a preferência; <c>--screenshots</c> esconde o selo do modo demonstração.
/// </summary>
internal static class LaunchArgs
{
    private static readonly string[] Args = Environment.GetCommandLineArgs();

    public static bool Has(string name) => Args.Any(a => a.Equals(name, StringComparison.OrdinalIgnoreCase));

    public static string? Value(string name)
    {
        var i = Array.FindIndex(Args, a => a.Equals(name, StringComparison.OrdinalIgnoreCase));
        return i >= 0 && i + 1 < Args.Length ? Args[i + 1] : null;
    }

    public static bool HideDemoBadge => Has("--screenshots");
}

/// <summary>Selo "Modo demonstração": visível no modo demo, exceto com <c>--screenshots</c>.</summary>
internal sealed class DemoBadgeConverter : IValueConverter
{
    public static DemoBadgeConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true && !LaunchArgs.HideDemoBadge ? Visibility.Visible : Visibility.Collapsed;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
