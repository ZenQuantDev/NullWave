using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers.Converters;
using NullWave.Services;
using NullWave.Services.Sync;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>A decision for the user. <see cref="Mine"/> and <see cref="Theirs"/> are the words on the two buttons.</summary>
public sealed record SyncQuestionRow(string Id, string Text, string Mine, string Theirs);

/// <summary>Two songs that may be the same.</summary>
public sealed record SyncPairRow(SongPair Pair, string Ours, string Theirs);

/// <summary>The sync window of one own device: what is synced, the preview, open questions.</summary>
public partial class SyncViewModel : ObservableObject, IDisposable
{
    private const int MaxRows = 100;
    private readonly DevicesViewModel _devices;
    private readonly SyncService _sync;
    private readonly string _key;
    private SyncSnapshot? _waiting;

    public string DeviceName { get; }
    public ObservableCollection<SyncQuestionRow> Questions { get; } = new();
    public ObservableCollection<SyncPairRow> Pairs { get; } = new();

    [ObservableProperty] private string _status = "";
    [ObservableProperty] private string _details = "";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private bool _needsYes; // the preview is shown and waits for "Start"

    public SyncViewModel(DevicesViewModel devices, SyncService sync, string keyHash)
    {
        (_devices, _sync, _key) = (devices, sync, keyHash);
        DeviceName = devices.Device(keyHash)?.Name ?? "";
        Status = LastRun();
        _sync.Changed += ShowQuestions;
        ShowQuestions();
    }

