using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace VelaMedia.App.Converters;

/// <summary>Visible when the value is true, a non-empty string, a non-zero number, or any other non-null object.</summary>
public sealed class VisibilityConverter : IValueConverter
{
    public bool Invert { get; set; }

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isTruthy = value switch
        {
            bool b => b,
            string s => !string.IsNullOrWhiteSpace(s),
            int i => i != 0,
            _ => value is not null,
        };
        return isTruthy ^ Invert ? Visibility.Visible : Visibility.Collapsed;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
