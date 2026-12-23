using System.Linq;
using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;
using NullWave.Services.Plugins.Store;

namespace NullWave.StoreSign;

/// <summary>
/// verify-index: checks a plugin list the way NullWave will read it, without the private key. Used by the plugin
/// index repository's CI. The rules below mirror <c>PluginStore</c> (id pattern, radio-only, size limits, package address); when
/// <c>PluginStore</c> changes, change them here too (a test compares the two).
/// </summary>
internal static class StoreVerify
{
    internal const int MaxIndexBytes = 1024 * 1024;
    internal const int MaxPackageBytes = 20 * 1024 * 1024;
    internal const string PackagePrefix = "https://github.com/ZenQuantDev/NullWave-plugins/releases/download/";
    internal static readonly Regex ValidId = new(@"^[a-z0-9][a-z0-9._-]{0,63}\z", RegexOptions.CultureInvariant);
    private static readonly Regex Hex64 = new(@"^[0-9a-fA-F]{64}\z", RegexOptions.CultureInvariant);

    public static int Run(string index, string[] options, TextWriter output, TextWriter error)
    {
        string publicKey = StoreSignature.PublicKey;
        bool allowPending = false, download = false;
        for (var i = 0; i < options.Length; i++)
        {
            switch (options[i])
            {
                case "--public-key" when i + 1 < options.Length: publicKey = options[++i]; break;
                case "--allow-pending": allowPending = true; break;
                case "--download": download = true; break;
                default: throw new InvalidOperationException("Unknown option. Use --public-key <base64>, --allow-pending, --download.");
            }
        }
        if (!StoreSignature.IsPublicKey(publicKey)) throw new InvalidOperationException("The public key must be 32 bytes in base64.");

        var problems = new List<string>();
        var bytes = File.ReadAllBytes(index);
        if (bytes.Length > MaxIndexBytes) problems.Add("The index is larger than the app accepts (1 MB).");

        var sigFile = index + ".sig";
        if (File.Exists(sigFile))
        {
            if (!StoreSignature.Verify(bytes, File.ReadAllText(sigFile).Trim(), publicKey))
                problems.Add("plugins.json.sig does not match plugins.json (edited after signing, or signed with another key).");
        }
        else if (!allowPending)
            problems.Add("plugins.json.sig is missing.");

        JsonElement[] plugins = [];
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            if (!root.TryGetProperty("formatVersion", out var fv) || fv.ValueKind != JsonValueKind.Number || fv.GetInt32() != 1)
                problems.Add("formatVersion must be 1.");
            // Without a serial the app cannot refuse an old list that is served again.
            if (root.TryGetProperty("serial", out var serial)
                ? serial.ValueKind != JsonValueKind.Number || !serial.TryGetInt64(out var n) || n < 1
                : !allowPending)
                problems.Add("serial must be a whole number, 1 or higher, one more than in the last signed list.");
            if (!root.TryGetProperty("plugins", out var list) || list.ValueKind != JsonValueKind.Array)
                problems.Add("plugins must be an array.");
            else plugins = [.. list.EnumerateArray().Select(e => e.Clone())];
        }
        catch (JsonException ex) { problems.Add($"Not valid JSON: {ex.Message}"); }

        using var http = download ? new HttpClient { Timeout = TimeSpan.FromSeconds(60) } : null;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        for (var i = 0; i < plugins.Length; i++)
            CheckEntry(plugins[i], $"entry {i}", publicKey, allowPending, http, seen, problems);

