using System;

namespace NullWave.Helpers.Localization;

public static class PluralRules
{
    /// <summary>Plural category for a count: English-style "one" or "many"; Russian also has "few" (2-4, not 12-14) and its own "one" and "many".</summary>
    public static string GetCategory(int count, string languageCode)
    {
        var language = languageCode.Split('-', '_')[0];
        if (!string.Equals(language, "ru", StringComparison.OrdinalIgnoreCase))
            return count == 1 ? "one" : "many";

        var absoluteCount = Math.Abs((long)count);
        var lastTwoDigits = absoluteCount % 100;
        var lastDigit = absoluteCount % 10;

        if (lastDigit == 1 && lastTwoDigits != 11)
            return "one";
        if (lastDigit is >= 2 and <= 4 && lastTwoDigits is not (>= 12 and <= 14))
            return "few";
        return "many";
    }
}
