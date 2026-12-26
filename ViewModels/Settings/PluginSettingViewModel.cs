using System;
using System.Collections.Generic;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using NullWave.Plugins.Contracts;

namespace NullWave.ViewModels.Settings;

/// <summary>
/// One plugin setting from plugin.json, shown under the plugin's row. Every edit is written through the plugin's host,
/// which checks it against the declaration; a refused value snaps back to the stored one.
/// </summary>
public sealed partial class PluginSettingViewModel : ObservableObject
{
    private readonly IPluginHost _host;
    private bool _loading;

    public PluginSettingField Field { get; }
    public string Label => Field.Label;
    public string? Description => Field.Description;
    public bool HasDescription => !string.IsNullOrWhiteSpace(Field.Description);

    public bool IsBool => Field.Kind == PluginSettingKind.Bool;
    public bool IsNumber => Field.Kind == PluginSettingKind.Number;
    public bool IsText => Field.Kind is PluginSettingKind.Text or PluginSettingKind.Url;
    public bool IsSecret => Field.Kind == PluginSettingKind.Secret;
    public bool IsSelect => Field.Kind == PluginSettingKind.Select;

    public IReadOnlyList<string> Options => Field.Options;
    public decimal? Minimum => Field.Min is { } v ? (decimal)v : null;
    public decimal? Maximum => Field.Max is { } v ? (decimal)v : null;
    public decimal Increment => Field.Step is { } v and > 0 ? (decimal)v : 1m;

    /// <summary>Placeholder: the default for text, "saved" for a stored secret (its value is never shown).</summary>
    public bool HasStoredSecret => _secretStored;
    public string? Placeholder => IsSecret ? (_secretStored ? "••••••••" : null) : Field.Default;
    private bool _secretStored;

    [ObservableProperty] private string? _text;
    [ObservableProperty] private bool _flag;
    [ObservableProperty] private decimal? _number;
    [ObservableProperty] private string? _selected;

    public PluginSettingViewModel(PluginSettingField field, IPluginHost host)
    {
        Field = field;
        _host = host;
        Reload();
    }

    private void Reload()
    {
        _loading = true;
        var value = _host.GetSetting<string>(Field.Key);
        if (IsSecret)
        {
            _secretStored = !string.IsNullOrEmpty(value) && value != Field.Default;
            Text = null;
            OnPropertyChanged(nameof(Placeholder));
            OnPropertyChanged(nameof(HasStoredSecret));
        }
        else if (IsText) Text = value == Field.Default ? null : value; // the default shows as the placeholder
        else if (IsBool) Flag = bool.TryParse(value, out var flag) && flag;
        else if (IsNumber) Number = decimal.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : null;
        else Selected = value;
        _loading = false;
    }

    private void Commit(string? value)
    {
        if (_loading) return;
        // A blank secret box means "unchanged": the stored secret is never shown, so it is always blank.
        if (IsSecret && string.IsNullOrWhiteSpace(value)) return;
        _host.SetSetting(Field.Key, value);
        Reload();
    }

    partial void OnTextChanged(string? value) => Commit(value);
    partial void OnFlagChanged(bool value) => Commit(value ? "true" : "false");
    partial void OnNumberChanged(decimal? value) => Commit(value?.ToString(CultureInfo.InvariantCulture));
    partial void OnSelectedChanged(string? value) => Commit(value);
}
