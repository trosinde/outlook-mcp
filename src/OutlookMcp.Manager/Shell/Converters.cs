using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using OutlookMcp.Manager.Tray;

namespace OutlookMcp.Manager.Shell;

/// <summary>True → Collapsed, false → Visible.</summary>
internal sealed class InverseVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Status colours shared with the tray menu: green #107C10, yellow #E3B100, red #C42B1C, grey.</summary>
internal static class ToneBrushes
{
    public static readonly SolidColorBrush Ok = Frozen(0x10, 0x7C, 0x10, 0xFF);
    public static readonly SolidColorBrush Attention = Frozen(0xE3, 0xB1, 0x00, 0xFF);
    public static readonly SolidColorBrush Error = Frozen(0xC4, 0x2B, 0x1C, 0xFF);
    public static readonly SolidColorBrush Neutral = Frozen(0x8A, 0x8A, 0x8A, 0xFF);

    public static SolidColorBrush For(TrayTone tone, byte alpha = 0xFF)
    {
        var c = (tone switch
        {
            TrayTone.Ok => Ok,
            TrayTone.Attention => Attention,
            TrayTone.Error => Error,
            _ => Neutral,
        }).Color;
        return alpha == 0xFF ? new SolidColorBrush(c) : Frozen(c.R, c.G, c.B, alpha);
    }

    private static SolidColorBrush Frozen(byte r, byte g, byte b, byte a)
    {
        var brush = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        brush.Freeze();
        return brush;
    }
}

internal sealed class ToneBrushConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        ToneBrushes.For(value is TrayTone tone ? tone : TrayTone.Neutral);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>Light tint of the tone as label background; readable in light and dark mode.</summary>
internal sealed class ToneBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        ToneBrushes.For(value is TrayTone tone ? tone : TrayTone.Neutral, alpha: 0x33);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
