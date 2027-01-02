using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Input;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Plugins.Contracts;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.ViewModels.Base;

namespace NullWave.ViewModels;

public enum LyricsPanelState { NoTrack, NoSource, Loading, NotFound, Instrumental, Lines }

/// <summary>One line in the panel; <see cref="IsCurrent"/> drives the highlight, <see cref="IsPast"/> dims sung lines.</summary>
// Not a ViewModelBase: that one remembers every object for a language change, and a song has up to a hundred lines.
public sealed class LyricsLineItem(string text, TimeSpan time = default) : CommunityToolkit.Mvvm.ComponentModel.ObservableObject
{
    private bool _isCurrent, _isPast;
    public string Text { get; } = text;
    public TimeSpan Time { get; } = time;
    public bool IsCurrent { get => _isCurrent; set => SetProperty(ref _isCurrent, value); }
    public bool IsPast { get => _isPast; set => SetProperty(ref _isPast, value); }
}

/// <summary>The lyrics side panel, opened like Queue and Track details. Loads only while open.</summary>
public sealed class LyricsViewModel : ViewModelBase
{
    private readonly LyricsService _lyrics;
    private bool _isOpen, _isShownElsewhere, _isShownInTaskbar;
    private Track? _track;
    private Lyrics? _current;
    private int _currentIndex = -1;
    private TimeSpan _position, _offset;
    private LyricsPanelState _state = LyricsPanelState.NoTrack;
    private CancellationTokenSource? _load;

    private bool _isFollowing = true;

    public LyricsViewModel(LyricsService lyrics)
    {
        _lyrics = lyrics;
        SeekCommand = new RelayCommand<LyricsLineItem>(line =>
        {
            if (line == null || !IsSynced) return; // plain lyrics have no times
            IsFollowing = true;
            var at = line.Time - _offset;
            SeekRequested?.Invoke(at > TimeSpan.Zero ? at : TimeSpan.Zero);
        });
        FollowCommand = new RelayCommand(() => IsFollowing = true);
        SoonerCommand = new RelayCommand(() => Retime(Step));
        LaterCommand = new RelayCommand(() => Retime(-Step));
        ToggleTextSizeCommand = new RelayCommand(() =>
        {
            PreferencesService.Shared.Update(p => p.LyricsLargeText = !p.LyricsLargeText);
            ShowTextSize();
        });
        CloseCommand = new RelayCommand(() => IsOpen = false);
        ReloadCommand = new RelayCommand(() =>
        {
            if (_track == null) return;
            _lyrics.Forget(CacheKey(_track)); // a wrong match is asked for again
            _ = LoadAsync();
        });
    }

    public BulkObservableCollection<LyricsLineItem> Lines { get; } = new();
    public ICommand CloseCommand { get; }
    public ICommand ReloadCommand { get; }
    public ICommand SeekCommand { get; }
    public ICommand FollowCommand { get; }
    public ICommand ToggleTextSizeCommand { get; }
    public ICommand SoonerCommand { get; }
    public ICommand LaterCommand { get; }
    public bool CanTime => IsSynced && HasLines;
    /// <summary>"+0.5 s" when the words are shown sooner; empty while the timing is untouched.</summary>
    public string TimingText => _offset == TimeSpan.Zero ? ""
        : _offset.TotalSeconds.ToString("+0.0;-0.0", System.Globalization.CultureInfo.InvariantCulture) + " s";

    private static readonly TimeSpan Step = TimeSpan.FromSeconds(0.5), Most = TimeSpan.FromSeconds(60);

    private void Retime(TimeSpan by)
    {
        if (_track == null || !IsSynced) return;
        var next = _offset + by;
        if (next.Duration() > Most) return;
        _offset = next;
        _lyrics.SetOffset(TimingKey(_track), _offset);
        OnPropertyChanged(nameof(TimingText));
        SetPosition(_position);
        SaveFile();
    }

    /// <summary>The last writing of a .lrc file; they run one after another.</summary>
    internal Task Saving { get; private set; } = Task.CompletedTask;

