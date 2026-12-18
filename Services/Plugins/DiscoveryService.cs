using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Plugins.Contracts;

namespace NullWave.Services.Plugins;

/// <summary>Asks the active <see cref="IDiscoveryProvider"/> for tracks to play next, and tidies its answer.</summary>
public sealed class DiscoveryService(ProviderRegistry registry)
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(10);
    public const int MaxLimit = 50, MaxRecent = 20;

    public bool IsAvailable => registry.GetActive<IDiscoveryProvider>(ProviderKind.Discovery) != null;

    /// <summary>Up to <paramref name="limit"/> suggestions that are not in <paramref name="recent"/> and not repeated; empty when there is no provider or it fails.</summary>
    public async Task<IReadOnlyList<TrackInfo>> RecommendAsync(IReadOnlyList<TrackInfo> recent, int limit, CancellationToken ct = default)
    {
        limit = Math.Clamp(limit, 1, MaxLimit);
        if (registry.GetActive<IDiscoveryProvider>(ProviderKind.Discovery) is not { } provider || recent.Count == 0) return [];
        var seed = recent.Count > MaxRecent ? recent.Skip(recent.Count - MaxRecent).ToList() : recent;
        var answer = await ProviderCaller.CallAsync<IReadOnlyList<TrackInfo>>(provider, t => provider.GetRecommendationsAsync(seed, limit, t), [], Timeout, ct);
        return Tidy(answer, recent, limit);
    }

    /// <summary>Cleans a suggestion list: drops entries without title or artist, anything already played recently, and repeats, then keeps at most the limit.</summary>
    internal static IReadOnlyList<TrackInfo> Tidy(IEnumerable<TrackInfo>? answer, IReadOnlyList<TrackInfo> recent, int limit)
    {
        static string Key(TrackInfo t) => (t.Artist.Trim() + "|" + t.Title.Trim()).ToLowerInvariant();
        var seen = new HashSet<string>(recent.Select(Key));
        return (answer ?? []).Where(t => !string.IsNullOrWhiteSpace(t.Title) && !string.IsNullOrWhiteSpace(t.Artist))
            .Where(t => seen.Add(Key(t))).Take(limit).ToList();
    }
}
