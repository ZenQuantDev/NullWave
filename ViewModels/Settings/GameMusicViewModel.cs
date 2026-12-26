using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Services;

namespace NullWave.ViewModels.Settings;

/// <summary>What NullWave offers with a game: the learned mix (no playlist), a playlist, or nothing.</summary>
public sealed record GameChoice(string Name, Guid? PlaylistId = null, bool Never = false);

/// <summary>A game in the list, with the user's choices for it. Every change is saved at once.</summary>
public sealed partial class GameRow : ObservableObject
{
    private readonly GameRecord _game;
    private readonly Action<GameRecord> _save;

    /// <param name="learning">How far the learning is; null when there is a mix.</param>
    public GameRow(GameRecord game, IReadOnlyList<GameChoice> choices, string? learning, Action<GameRecord> save)
    {
        (_game, Choices, Learning, _save) = (game, choices, learning, save);
        _choice = game.Never ? choices.First(c => c.Never) : choices.FirstOrDefault(c => c.PlaylistId is { } id && id.ToString() == game.PlaylistId) ?? choices[0];
        _startByItself = game.StartByItself;
    }

    public string Id => _game.Id;
    public string Name => _game.Name;
    public string? Learning { get; }
    public IReadOnlyList<GameChoice> Choices { get; }

    [ObservableProperty] private GameChoice? _choice;
    [ObservableProperty] private bool _startByItself;

    partial void OnChoiceChanged(GameChoice? value)
    {
        if (value == null) return; // the list on screen is being taken down
        (_game.PlaylistId, _game.Never) = (value.PlaylistId?.ToString(), value.Never);
        _save(_game);
    }

    partial void OnStartByItselfChanged(bool value) { _game.StartByItself = value; _save(_game); }
}

/// <summary>The card "Music for your games" in Settings > General.</summary>
/// <param name="changed">The switch was used.</param>
/// <param name="confirm">Asks before a game is forgotten; gets the name of the game.</param>
public sealed partial class GameMusicViewModel(DatabaseService db, PlaylistService playlists, PreferencesService prefs, Action changed, Func<string, Task<bool>> confirm) : ObservableObject
{
    public ObservableCollection<GameRow> Games { get; } = [];

    public bool IsOn
    {
        get => prefs.Current.GameMusic;
        set { prefs.Update(p => p.GameMusic = value); changed(); Refresh(); }
    }

    /// <summary>Nothing can be learned while the song history is off.</summary>
    public bool NeedsHistory => IsOn && !prefs.Current.SongHistoryEnabled;
    public bool NoneSeen => IsOn && Games.Count == 0;

    /// <summary>Reads the games again: when Settings opens, and after a change.</summary>
    public void Refresh()
    {
        var l = LocalizationService.Instance;
        var choices = playlists.GetAll().Select(p => new GameChoice(p.Name, p.Id))
            .Prepend(new(l["Settings_Games_Learned"])).Append(new(l["Settings_Games_Never"], Never: true)).ToList();
        Games.Clear();
        foreach (var game in db.GetGames()) Games.Add(new(game, choices, Learning(game.Id), db.SaveGame));
        OnPropertyChanged(string.Empty);
    }

    private string? Learning(string gameId)
    {
        var (songs, days) = db.GetGamePlays(gameId);
        var plays = songs.Sum(s => s.Plays);
        return plays < GameMix.MinPlays ? string.Format(LocalizationService.Instance["Settings_Games_Learning"], plays, GameMix.MinPlays)
            : days < GameMix.MinDays ? string.Format(LocalizationService.Instance["Settings_Games_LearningDays"], days, GameMix.MinDays) : null;
    }

    [RelayCommand]
    private async Task Forget(GameRow row)
    {
        if (!await confirm(row.Name)) return;
        await Task.Run(() => db.ForgetGame(row.Id));
        Refresh();
    }
}
