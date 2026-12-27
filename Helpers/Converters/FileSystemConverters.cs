using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Material.Icons;
using NullWave.Models.FileSystem;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>Maps a file system node type to its sidebar/row icon.</summary>
public class NodeTypeToIconConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value switch
        {
            FileSystemNodeType.Drive => MaterialIconKind.Harddisk,
            FileSystemNodeType.Folder => MaterialIconKind.Folder,
            FileSystemNodeType.AudioFile => MaterialIconKind.MusicNote,
            _ => MaterialIconKind.File
        };

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

/// <summary>Formats a byte count as a human-readable file size.</summary>
public class FileSizeConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is long bytes ? Format(bytes) : string.Empty;

    /// <summary>"5.1 MB", in the app's language.</summary>
    public static string Format(long bytes)
    {
        var units = LocalizationService.Instance["Common_SizeUnits"].Split(' ');
        double size = bytes;
        int unit = 0;
        
        while (size >= 1024 && unit < units.Length - 1) 
        { 
            size /= 1024; 
            unit++; 
        }
        
        // Russian writes a decimal comma, also on an English system.
        var numbers = LocalizationService.Instance.CurrentLanguage.StartsWith("ru", StringComparison.Ordinal) ? CultureInfo.GetCultureInfo("ru-RU") : CultureInfo.CurrentCulture;
        return $"{size.ToString("0.#", numbers)} {units[unit]}";
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}