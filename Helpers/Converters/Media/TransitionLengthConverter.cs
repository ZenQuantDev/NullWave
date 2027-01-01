using System;
using System.Collections.Generic;
using System.Globalization;
using Avalonia.Data.Converters;
using NullWave.Services;

namespace NullWave.Helpers.Converters;

/// <summary>A song's id and the page's own transitions -> how long the one that leads to this song is ("3.0 s"), or null without one.</summary>
public class TransitionLengthConverter : IMultiValueConverter
{
    public static readonly TransitionLengthConverter Instance = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture) =>
        values is [Guid id, IReadOnlyDictionary<Guid, Transition> own, ..] && own.TryGetValue(id, out var transition)
            ? string.Format(LocalizationService.Instance["Transition_Seconds"], transition.Fade.TotalSeconds) : null;
}
