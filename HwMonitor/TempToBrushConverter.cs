using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace HwMonitor;

/// <summary>Green → amber → red depending on temperature (°C).</summary>
public sealed class TempToBrushConverter : IValueConverter
{
    public static readonly SolidColorBrush Cool = Freeze(Color.FromRgb(0x6C, 0xCB, 0x5F));
    public static readonly SolidColorBrush Warm = Freeze(Color.FromRgb(0xFC, 0xB9, 0x00));
    public static readonly SolidColorBrush Hot = Freeze(Color.FromRgb(0xFF, 0x63, 0x5C));
    public static readonly SolidColorBrush None = Freeze(Color.FromRgb(0x9A, 0x9A, 0x9A));

    public static SolidColorBrush For(double t) => t <= 0 ? None : t < 70 ? Cool : t < 85 ? Warm : Hot;

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        For(value is double d ? d : 0);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static SolidColorBrush Freeze(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }
}
