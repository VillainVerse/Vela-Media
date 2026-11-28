using System.Globalization;
using System.Windows.Data;

namespace VelaMedia.App.Converters;

/// <summary>Turns a zero-based queue position into a 1-based label.</summary>
public sealed class RowNumberConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is int index ? (index + 1).ToString(culture) : string.Empty;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        Binding.DoNothing;
}