    private static string L(string key, params object[] args) => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance[key], args);

    private string LastRun() => _devices.Device(_key)?.SyncedUtc is { } last
        ? L("Sync_Last", RelativeTimeConverter.Instance.Convert(last, typeof(string), null, CultureInfo.CurrentCulture) ?? "") : L("Sync_Never");

    private SyncKinds Kinds => _devices.Device(_key)?.Sync ?? SyncKinds.None;
    private void Tick(SyncKinds kind, bool on)
    {
        _devices.SetSync(_key, on ? Kinds | kind : Kinds & ~kind, ByItself);
        (_waiting, NeedsYes, Details) = (null, false, ""); // the preview was for other ticks
    }

    public bool Favorites { get => Kinds.HasFlag(SyncKinds.Favorites); set => Tick(SyncKinds.Favorites, value); }
    public bool Playlists { get => Kinds.HasFlag(SyncKinds.Playlists); set => Tick(SyncKinds.Playlists, value); }
    public bool Plays { get => Kinds.HasFlag(SyncKinds.Plays); set => Tick(SyncKinds.Plays, value); }
    public bool Settings { get => Kinds.HasFlag(SyncKinds.Settings); set => Tick(SyncKinds.Settings, value); }
    public bool ByItself { get => _devices.Device(_key)?.SyncByItself == true; set => _devices.SetSync(_key, Kinds, value); }

    [RelayCommand]
    private async Task SyncNowAsync()
    {
        IsBusy = true;
        Status = L("Sync_Running");
        try { Show(await _devices.SyncNowAsync(_key)); }
        finally { IsBusy = false; }
    }

    [RelayCommand]
    private async Task StartAsync()
    {
        if (_waiting == null) return;
        IsBusy = true;
        Status = L("Sync_Backup");
        try { Show(await _devices.AcceptSyncAsync(_key, _waiting)); }
        finally { IsBusy = false; }
    }

    private void Show(SyncOutcome outcome)
    {
        (_waiting, NeedsYes, Status) = (outcome.Waiting, outcome.Waiting != null, outcome.Status);
        Details = outcome.Result is { } r ? Describe(r, outcome.Waiting != null) : "";
        Pairs.Clear();
        foreach (var pair in (outcome.Result?.Unsure ?? []).Take(MaxRows))
            if (_sync.SongName(pair.Ours) is { } ours) Pairs.Add(new SyncPairRow(pair, ours, outcome.Result!.Names.GetValueOrDefault(pair.Theirs, "?")));
    }

    internal static string Describe(SyncResult r, bool preview)
    {
        var lines = new List<string> { L("Sync_Both", r.Matched) };
        void Add(string key, int count) { if (count > 0) lines.Add(L(key, count)); }
        Add("Sync_Missing", r.Missing);
        Add("Sync_NewLists", r.NewLists);
        Add("Sync_SongsAdded", r.SongsAdded);
        Add("Sync_SongsOut", r.SongsTakenOut);
        Add("Sync_FavAdded", r.FavoritesAdded);
        Add("Sync_FavRemoved", r.FavoritesRemoved);
        Add("Sync_MorePlays", r.MorePlays);
        Add("Sync_SettingsChanged", r.Settings.Count);
        Add("Sync_NewQuestions", r.NewQuestions);
        if (preview) lines.Add(L("Sync_Safe"));
        return string.Join("\n", lines);
    }

    /// <summary>"Same song": remembered for every later sync.</summary>
    [RelayCommand]
    private async Task JoinAsync(SyncPairRow? row)
    {
        if (row == null || !Pairs.Remove(row)) return;
        try { _sync.Join(_key, row.Pair); }
        catch (Exception ex)
        {
            Log.Error(ex, "[Sync] The pair was not saved");
            Status = L("Sync_Failed");
            return;
        }
        Status = L("Sync_Joined");
        if (Pairs.Count == 0) await SyncNowAsync(); // the preview, or the sync, with these pairs
    }

    [RelayCommand]
    private void KeepMine(SyncQuestionRow? row) => Answer(row, false);

    [RelayCommand]
    private void TakeTheirs(SyncQuestionRow? row) => Answer(row, true);

    /// <summary>Keeps everything as it is on this device. There is no button for the opposite, because that could delete a lot at once.</summary>
    [RelayCommand]
    private void KeepAllMine() => Save(() => _sync.KeepMine(Questions.Select(q => q.Id).ToList()));

    private void Answer(SyncQuestionRow? row, bool takeTheirs)
    {
        if (row != null) Save(() => _sync.Answer(row.Id, takeTheirs));
    }

    private void Save(Action answer)
    {
        try { answer(); }
        catch (Exception ex)
        {
            Log.Error(ex, "[Sync] The answer was not saved");
            Status = L(_sync.IsPartlyRead ? "Library_PartlyRead" : "Sync_Failed");
            return;
        }
        Details = ""; // it still counted this question
        _devices.Answered();
    }

    public bool HasQuestions => Questions.Count > 0;

    private void ShowQuestions()
    {
        Questions.Clear();
        foreach (var question in _sync.Questions.Where(q => q.Device == _key).Take(MaxRows))
            if (Row(question) is { } row) Questions.Add(row);
        OnPropertyChanged(nameof(HasQuestions));
    }

    // Null: there is nothing left to decide, for example the song is not here any more.
    private SyncQuestionRow? Row(SyncQuestion q)
    {
        var ours = _sync.OursFor(q);
        var (kind, name) = (q.Key[..q.Key.IndexOf(':')], q.Key[(q.Key.IndexOf(':') + 1)..]);
        string? Text() => kind switch
        {
            "list" when SyncBook.ReadList(q.Value) is not { } => SyncBook.ReadList(ours) is { } mine ? L("Sync_Q_ListDeleted", mine.Name, DeviceName) : null,
            "list" when SyncBook.ReadList(ours) is not { } => L("Sync_Q_ListBack", SyncBook.ReadList(q.Value)!.Value.Name, DeviceName),
            "list" when SyncBook.ReadList(q.Value)!.Value.Name == SyncBook.ReadList(ours)!.Value.Name => L("Sync_Q_ListText", SyncBook.ReadList(ours)!.Value.Name, DeviceName),
            "list" => L("Sync_Q_ListName", SyncBook.ReadList(ours)!.Value.Name, SyncBook.ReadList(q.Value)!.Value.Name, DeviceName),
            "song" => _sync.SongName(SyncBook.SongOf(q.Key)) is { } song ? L("Sync_Q_SongDeleted", song, DeviceName) : null,
            "fav" => _sync.SongName(SyncBook.SongOf(q.Key)) is { } song ? L(q.Value == "1" ? "Sync_Q_FavThere" : "Sync_Q_FavHere", song, DeviceName) : null,
            _ => L("Sync_Q_Setting", L("Sync_Set_" + name), DeviceName),
        };
        if (Text() is not { } text) return null;
        if (q.Decided > 0) return new SyncQuestionRow(q.Id, L("Sync_Q_Decided", text), L("Sync_A_Fine"), L("Sync_A_Other"));
        var delete = kind == "song" || (kind == "list" && q.Value == null);
        return new SyncQuestionRow(q.Id, text, L(kind == "list" && ours == null ? "Sync_A_StayDeleted" : "Sync_A_Mine"),
            L(delete ? "Sync_A_Delete" : kind == "list" && ours == null ? "Sync_A_Back" : "Sync_A_Theirs"));
    }

    public void Dispose() => _sync.Changed -= ShowQuestions;
}
