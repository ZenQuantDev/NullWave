using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace NullWave.Services;

/// <summary>
/// Caps how many downloads run at once from one site, on top of the total cap. Sites such as YouTube throttle a client that
/// opens many connections, so a user can keep the total at 5 and the site at 2. A waiting download looks again every 300 ms,
/// which also makes a changed limit apply to downloads already queued (shortcut: polling, fine for a queue of tens).
/// </summary>
internal sealed class SiteLimiter
{
    private readonly object _lock = new();
    private readonly Dictionary<string, int> _active = new();
    private int _limit = 5;

    public int Limit
    {
        get { lock (_lock) return _limit; }
        set { lock (_lock) _limit = Math.Clamp(value, 1, 5); }
    }

    /// <summary>"youtube.com" for youtu.be, music.youtube.com and www.youtube.com; the last two host labels otherwise.</summary>
    public static string KeyOf(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return "";
        var labels = uri.Host.ToLowerInvariant().Split('.');
        var key = labels.Length <= 2 ? uri.Host.ToLowerInvariant() : string.Join('.', labels[^2..]);
        return key == "youtu.be" ? "youtube.com" : key;
    }

    /// <summary>Waits for a free place at this url's site and takes it. Pass the returned key to <see cref="Leave"/>.</summary>
    public async Task<string> EnterAsync(string url, CancellationToken ct)
    {
        var key = KeyOf(url);
        while (true)
        {
            lock (_lock)
            {
                _active.TryGetValue(key, out var n);
                if (n < _limit) { _active[key] = n + 1; return key; }
            }
            await Task.Delay(300, ct);
        }
    }

    /// <summary>Gives back one slot for the site key after a download finished.</summary>
    public void Leave(string key)
    {
        lock (_lock)
        {
            if (!_active.TryGetValue(key, out var n)) return;
            if (n <= 1) _active.Remove(key); else _active[key] = n - 1;
        }
    }
}
