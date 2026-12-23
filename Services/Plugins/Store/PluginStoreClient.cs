using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NullWave.Helpers;
using Serilog;

namespace NullWave.Services.Plugins.Store;

/// <summary>What <see cref="PluginStoreClient.FetchIndexAsync"/> found: a verified index, and whether it is the saved copy (offline).</summary>
public sealed record StoreIndexResult(StoreIndex Index, bool FromCache);

/// <summary>
/// Fetches the signed plugin list and packages (FUTURE-DESIGN 20). Only on the user's action; one plain GET per file, no id
/// and no list of installed plugins is sent. Everything is verified by <see cref="PluginStore"/> before use. A failed fetch
/// falls back to the last good copy; an older index than one already seen is refused.
/// </summary>
public sealed class PluginStoreClient(HttpClient http, PluginStore store, string cacheDir)
{
    public const string IndexUrl = "https://raw.githubusercontent.com/ZenQuantDev/NullWave-plugins/main/plugins.json";
    /// <summary>Package downloads must start here: release assets of the index repository.</summary>
    public const string PackagePrefix = "https://github.com/ZenQuantDev/NullWave-plugins/releases/download/";

    private string IndexFile => Path.Combine(cacheDir, "plugins.json");
    private string SigFile => Path.Combine(cacheDir, "plugins.json.sig");

    /// <summary>Fetches the plugin list and its signature, checks both and saves them. Without a connection the saved copy is returned.</summary>
    public async Task<StoreIndexResult> FetchIndexAsync(CancellationToken ct = default)
    {
        var saved = LoadCache();
        byte[] json;
        string sig;
        var gotList = false;
        try
        {
            json = await GetBytesAsync(IndexUrl, PluginStore.MaxIndexBytes, ct);
            gotList = true;
            sig = Encoding.UTF8.GetString(await GetBytesAsync(IndexUrl + ".sig", 4096, ct)).Trim();
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or IOException or StoreException)
        {
            if (ct.IsCancellationRequested) throw;
            Log.Information("[PluginStoreClient] Could not fetch the index ({Reason}); using the saved copy if any", ex.Message);
            if (saved == null)
                throw ex is HttpRequestException { StatusCode: HttpStatusCode.NotFound } && gotList
                    ? new StoreListException(StoreListProblem.NotSigned, "The plugin list has no signature yet.")
                    : new StoreListException(StoreListProblem.Unreachable, "The plugin store could not be reached and there is no saved copy.");
            return new StoreIndexResult(saved, true);
        }

        var index = store.ReadIndex(json, sig); // size, signature and format are checked here
        if (saved?.Serial is { } old && (index.Serial is not { } fresh || StoreSafety.IsRollback(old, fresh)))
            throw new StoreListException(StoreListProblem.Older, "The store list is older than the one already seen; it was not used.");

        Directory.CreateDirectory(cacheDir);
        await File.WriteAllBytesAsync(IndexFile, json, ct);
        await File.WriteAllTextAsync(SigFile, sig, ct);
        return new StoreIndexResult(index, false);
    }

    /// <summary>Downloads a package after checking where it comes from; <see cref="PluginStore.InstallAsync"/> then checks hash and signature.</summary>
    public Task<byte[]> DownloadPackageAsync(StoreEntry entry, CancellationToken ct = default)
    {
        if (entry.DownloadUrl is not { } url || !url.StartsWith(PackagePrefix, StringComparison.Ordinal))
            throw new StoreException("The package address is not on the allowed list.");
        return GetBytesAsync(url, PluginStore.MaxPackageBytes, ct);
    }

    private StoreIndex? LoadCache()
    {
        try
        {
            if (!File.Exists(IndexFile) || !File.Exists(SigFile)) return null;
            return store.ReadIndex(File.ReadAllBytes(IndexFile), File.ReadAllText(SigFile).Trim());
        }
        catch (Exception ex) when (ex is StoreException or IOException or UnauthorizedAccessException)
        {
            Log.Debug(ex, "[PluginStoreClient] The saved copy is not usable");
            return null;
        }
    }

    private async Task<byte[]> GetBytesAsync(string url, int limit, CancellationToken ct)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(30));
        using var response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cts.Token);
        response.EnsureSuccessStatusCode();
        if (response.Content.Headers.ContentLength > limit) throw new StoreException("The download is too large.");
        await using var stream = await response.Content.ReadAsStreamAsync(cts.Token);
        using var buffer = new MemoryStream();
        var chunk = new byte[16384];
        int read;
        while ((read = await stream.ReadAsync(chunk, cts.Token)) > 0)
        {
            if (buffer.Length + read > limit) throw new StoreException("The download is too large.");
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }
}
