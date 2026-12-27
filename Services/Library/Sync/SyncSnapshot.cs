using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using NullWave.Services.P2P;

namespace NullWave.Services.Sync;

public sealed record SyncPlay(Guid Song, string Device, int Count);

/// <summary>What one own device tells another: its songs (never a path), and its table. Everything that arrives is cleaned in <see cref="Decode"/>.</summary>
/// <param name="Kinds">What is ticked there.</param>
/// <param name="Now">Its clock, in ms since 1970.</param>
public sealed record SyncSnapshot(SyncKinds Kinds, long Now)
{
    public const int MaxBytes = 16 * 1024 * 1024;         // packed, as sent
    private const int MaxPlainBytes = 128 * 1024 * 1024;  // a small file that unpacks to gigabytes stops here
    private const int MaxRows = 500_000;
    private const long LastMs = 253_402_300_799_999;       // the year 9999

    public IReadOnlyList<SongCard> Songs { get; init; } = [];
    /// <summary>Pairs the sender knows: the receiver's id → the sender's.</summary>
    public IReadOnlyDictionary<Guid, Guid> Links { get; init; } = new Dictionary<Guid, Guid>();
    public IReadOnlyDictionary<string, SyncItem> Items { get; init; } = new Dictionary<string, SyncItem>();
    public IReadOnlyList<SyncPlay> Plays { get; init; } = [];
    /// <summary>Ids that count for another song since two copies became one: old → new.</summary>
    public IReadOnlyDictionary<Guid, Guid> Joined { get; init; } = new Dictionary<Guid, Guid>();

    // As sent. Short names, because there can be a hundred thousand rows.
    private sealed record Row(string K, string? V, string N, long T);
    private sealed record Sent(int Kinds, long Now, List<SongCard>? Songs, Dictionary<Guid, Guid>? Links, List<Row>? Items, List<SyncPlay>? Plays, Dictionary<Guid, Guid>? Joined);
    private static readonly JsonSerializerOptions Json = new() { DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingDefault };

    public byte[] Encode()
    {
        using var packed = new MemoryStream();
        using (var zip = new GZipStream(packed, CompressionLevel.Optimal, leaveOpen: true))
            JsonSerializer.Serialize(zip, new Sent((int)Kinds, Now, [.. Songs], new(Links), Items.Select(i => new Row(i.Key, i.Value.Value, i.Value.Versions, i.Value.At)).ToList(), [.. Plays], new(Joined)), Json);
        return packed.Length <= MaxBytes ? packed.ToArray() : throw new InvalidDataException("The library is too large to sync.");
    }

    /// <summary>Reads what another device sent. Rows that make no sense are left out. Throws InvalidDataException when it is not a table at all.</summary>
    public static SyncSnapshot Decode(byte[] packed)
    {
        Sent? sent;
        try
        {
            using var zip = new GZipStream(new MemoryStream(packed), CompressionMode.Decompress);
            using var plain = new MemoryStream();
            var buffer = new byte[81920];
            for (int n; (n = zip.Read(buffer)) > 0;)
            {
                if (plain.Length + n > MaxPlainBytes) throw new InvalidDataException("The library is too large.");
                plain.Write(buffer, 0, n);
            }
            plain.Position = 0;
            sent = JsonSerializer.Deserialize<Sent>(plain, Json);
        }
        catch (JsonException) { throw new InvalidDataException("Malformed sync data."); }
        if (sent == null || sent.Now is < 0 or > LastMs || sent.Songs?.Count > MaxRows || sent.Items?.Count > MaxRows || sent.Plays?.Count > MaxRows || sent.Links?.Count > MaxRows || sent.Joined?.Count > MaxRows)
            throw new InvalidDataException("Malformed sync data.");

        return new SyncSnapshot((SyncKinds)sent.Kinds & SyncKinds.All, sent.Now)
        {
            Songs = (sent.Songs ?? []).Where(s => s != null && s.Id != Guid.Empty).DistinctBy(s => s.Id).Select(s => new SongCard(s.Id, SharedList.Clean(s.Title, 300) ?? "", SharedList.Clean(s.Artist, 300) ?? "", s.Seconds is >= 0 and < 10_000_000 ? s.Seconds : 0)
            {
                Hash = Short(s.Hash), Recording = Short(s.Recording), Acoust = Short(s.Acoust), Url = s.Url is { Length: <= 2000 } ? s.Url : null, Last = Math.Clamp(s.Last, 0, LastMs),
            }).ToList(),
            Links = sent.Links ?? new(),
            Joined = sent.Joined ?? new(),
            Items = (sent.Items ?? []).Where(r => r?.K != null && r.T is >= 0 and <= LastMs && SyncVersions.IsValid(r.N)).DistinctBy(r => r.K)
                .Select(r => (r.K, Item: Clean(r))).Where(r => r.Item != null).ToDictionary(r => r.K, r => r.Item!),
            Plays = (sent.Plays ?? []).Where(p => p is { Count: > 0 and < 10_000_000 } && SyncVersions.IsName(p.Device)).ToList(),
        };
    }

    private static string? Short(string? text) => text is { Length: > 0 and <= 128 } ? text : null;

    private static bool IsId(ReadOnlySpan<char> text) => text.Length == 32 && Guid.TryParseExact(text, "N", out var id) && id != Guid.Empty;

    private static SyncItem? Clean(Row row)
    {
        var (key, value) = (row.K, row.V);
        SyncItem With(string? clean) => new(clean, row.N, row.T);
        if (key.StartsWith("fav:", StringComparison.Ordinal)) return IsId(key.AsSpan(4)) && value is "0" or "1" ? With(value) : null;
        if (key.StartsWith("song:", StringComparison.Ordinal)) return IsId(key.AsSpan(5)) && value is "gone" or "kept" ? With(value) : null;
        if (key.StartsWith("in:", StringComparison.Ordinal))
            return key.Length == 68 && key[35] == ':' && IsId(key.AsSpan(3, 32)) && IsId(key.AsSpan(36))
                && (value == null || value.Length <= 30 && double.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var place) && Math.Abs(place) < 1e12) ? With(value) : null;
        if (key.StartsWith("set:", StringComparison.Ordinal)) return SyncSettings.Clean(key[4..], value) is { } settings ? With(settings) : null;
        if (!key.StartsWith("list:", StringComparison.Ordinal) || !IsId(key.AsSpan(5))) return null;
        if (value == null) return With(null);
        return SyncBook.ReadList(value) is { } list && SharedList.Clean(list.Name, 200) is { } name ? With(SyncBook.Text(name, CleanLines(list.Description))) : null;
    }

    // A description may have several lines.
    private static string? CleanLines(string? text) => text == null ? null
        : string.Join('\n', text.ReplaceLineEndings("\n").Split('\n').Take(50).Select(l => SharedList.Clean(l, 1000) ?? "")).Trim() is { Length: > 0 } clean ? clean : null;
}