    private void SaveFile()
    {
        if (!PreferencesService.Shared.Current.SaveLyricsFiles || _track?.FilePath is not { } song || _current is not { } lyrics) return;
        var sooner = _offset;
        Saving = Saving.ContinueWith(_ => LyricsFile.Save(song, lyrics, sooner), TaskScheduler.Default);
    }
    public event Action<TimeSpan>? SeekRequested;
    public bool IsSynced => _current?.Kind == LyricsKind.Synced;
    public bool IsLargeText => PreferencesService.Shared.Current.LyricsLargeText;
    internal void ShowTextSize() => OnPropertyChanged(nameof(IsLargeText));
    public string? ArtPath => _track?.AlbumArtPath;
    public string CopyText => string.Join(Environment.NewLine, Lines.Select(l => l.Text));

    /// <summary>False once the user scrolls by hand: the panel stops moving until asked back.</summary>
    public bool IsFollowing
    {
        get => _isFollowing;
        set { if (_isFollowing == value) return; _isFollowing = value; OnPropertyChanged(); OnPropertyChanged(nameof(ShowFollow)); }
    }
    public bool ShowFollow => !IsFollowing && IsSynced && HasLines;
    public bool CanReload => State is LyricsPanelState.Lines or LyricsPanelState.NotFound or LyricsPanelState.Instrumental;
    private static string CacheKey(Track t) => t.FilePath ?? t.Id.ToString();
    // Not the path, which changes when the song is sorted into folders. The link says which recording the timing was made for.
    private static string TimingKey(Track t) => $"{t.Id}|{t.Url}";

    public bool IsOpen
    {
        get => _isOpen;
        set
        {
            if (_isOpen == value) return;
            var wanted = Wanted;
            _isOpen = value;
            OnPropertyChanged();
            if (!wanted) _ = LoadAsync(); // a source may have been turned on since last time
        }
    }

    /// <summary>The full-screen player shows the lyrics too, without opening the side panel.</summary>
    public bool IsShownElsewhere
    {
        get => _isShownElsewhere;
        set
        {
            if (_isShownElsewhere == value) return;
            var wanted = Wanted;
            _isShownElsewhere = value;
            if (!wanted) _ = LoadAsync();
        }
    }

    /// <summary>The taskbar player or the card on the desktop shows the line that is sung.</summary>
    public bool IsShownInTaskbar
    {
        get => _isShownInTaskbar;
        set
        {
            if (_isShownInTaskbar == value) return;
            var wanted = Wanted;
            _isShownInTaskbar = value;
            if (!wanted && Wanted) _ = LoadAsync();
        }
    }

    // A station or an episode has no lyrics: with the taskbar on, its name would go to the sources all day.
    private bool Wanted => IsOpen || IsShownElsewhere || (IsShownInTaskbar && _track?.MediaType == MediaType.Music);

    /// <summary>The line that is sung now; null for lyrics without times, before the first line and in a pause.</summary>
    public string? SungLine => CurrentIndex >= 0 && CurrentIndex < Lines.Count && !string.IsNullOrWhiteSpace(Lines[CurrentIndex].Text) ? Lines[CurrentIndex].Text.Trim() : null;

    /// <summary>Seconds from the start of this line to the next one; 0 when nothing follows.</summary>
    public double SungSeconds => CurrentIndex >= 0 && CurrentIndex + 1 < Lines.Count ? (Lines[CurrentIndex + 1].Time - Lines[CurrentIndex].Time).TotalSeconds : 0;

