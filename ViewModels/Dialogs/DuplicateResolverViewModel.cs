using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels.Dialogs;

public sealed partial class DuplicateMemberViewModel : ObservableObject
{
    public DuplicateMemberViewModel(Track track, string groupName, bool keep, bool showName = false)
    {
        Track = track;
        GroupName = groupName;
        _isKeep = keep;
        var l = LocalizationService.Instance;
        var onDisk = !string.IsNullOrEmpty(track.FilePath) && System.IO.File.Exists(track.FilePath);
        Details = string.Join("  ·  ", new[]
        {
            track.Source.ToString(),
            track.Duration > TimeSpan.Zero ? track.DisplayDuration : "–",
            l[onDisk ? "Dup_OnDisk" : "Dup_LinkOnly"],
            string.Format(CultureInfo.CurrentCulture, l["Dup_Plays"], track.PlayCount),
            string.Format(CultureInfo.CurrentCulture, l["Dup_Added"], track.DateAdded.ToLocalTime().ToString("d", CultureInfo.CurrentCulture))
        });
        if (showName) Details = $"{track.Artist} – {track.Title}\n{Details}";
    }

    public Track Track { get; }
    public string GroupName { get; }
    public string Details { get; }
    [ObservableProperty] private bool _isKeep;
}

public sealed partial class DuplicateGroupViewModel : ObservableObject
{
    public DuplicateGroupViewModel(IReadOnlyList<Track> tracks, bool skip = false)
    {
        _skip = skip;
        var sameName = tracks.All(t => t.Title == tracks[0].Title && t.Artist == tracks[0].Artist);
        var name = Guid.NewGuid().ToString("N");
        Heading = $"{tracks[0].Artist} – {tracks[0].Title}";
        Members = tracks.Select((t, i) => new DuplicateMemberViewModel(t, name, keep: i == 0, showName: !sameName)).ToList();   // first = suggested
    }

    public string Heading { get; }
    public IReadOnlyList<DuplicateMemberViewModel> Members { get; }
    [ObservableProperty] private bool _skip;

    /// <summary>The track to keep: the one ticked, or the suggested one when the radio buttons did not settle.</summary>
    public Track Keeper => (Members.FirstOrDefault(m => m.IsKeep) ?? Members[0]).Track;
}

public sealed partial class DuplicateResolverViewModel : ObservableObject
{
    private readonly LibraryService _library;

    /// <param name="startSkipped">Every group begins as "leave alone": for matches the person should look at one by one.</param>
    public DuplicateResolverViewModel(LibraryService library, IEnumerable<IReadOnlyList<Track>> groups, bool startSkipped = false)
    {
        _library = library;
        Groups = groups.Select(g => new DuplicateGroupViewModel(g, startSkipped)).ToList();
        Summary = string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Dup_Summary"], Groups.Count);
        foreach (var g in Groups)
            g.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName != nameof(DuplicateGroupViewModel.Skip)) return;
                OnPropertyChanged(nameof(ApplyText));
                OnPropertyChanged(nameof(CanApply));
            };
    }

    public string ApplyText => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Dup_Apply"], Groups.Count(g => !g.Skip));
    public bool CanApply => Groups.Any(g => !g.Skip);

    /// <summary>Ticks the same kind of copy in every group that is not left alone. "local", "played" or "oldest".</summary>
    [RelayCommand]
    private void Keep(string rule)
    {
        foreach (var g in Groups.Where(g => !g.Skip))
        {
            var pick = rule switch
            {
                "local" => g.Members.FirstOrDefault(m => !string.IsNullOrEmpty(m.Track.FilePath) && System.IO.File.Exists(m.Track.FilePath)),
                "played" => g.Members.MaxBy(m => m.Track.PlayCount),
                _ => g.Members.MinBy(m => m.Track.DateAdded)
            };
            if (pick == null) continue; // no copy of that kind: the tick stays where it was
            foreach (var m in g.Members) m.IsKeep = m == pick;
        }
    }

    public IReadOnlyList<DuplicateGroupViewModel> Groups { get; }
    public string Summary { get; }
    public int Removed { get; private set; }
    public event Action? CloseRequested;

    /// <summary>Merges each group that is not skipped into the track chosen to stay. Returns how many tracks left the library.</summary>
    public async Task<int> ApplyAsync()
    {
        var work = Groups.Where(g => !g.Skip).Select(g => (g.Keeper, Others: g.Members.Select(m => m.Track).Where(t => t.Id != g.Keeper.Id).ToList())).ToList();
        Removed = await Task.Run(() => work.Sum(w => _library.MergeDuplicates(w.Keeper, w.Others)));
        return Removed;
    }

    [RelayCommand] private async Task Apply()
    {
        var n = await ApplyAsync();
        ToastService.Instance.Show(string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Dup_Done"], n), ToastType.Success);
        CloseRequested?.Invoke();
    }

    [RelayCommand] private void Cancel() => CloseRequested?.Invoke();
}
