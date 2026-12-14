using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Data.Converters;
using Avalonia.Media.Imaging;
using Avalonia.Platform;

namespace NullWave.Helpers.Converters;

public class AssetThumbConverter : IValueConverter
{
    public static readonly AssetThumbConverter Instance = new();
    private static readonly ConcurrentDictionary<string, Bitmap> Cache = new();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is not string uri || string.IsNullOrWhiteSpace(uri)) return null;
        if (Cache.TryGetValue(uri, out var cached)) return cached;

        return Load(uri);
    }

    /// <summary>Decodes the thumbnails on a pool thread so the gallery finds them ready; decoding six paintings on the UI thread held the Appearance tab for about half a second.</summary>
    public static void Warm(IEnumerable<string> uris)
    {
        var wanted = uris.Where(u => !string.IsNullOrWhiteSpace(u)).Distinct().ToList();
        _ = Task.Run(() => { foreach (var uri in wanted) Load(uri); });
    }

    private static Bitmap? Load(string uri)
    {
        if (Cache.TryGetValue(uri, out var cached)) return cached;
        try
        {
            using var stream = AssetLoader.Open(new Uri(uri));
            return Cache.GetOrAdd(uri, Bitmap.DecodeToWidth(stream, 256));
        }
        catch
        {
            return null;
        }
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}

public class IsBuiltInLockedConverter : IMultiValueConverter
{
    public static readonly IsBuiltInLockedConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values.Count >= 2 && values[0] is true && values[1] is false;
}