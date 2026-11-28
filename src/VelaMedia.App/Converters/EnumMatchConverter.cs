using System.Globalization;
using System.Windows.Data;

namespace VelaMedia.App.Converters;

/// <summary>Two-way bridge between a group of radio buttons and one enum property; the parameter names the enum member.</summary>
public sealed class EnumMatchConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is not null && parameter is string name && value.ToString() == name;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true && parameter is string name && Enum.TryParse(targetType, name, out var parsed)
            ? parsed
            : Binding.DoNothing;
}
