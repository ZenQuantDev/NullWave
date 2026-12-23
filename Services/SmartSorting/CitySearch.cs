using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services.SmartSorting;

/// <summary>A place from the city search. <see cref="Label"/> is what the user reads: "Berlin, State of Berlin, Germany".</summary>
public sealed record CityMatch(string Label, double Latitude, double Longitude);

/// <summary>Finds the coordinates of a city by its name (Open-Meteo geocoding, no key). Asked only when the user presses Search.</summary>
public static class CitySearch
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    /// <summary>The best matches, empty when there are none, or null when the service could not be reached.</summary>
    public static async Task<IReadOnlyList<CityMatch>?> FindAsync(string name, string language, CancellationToken ct = default)
    {
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name.Trim())}&count=6&language={language}&format=json";
        try
        {
            using var response = await Http.GetAsync(url, ct);
            return response.IsSuccessStatusCode ? Parse(await response.Content.ReadAsStringAsync(ct)) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException) { return null; }
    }

    /// <summary>Reads the places from the answer of the city search; entries without a name or position are left out.</summary>
    internal static IReadOnlyList<CityMatch> Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        if (!doc.RootElement.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Array) return []; // no match: no "results"
        var found = new List<CityMatch>();
        foreach (var place in results.EnumerateArray())
        {
            string? Text(string key) => place.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
            double? Number(string key) => place.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
            if (Text("name") is not { Length: > 0 } name || Number("latitude") is not { } latitude || Number("longitude") is not { } longitude) continue;
            var label = string.Join(", ", new[] { name, Text("admin1"), Text("country") }.Where(s => !string.IsNullOrEmpty(s)).Distinct());
            // Two decimals are about 1 km: enough for the weather, and the weather services learn no more than that.
            found.Add(new CityMatch(label, Math.Round(latitude, 2), Math.Round(longitude, 2)));
        }
        return found.DistinctBy(c => c.Label).ToList();
    }
}
