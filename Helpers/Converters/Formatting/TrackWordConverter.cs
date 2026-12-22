using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Helpers.Localization;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>The word "tracks" in the form that fits the count before it: a number or "3 of 40". The second value is LocalizationService.Version, only there so the text follows a language change.</summary>
public class TrackWordConverter : IMultiValueConverter
{
    public static readonly TrackWordConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        var words = (values.Count > 0 ? values[0]?.ToString() : null)?.Split(' ');
        if (words is null || !int.TryParse(words[^1], out var count)) return null;
        var loc = LocalizationService.Instance;
        var category = PluralRules.GetCategory(count, loc.CurrentLanguage);
        if (words.Length > 1) category = category == "one" ? "few" : "many"; // Russian after "of": из 21 трека, из 4 треков
        return string.Format(loc[LocalizationService.TrackCountKey(category)], "").Trim();
    }
}
