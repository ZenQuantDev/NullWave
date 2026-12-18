using System;
using System.Globalization;
using System.Text.Json;

namespace NullWave.Helpers;

public static class BadgeRuleEvaluator
{
    /// <summary>How far along a not-yet-earned badge is: current and target for rules of the form "metric &gt;= number" (or &gt;),
    /// else null (a yes/no rule, a date rule, or an unknown metric has no meaningful progress).</summary>
    public static (double Current, double Target)? Progress(BadgeRule rule, Func<string, double?> metric)
    {
        if (rule.Op is not (">=" or ">") || rule.Value.ValueKind != JsonValueKind.Number) return null;
        var target = rule.Value.GetDouble();
        return target > 1 && metric(rule.Metric) is double a ? (Math.Max(0, a), target) : null;
    }

    /// <summary>True when the rule is met: "createdBefore" compares the profile creation date; any other metric is compared with ">=", ">", "<=", "<", "==" or "!=". An unknown metric is never earned.</summary>
    public static bool IsEarned(BadgeRule rule, Func<string, double?> metric, DateTime? createdUtc)
    {
        if (rule.Metric == "createdBefore")
        {
            return createdUtc.HasValue
                && DateTime.TryParse(rule.GetStringValue(), CultureInfo.InvariantCulture,
                       DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var cutoff)
                && createdUtc.Value < cutoff;
        }

        if (metric(rule.Metric) is not double a) return false;

        double target;
        switch (rule.Value.ValueKind)
        {
            case JsonValueKind.True: target = 1; break;
            case JsonValueKind.False: target = 0; break;
            case JsonValueKind.Number: target = rule.Value.GetDouble(); break;
            default: return false;
        }

        return rule.Op switch
        {
            ">=" => a >= target,
            ">"  => a > target,
            "<=" => a <= target,
            "<"  => a < target,
            "==" => Math.Abs(a - target) < 1e-9,
            "!=" => Math.Abs(a - target) >= 1e-9,
            _ => false
        };
    }
}