        foreach (var p in problems) error.WriteLine($"ERROR: {p}");
        if (problems.Count == 0) output.WriteLine($"OK: {plugins.Length} plugin(s)");
        return problems.Count == 0 ? 0 : 1;
    }

    // The same combinations as OutOfProcessProvider.Create in the app; a test compares the two.
    internal static readonly HashSet<string> SupportedKinds =
        ["Radio", "Metadata", "Weather", "Scrobble", "Metadata+Scrobble", "Mood", "Lyrics", "PlaylistImport", "Discovery"];

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static void CheckEntry(JsonElement e, string at, string publicKey, bool allowPending, HttpClient? http,
        HashSet<string> seen, List<string> problems)
    {
        var id = Str(e, "id"); var version = Str(e, "version");
        if (id == null || !ValidId.IsMatch(id) || id.EndsWith('.')) problems.Add($"{at}: the id is not valid.");
        if (string.IsNullOrWhiteSpace(version)) problems.Add($"{at}: version is missing.");
        if (id != null && version != null && !seen.Add($"{id}@{version}")) problems.Add($"{at}: duplicate {id}@{version}.");
        foreach (var field in new[] { "name", "author", "description" })
            if (string.IsNullOrWhiteSpace(Str(e, field))) problems.Add($"{at}: {field} is missing.");

        if (!e.TryGetProperty("kinds", out var kinds) || kinds.ValueKind != JsonValueKind.Array || kinds.GetArrayLength() == 0
            || !SupportedKinds.Contains(string.Join("+", kinds.EnumerateArray().Select(k => k.ToString()).Order(StringComparer.Ordinal))))
            problems.Add($"{at}: the store cannot carry plugins of this kind.");

        var domains = Domains(e);
        if (domains == null) problems.Add($"{at}: allowedDomains must list the websites from the package's plugin.json (an empty list if there are none).");

        var signature = Str(e, "signature");
        if (string.IsNullOrEmpty(signature) || signature == "TBD")
        {
            if (!allowPending) problems.Add($"{at}: not signed yet.");
            return;
        }
        var sha = Str(e, "sha256");
        if (sha == null || !Hex64.IsMatch(sha)) { problems.Add($"{at}: sha256 must be 64 hex characters."); return; }
        var hash = Convert.FromHexString(sha);
        if (!StoreSignature.Verify(hash, signature, publicKey)) problems.Add($"{at}: the package signature does not match.");

        var url = Str(e, "downloadUrl");
        if (url == null || !url.StartsWith(PackagePrefix, StringComparison.Ordinal) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        { problems.Add($"{at}: downloadUrl must be a release file of the plugin repository."); return; }
        if (http == null) return;
        try
        {
            var package = Download(http, uri);
            if (!CryptographicOperations.FixedTimeEquals(SHA256.HashData(package), hash))
                problems.Add($"{at}: the downloaded package does not match its sha256.");
            else if (domains != null && !domains.SetEquals(PackageDomains(package)))
                problems.Add($"{at}: allowedDomains is not the same as in the package's plugin.json.");
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or InvalidDataException or JsonException)
        {
            problems.Add($"{at}: could not check the package: {ex.Message}");
        }
    }

    private static HashSet<string>? Domains(JsonElement e) =>
        e.TryGetProperty("allowedDomains", out var list) && list.ValueKind == JsonValueKind.Array
        && list.EnumerateArray().All(d => d.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(d.GetString()))
            ? list.EnumerateArray().Select(d => d.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase)
            : null;

    internal static HashSet<string> PackageDomains(byte[] package)
    {
        using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        using var stream = (zip.GetEntry("plugin.json") ?? throw new InvalidDataException("plugin.json is missing.")).Open();
        using var manifest = JsonDocument.Parse(stream);
        return manifest.RootElement.TryGetProperty("permissions", out var p) && Domains(p) is { } domains ? domains : [];
    }

    private static byte[] Download(HttpClient http, Uri uri)
    {
        using var response = http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead).GetAwaiter().GetResult();
        response.EnsureSuccessStatusCode();
        using var stream = response.Content.ReadAsStream();
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = stream.Read(chunk, 0, chunk.Length)) > 0)
        {
            buffer.Write(chunk, 0, read);
            if (buffer.Length > MaxPackageBytes) throw new InvalidOperationException("the package is larger than the app accepts (20 MB).");
        }
        return buffer.ToArray();
    }
}
