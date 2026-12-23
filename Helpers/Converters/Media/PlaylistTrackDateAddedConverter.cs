using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Models;

namespace NullWave.Helpers.Converters;

/// <summary>When a song was added to this playlist, as local time.</summary>
public class PlaylistTrackDateAddedConverter : IMultiValueConverter
{
    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count == 2 && values[0] is Track track && values[1] is Playlist playlist)
            return LocalTimeConverter.Instance.Convert(playlist.GetDateAdded(track.Id), targetType, null, culture);
        return null;
    }
}