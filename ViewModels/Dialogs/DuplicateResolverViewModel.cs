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
    public DuplicateMemberViewModel(Track track, string groupName, bool keep)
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
            string.Format(CultureInfo.CurrentCulture, l["Dup_Added"], track.DateAdded.ToString("d", CultureInfo.CurrentCulture))
        });
    }

    public Track Track { get; }
    public string GroupName { get; }
    public string Details { get; }
    [ObservableProperty] private bool _isKeep;
}

public sealed partial class DuplicateGroupViewModel : ObservableObject
{
    public DuplicateGroupViewModel(IReadOnlyList<Track> tracks)
    {
        var name = Guid.NewGuid().ToString("N");
        Heading = $"{tracks[0].Artist} – {tracks[0].Title}";
        Members = tracks.Select((t, i) => new DuplicateMemberViewModel(t, name, keep: i == 0)).ToList();   // first = suggested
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

    public DuplicateResolverViewModel(LibraryService library, IEnumerable<IReadOnlyList<Track>> groups)
    {
        _library = library;
        Groups = groups.Select(g => new DuplicateGroupViewModel(g)).ToList();
        Summary = string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Dup_Summary"], Groups.Count);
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
