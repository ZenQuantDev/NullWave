using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using Material.Icons;
using NullWave.Helpers.Converters;
using NullWave.Models;

namespace NullWave.ViewModels;

public partial class SourceFilterViewModel : ObservableObject
{
    [ObservableProperty] [NotifyPropertyChangedFor(nameof(IsEmpty))] private int _trackCount;
    /// <summary>A source with no tracks stays listed but faint, so the list reads as what you actually have.</summary>
    public bool IsEmpty => TrackCount == 0;
    [ObservableProperty] private bool _isActive;

    public string DisplayName => LibraryTextConverter.Text(Source)!;
    /// <summary>Asks for the name again after a language change.</summary>
    public void RefreshName() => OnPropertyChanged(nameof(DisplayName));
    public TrackSource Source { get; }
    public MaterialIconKind IconKind { get; }
    public string IconColor { get; }
    public ICommand FilterCommand { get; }

    public SourceFilterViewModel(
        TrackSource source, 
        MaterialIconKind iconKind, 
        string iconColor,
        ICommand filterCommand)
    {
        Source = source;
        IconKind = iconKind;
        IconColor = iconColor;
        FilterCommand = filterCommand;
    }
}