    public LyricsPanelState State
    {
        get => _state;
        private set
        {
            _state = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasLines));
            OnPropertyChanged(nameof(Credit));
            OnPropertyChanged(nameof(IsSynced));
            OnPropertyChanged(nameof(ShowFollow));
            OnPropertyChanged(nameof(CanTime));
            OnPropertyChanged(nameof(TimingText));
            OnPropertyChanged(nameof(IsNoSource));
            OnPropertyChanged(nameof(CanReload));
            OnPropertyChanged(nameof(EmptyTitle));
            OnPropertyChanged(nameof(EmptyNote));
        }
    }

    public bool HasLines => State == LyricsPanelState.Lines;
    public bool IsNoSource => State == LyricsPanelState.NoSource;
    public string EmptyTitle => State switch
    {
        LyricsPanelState.NoSource => L("Lyrics_NoSource"),
        LyricsPanelState.Loading => L("Lyrics_Loading"),
        LyricsPanelState.NotFound => L("Lyrics_NotFound"),
        LyricsPanelState.Instrumental => L("Lyrics_Instrumental"),
        LyricsPanelState.NoTrack => L("Lyrics_NoTrack"),
        _ => string.Empty,
    };
    public string EmptyNote => State switch
    {
        LyricsPanelState.NoSource => L("Lyrics_NoSource_Desc"),
        LyricsPanelState.NotFound => L("Lyrics_NotFound_Desc"),
        _ => string.Empty,
    };
    private static string L(string key) => LocalizationService.Instance[key];
    public string Title => _track?.Title ?? string.Empty;
    public string Artist => _track?.Artist ?? string.Empty;
    public string Credit => _current == null ? string.Empty
        : string.Format(L(_current.Kind == LyricsKind.Synced ? "Lyrics_CreditSyncedFmt" : "Lyrics_CreditFmt"), _current.Source);

    /// <summary>Index of the highlighted line, -1 for none. The view scrolls it into view.</summary>
    public int CurrentIndex
    {
        get => _currentIndex;
        private set { if (_currentIndex == value) return; _currentIndex = value; OnPropertyChanged(); }
    }

    /// <summary>Switches to another song. The lyrics are only fetched while something shows them.</summary>
    public void SetTrack(Track? track)
    {
        if (ReferenceEquals(track, _track)) return;
        _track = track;
        _position = TimeSpan.Zero;
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(Artist));
        OnPropertyChanged(nameof(ArtPath));
        if (Wanted) _ = LoadAsync();
        else Clear(LyricsPanelState.NoTrack); // loaded again when opened
    }

    /// <summary>The song got another recording: its words and timing are looked up again.</summary>
    public void Reload(Track song) { if (ReferenceEquals(song, _track) && Wanted) _ = LoadAsync(); }

    /// <summary>A source may have been turned on in Settings: look again if the panel still says none is on.</summary>
    public void RefreshIfNoSource()
    {
        if (Wanted && State == LyricsPanelState.NoSource && _lyrics.IsAvailable) _ = LoadAsync();
    }

    // The position arrives a few times a second and the line takes 0.3 s to light up: without this it reads as late.
    private static readonly TimeSpan Lead = TimeSpan.FromSeconds(0.35);

    /// <summary>Called with the playback position; moves the highlight for synced lyrics.</summary>
    public void SetPosition(TimeSpan position)
    {
        _position = position; // remembered for lyrics that arrive while paused
        if (_current == null || !Wanted) return;
        var index = LyricsService.CurrentLine(_current, position + Lead + _offset);
        if (index == CurrentIndex) return;
        for (var i = 0; i < Lines.Count; i++) { Lines[i].IsCurrent = i == index; Lines[i].IsPast = i < index; }
        CurrentIndex = index;
    }

    private async Task LoadAsync()
    {
        _load?.Cancel();
        var cts = _load = new CancellationTokenSource();
        var track = _track;
        if (track == null) { Clear(LyricsPanelState.NoTrack); return; }

        Clear(LyricsPanelState.Loading);
        Lyrics? found;
        try
        {
            found = await _lyrics.GetAsync(track.ToInfo(), CacheKey(track), track.FilePath, PreferencesService.Shared.Current.PreferFileLyrics, cts.Token);
        }
        catch (OperationCanceledException) { return; }
        if (cts.IsCancellationRequested) return;

        // Started on the UI thread, so this resumes there.
        _current = found;
        _offset = _lyrics.Offset(TimingKey(track));
        Lines.ReplaceAll((found?.Lines ?? []).Select(l => new LyricsLineItem(l.Text, l.Time))); // one list update, not one per line
        if (_position > TimeSpan.Zero) SetPosition(_position);
        State = found switch
        {
            null => _lyrics.IsAvailable ? LyricsPanelState.NotFound : LyricsPanelState.NoSource,
            { Kind: LyricsKind.Instrumental } => LyricsPanelState.Instrumental,
            _ => LyricsPanelState.Lines,
        };
        SaveFile();
        if (CanTime && (IsOpen || IsShownElsewhere)) Hints.Show("lyrics-timing", L("Hint_LyricsTiming"));
    }

    private void Clear(LyricsPanelState state)
    {
        _current = null;
        Lines.Clear();
        IsFollowing = true;
        CurrentIndex = -1;
        State = state;
    }
}
