using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using NullWave.Helpers.Localization;

namespace NullWave.Services;

public class LocalizationService : INotifyPropertyChanged
{
    private static readonly Lazy<LocalizationService> _instance = new(() => new LocalizationService());
    public static LocalizationService Instance => _instance.Value;

    public event PropertyChangedEventHandler? PropertyChanged;

    private string _currentLanguage = "en-US";
    private Dictionary<string, string> _activeDictionary = Locales.English;
    private Dictionary<string, string> _previousDictionary = Locales.English;
    private int _version; // Bump on every language change to force binding re-evaluation

    public static List<KeyValuePair<string, string>> SupportedLanguages { get; } =
        Locales.Available.Select(l => new KeyValuePair<string, string>(l.Code, l.DisplayName)).ToList();

    public string CurrentLanguage => _currentLanguage;
    public int Version => _version;

    public string this[string key]
    {
        get
        {
            if (_activeDictionary.TryGetValue(key, out var val))
                return val;
            if (Locales.English.TryGetValue(key, out var englishVal))
                return englishVal;
            Serilog.Log.Warning("[Locale] Missing key: {Key}", key);
            return $"[{key}]";
        }
    }

    /// <summary>After a switch: a title written in the language before, in the current one. Any other text stays.</summary>
    internal string Retranslate(string title) =>
        _previousDictionary.Where(p => p.Value == title).OrderByDescending(p => p.Key.StartsWith("Toast_")).Select(p => this[p.Key]).FirstOrDefault() ?? title;

    /// <summary>"1 track", "5 tracks", in the plural form of the current language.</summary>
    public string TrackCount(int count) =>
        string.Format(this[TrackCountKey(PluralRules.GetCategory(count, _currentLanguage))], count);

    /// <summary>The text key for "N tracks" in this plural form.</summary>
    internal static string TrackCountKey(string category) =>
        category switch { "one" => "Library_ResultCount_One", "few" => "Library_ResultCount_Few", _ => "Library_ResultCount_Format" };

    private static readonly CultureInfo SystemCulture = CultureInfo.CurrentCulture;

    /// <summary>Dates keep the system's order and numbers, but their month and day names follow the app's language.</summary>
    private static void UseMonthNamesOf(string languageCode)
    {
        var known = Locales.Available.Any(l => l.Code == languageCode); // anything else shows English texts
        var names = CultureInfo.GetCultureInfo(known ? languageCode : "en-US").DateTimeFormat;
        var culture = (CultureInfo)SystemCulture.Clone();
        var format = culture.DateTimeFormat;
        if (format.Calendar is not GregorianCalendar) return; // its months are others
        format.MonthNames = names.MonthNames;
        format.MonthGenitiveNames = names.MonthGenitiveNames;
        format.AbbreviatedMonthNames = names.AbbreviatedMonthNames;
        format.AbbreviatedMonthGenitiveNames = names.AbbreviatedMonthGenitiveNames;
        format.DayNames = names.DayNames;
        format.AbbreviatedDayNames = names.AbbreviatedDayNames;
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.CurrentCulture = culture; // Avalonia gives the UI thread its own culture, which hides the default on a later switch
    }

    /// <summary>"December 2026", in the form that follows "since" (Russian: "декабря 2026").</summary>
    public static string MonthAndYear(DateTime date) =>
        $"{CultureInfo.CurrentCulture.DateTimeFormat.MonthGenitiveNames[date.Month - 1]} {date.Year}";

    /// <summary>Sets the first language at start.</summary>
    public void Initialize(string languageCode)
    {
        SetLanguage(languageCode);
    }

    /// <summary>Switches the language; every text on screen updates at once. Empty means English.</summary>
    public void SetLanguage(string languageCode)
    {
        var normalized = string.IsNullOrWhiteSpace(languageCode) ? "en-US" : languageCode;
        if (_currentLanguage == normalized && _version > 0) return;

        _currentLanguage = normalized;
        _previousDictionary = _activeDictionary;
        _activeDictionary = Locales.GetDictionary(_currentLanguage);
        _version++;
        UseMonthNamesOf(_currentLanguage);
        Serilog.Log.Information("[Locale] SetLanguage {Code} v{Version}", normalized, _version);

        // Notify ALL indexer bindings. Avalonia re-evaluates [Key] paths on "Item[]" notification.
        // We also fire a named property so any binding to Version (if used) updates too.
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Version)));
    }
}