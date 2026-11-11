using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OutlookMcp.Manager.ViewModels;

/// <summary>Turns a string resource key into the localized text (Strings.*.xaml).</summary>
public sealed class ResourceKeyConverter : IValueConverter
{
    public static ResourceKeyConverter Instance { get; } = new();

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string key ? Application.Current?.TryFindResource(key) as string ?? key : string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
