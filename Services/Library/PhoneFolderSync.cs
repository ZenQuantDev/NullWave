using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services.SmartSorting;
using Serilog;

namespace NullWave.Services;

/// <summary>Keeps the phone folder up to date: some quiet time after a change in the library or a playlist it copies what is new. Something like Syncthing carries
/// the folder to the phone. Meant for the UI thread, like <see cref="PlaylistService"/>; the copying runs in the background.</summary>
public sealed class PhoneFolderSync : IDisposable
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMinutes(2);

    private readonly LibraryService _library;
    private readonly PlaylistService _playlists;
    private readonly ExportService _export;
    private readonly PreferencesService _prefs;
    private readonly Action<PhoneSyncResult> _done;
    private readonly TimeProvider _clock;
    private readonly Action<Action> _onUi;
    private readonly Func<bool> _onBattery;
    private readonly CancellationTokenSource _stop = new();
    private ITimer? _timer;
    private string _last = "";

    /// <param name="done">Called on the UI thread after every run.</param>
    public PhoneFolderSync(LibraryService library, PlaylistService playlists, ExportService export, PreferencesService prefs, Action<PhoneSyncResult> done,
        TimeProvider? clock = null, Action<Action>? onUi = null, Func<bool>? onBattery = null)
    {
        (_library, _playlists, _export, _prefs, _done) = (library, playlists, export, prefs, done);
        _clock = clock ?? TimeProvider.System;
        _onUi = onUi ?? (a => Dispatcher.UIThread.Post(a));
        _onBattery = onBattery ?? OnBattery;
    }

    private static bool OnBattery() => PowerStateService.ReadPowerState() == PowerState.Battery;

    private bool IsOn => DevMode.ShowFutureFeatures && _prefs.Current.PhoneFolderAuto && _prefs.Current.PhoneFolderPath.Length > 0;

    /// <summary>The run that was started last.</summary>
    internal Task Running { get; private set; } = Task.CompletedTask;

    /// <summary>Follows the library from now on and looks once after the quiet time: songs may have changed while the folder was out of reach.</summary>
    public void Start()
    {
        if (!DevMode.ShowFutureFeatures) return;
        _library.LibraryChanged += OnLibraryChanged;
        _playlists.Changed += Kick;
        Kick();
    }

    private void OnLibraryChanged(object? sender, EventArgs e) => Kick();

    /// <summary>Something changed: look at the folder when it has been quiet for a while.</summary>
    public void Kick()
    {
        if (!IsOn || _stop.IsCancellationRequested) return;
        _timer ??= _clock.CreateTimer(_ => _onUi(OnQuiet), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _timer.Change(Quiet, Timeout.InfiniteTimeSpan);
    }

    private void OnQuiet()
    {
        // On battery the next change, or the next start, tries again.
        if (!IsOn || _stop.IsCancellationRequested || _library.LoadFailed || _onBattery()) return;
        if (!Running.IsCompleted) { Kick(); return; }
        Running = RunQuietlyAsync();
    }

    private async Task RunQuietlyAsync()
    {
        try
        {
            var wanted = Wanted();
            if (await Task.Run(() => Describe(wanted)) == _last) return; // LibraryChanged also comes with every counted play
            await RunNowAsync(PhoneRemoval.Few);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Log.Warning("[Phone] The folder could not be updated: {Error}", ex.GetType().Name); Log.Debug(ex, "[Phone]"); }
    }

    /// <summary>Brings the folder up to date now.</summary>
    /// <param name="create">The user chose the folder just now: make it when it is not there.</param>
    public async Task<PhoneSyncResult> RunNowAsync(PhoneRemoval removal, bool create = false, IProgress<int>? progress = null, CancellationToken ct = default, IReadOnlyCollection<string>? only = null)
    {
        var wanted = Wanted();
        var prefs = _prefs.Current;
        // Without a chosen playlist or artist nobody knows whether its songs should go: ask.
        // Songs that could not be read are not gone, and the playlists on the phone still have them.
        if (_library.LoadFailed || (removal == PhoneRemoval.Few && wanted.Missing.Count > 0)) removal = PhoneRemoval.None;
        var described = await Task.Run(() => Describe(wanted), CancellationToken.None); // before the copying: what is changed during it belongs to the next run
        using var both = CancellationTokenSource.CreateLinkedTokenSource(ct, _stop.Token);
        var result = await _export.SyncPhoneFolderAsync(wanted.Songs, _library.LoadFailed ? [] : wanted.Lists, prefs.PhoneFolderPath, new PhoneSyncOptions(prefs.PhoneFolderAlbums, removal, create) { SongFiles = _library.LinkedFiles(), SongFilesNow = _library.LinkedFiles, Only = only }, progress, both.Token);
        // While copies still wait, what is missing stays chosen: the next run then asks instead of removing.
        if (removal == PhoneRemoval.All && wanted.Missing.Count > 0 && result.Waiting.Count == 0) _prefs.Update(p => p.PhoneFolderChosen = p.PhoneFolderChosen.Except(wanted.Missing).ToList());
        _last = result.Failed == 0 && !result.FolderMissing ? described : ""; // otherwise the next change, whatever it is, tries again
        _done(result);
        return result;
    }

    private sealed record Choice(IReadOnlyList<Track> Songs, IReadOnlyList<(string Name, IReadOnlyList<Track> Tracks)> Lists, IReadOnlyList<string> Missing);

    private Choice Wanted()
    {
        var chosen = _prefs.Current.PhoneFolderChosen;
        var lists = _playlists.GetAll();
        switch (_prefs.Current.PhoneFolderMode)
        {
            case "artists":
                var songs = _library.GetAll().Where(t => chosen.Contains(TrackCollections.ArtistKey(t))).ToList();
                return new(songs, [], chosen.Except(songs.Select(TrackCollections.ArtistKey)).ToList());
            case "playlists":
                lists = lists.Where(p => chosen.Contains(p.Id.ToString())).ToList();
                return new(lists.SelectMany(p => p.Tracks).DistinctBy(t => t.Id).ToList(), Copy(lists), chosen.Except(lists.Select(p => p.Id.ToString())).ToList());
            default:
                return new(_library.GetAll().ToList(), Copy(lists), []);
        }
        // Playlists change on the UI thread while the copying runs in the background.
        static List<(string, IReadOnlyList<Track>)> Copy(IEnumerable<Playlist> lists) => lists.Select(p => (p.Name, (IReadOnlyList<Track>)p.Tracks.ToList())).ToList();
    }

    /// <summary>Everything the folder depends on, as one text to compare.</summary>
    private string Describe(Choice wanted)
    {
        var text = new StringBuilder(_prefs.Current.PhoneFolderPath).Append(_prefs.Current.PhoneFolderAlbums);
        foreach (var t in wanted.Songs) text.Append('\n').Append(t.Id).Append(t.FilePath).Append((int)t.Duration.TotalSeconds).Append(PhoneFolderPlan.TagText(t, false)); // another length: another file, also under the same name
        foreach (var (name, tracks) in wanted.Lists) text.Append('\n').Append(name).AppendJoin(',', tracks.Select(t => t.Id));
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    public void Dispose()
    {
        _library.LibraryChanged -= OnLibraryChanged;
        _playlists.Changed -= Kick;
        _stop.Cancel();
        _timer?.Dispose();
    }
}
