using System;
using System.Globalization;
using Avalonia;
using Avalonia.Data.Converters;

namespace NullWave.Helpers.Converters;

/// <summary>The width of the frame around the profile picture. Only "Ring" has a line.</summary>
public class FrameBorderThicknessConverter : IValueConverter
{
    public static readonly FrameBorderThicknessConverter Instance = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        // Added parentheses to fix CS8848 precedence warning
        return (value as string) switch
        {
            "Ring" => new Thickness(3),
            "Glow" => new Thickness(0), // the glow is the frame; a ring on top of it looked doubled
            _ => new Thickness(0)
        };
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}