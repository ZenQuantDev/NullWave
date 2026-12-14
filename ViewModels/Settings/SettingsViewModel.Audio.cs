using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Services;

namespace NullWave.ViewModels;

/// <summary>A choice in a settings ComboBox: the saved key and the text shown.</summary>
public sealed record SettingOption(string Key, string Label)
{
    public override string ToString() => Label;
}

/// <summary>One equalizer slider. Moving it switches the preset to Custom.</summary>
public sealed partial class EqBand : ObservableObject
{
    private readonly Action<int, float> _changed;
    public EqBand(int index, string label, float db, Action<int, float> changed) { Index = index; Label = label; _value = db; _changed = changed; }
    public int Index { get; }
    public string Label { get; }
    private float _value;
    public float Value
    {
        get => _value;
        set { if (SetProperty(ref _value, AudioSettings.Clamp(MathF.Round(value)))) _changed(Index, _value); } // whole dB: the slider does not snap
    }
    internal void Show(float db) => SetProperty(ref _value, db, nameof(Value)); // no callback: a preset is being shown
}

public partial class SettingsViewModel
{
    /// <summary>Set by MainViewModel: the audio outputs the engine sees.</summary>
    public Func<IReadOnlyList<(string Id, string Name)>> ListAudioOutputs { get; set; } = () => Array.Empty<(string, string)>();

    public bool ShowNewAudio => NullWave.Helpers.DevMode.ShowV07Features;

    public bool EqualizerEnabled
    {
        get => _prefsService.Current.EqualizerEnabled;
        set { _prefsService.Update(p => p.EqualizerEnabled = value); OnPropertyChanged(); }
    }

    public IReadOnlyList<SettingOption> EqualizerPresets =>
        AudioSettings.Presets.Keys.Append("Custom").Select(k => new SettingOption(k, L("Settings_Audio_Eq_Preset_" + k))).ToList();

    public SettingOption? SelectedEqualizerPreset
    {
        get => EqualizerPresets.FirstOrDefault(o => o.Key == _prefsService.Current.EqualizerPreset);
        set
        {
            if (value is null || value.Key == _prefsService.Current.EqualizerPreset) return;
            _prefsService.Update(p => p.EqualizerPreset = value.Key);
            OnPropertyChanged();
            ShowEqualizerBands();
        }
    }

    private IReadOnlyList<EqBand>? _eqBands;
    public IReadOnlyList<EqBand> EqualizerBands => _eqBands ??= Enumerable.Range(0, AudioSettings.BandCount)
        .Select(i => new EqBand(i, AudioSettings.BandLabels[i], CurrentBands()[i], OnBandMoved)).ToList();

    private float[] CurrentBands() => AudioSettings.BandsFor(_prefsService.Current.EqualizerPreset, _prefsService.Current.EqualizerBands);

    private void ShowEqualizerBands()
    {
        var bands = CurrentBands();
        foreach (var b in EqualizerBands) b.Show(bands[b.Index]);
    }

    private void OnBandMoved(int index, float db)
    {
        var bands = EqualizerBands.Select(b => b.Value).ToList();
        _prefsService.Update(p => { p.EqualizerBands = bands; p.EqualizerPreset = "Custom"; });
        OnPropertyChanged(nameof(SelectedEqualizerPreset));
    }

    public float EqualizerPreamp
    {
        get => _prefsService.Current.EqualizerPreamp;
        set { _prefsService.Update(p => p.EqualizerPreamp = Math.Clamp(MathF.Round(value), -AudioSettings.MaxDb, AudioSettings.MaxPreampDb)); OnPropertyChanged(); OnPropertyChanged(nameof(EqualizerPreampDisplay)); }
    }

    public string EqualizerPreampDisplay => $"{EqualizerPreamp:+0;-0;0} dB";

    [RelayCommand]
    private void ResetEqualizer()
    {
        _prefsService.Update(p => { p.EqualizerPreset = "Flat"; p.EqualizerPreamp = 0; p.EqualizerBands = new(); });
        OnPropertyChanged(nameof(SelectedEqualizerPreset));
        OnPropertyChanged(nameof(EqualizerPreamp));
        OnPropertyChanged(nameof(EqualizerPreampDisplay));
        ShowEqualizerBands();
    }

    public IReadOnlyList<SettingOption> ReplayGainModes =>
        AudioSettings.ReplayGainModes.Select(k => new SettingOption(k, L("Settings_Audio_Rg_" + k))).ToList();

    public SettingOption? SelectedReplayGainMode
    {
        get => ReplayGainModes.FirstOrDefault(o => string.Equals(o.Key, _prefsService.Current.ReplayGainMode, StringComparison.OrdinalIgnoreCase));
        set { if (value is null) return; _prefsService.Update(p => p.ReplayGainMode = value.Key); OnPropertyChanged(); }
    }

    public double ReplayGainPreampDb
    {
        get => _prefsService.Current.ReplayGainPreampDb;
        set { _prefsService.Update(p => p.ReplayGainPreampDb = (float)Math.Clamp(Math.Round(value), -6, 6)); OnPropertyChanged(); OnPropertyChanged(nameof(ReplayGainPreampDisplay)); }
    }

    public string ReplayGainPreampDisplay => $"{ReplayGainPreampDb:+0;-0;0} dB";

    public bool MonoAudio
    {
        get => _prefsService.Current.MonoAudio;
        set { _prefsService.Update(p => p.MonoAudio = value); OnPropertyChanged(); }
    }

    public bool LoudnessLeveling
    {
        get => _prefsService.Current.LoudnessLeveling;
        set { _prefsService.Update(p => p.LoudnessLeveling = value); OnPropertyChanged(); }
    }

    private IReadOnlyList<SettingOption>? _audioOutputs;
    /// <summary>"System default" first, then the devices VLC lists. A saved device that is gone stays listed, marked.</summary>
    public IReadOnlyList<SettingOption> AudioOutputs => _audioOutputs is { Count: > 1 } cached ? cached : _audioOutputs = BuildAudioOutputs(); // rebuilt while the engine has not listed devices yet

    private IReadOnlyList<SettingOption> BuildAudioOutputs()
    {
        var list = new List<SettingOption> { new(string.Empty, L("Settings_Audio_Output_Default")) };
        list.AddRange(ListAudioOutputs().Select(d => new SettingOption(d.Id, d.Name)));
        var saved = _prefsService.Current.AudioOutputDevice;
        if (saved.Length > 0 && list.All(o => o.Key != saved))
            list.Add(new SettingOption(saved, L("Settings_Audio_Output_Missing")));
        return list;
    }

    public SettingOption? SelectedAudioOutput
    {
        get => AudioOutputs.FirstOrDefault(o => o.Key == _prefsService.Current.AudioOutputDevice);
        set { if (value is null) return; _prefsService.Update(p => p.AudioOutputDevice = value.Key); OnPropertyChanged(); }
    }

    [RelayCommand]
    private void RefreshAudioOutputs()
    {
        _audioOutputs = null;
        OnPropertyChanged(nameof(AudioOutputs));
        OnPropertyChanged(nameof(SelectedAudioOutput));
    }
}
