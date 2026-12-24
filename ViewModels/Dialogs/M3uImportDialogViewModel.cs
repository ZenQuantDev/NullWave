using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Models;
using NullWave.Services;
using System.Globalization;

namespace NullWave.ViewModels.Dialogs;

public partial class M3uImportDialogViewModel : ObservableObject
{
    private readonly M3uImportPreview _preview;

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(CanImport))] private string _playlistName = string.Empty;
    [ObservableProperty] private string _summaryText = string.Empty;
    [ObservableProperty] private string _statusText = string.Empty;
    [ObservableProperty] private IReadOnlyList<M3uImportMatch> _matches = new List<M3uImportMatch>();

    public bool CanImport => Matches.Count > 0 && !string.IsNullOrWhiteSpace(PlaylistName);
    public M3uImportResult? DialogResult { get; private set; }

    /// <summary>Missing songs that have a web link and can be added without their file (lists from paired devices). 0 hides the choice.</summary>
    public int Addable { get; }
    public bool HasAddable => Addable > 0;
    public string AddMissingText => string.Format(CultureInfo.CurrentCulture, LocalizationService.Instance["Share_AddMissing"], Addable);
    [ObservableProperty] private bool _addMissing = true;

    public M3uImportDialogViewModel(M3uImporter importer, string m3uPath)
        : this(importer.Preview(m3uPath), System.IO.Path.GetFileNameWithoutExtension(m3uPath)) { }

    public M3uImportDialogViewModel(M3uImportPreview preview, string fallbackName, bool offerMissing = false)
    {
        _preview = preview;
        Addable = offerMissing ? preview.Matches.Count(m => m.MatchedTrack == null && m.Entry.IsUrl) : 0;
        Matches = _preview.Matches;
        PlaylistName = _preview.PlaylistName ?? fallbackName;
        SummaryText = string.Format(CultureInfo.CurrentCulture,
            LocalizationService.Instance["M3uImport_Summary"],
            _preview.TotalEntries, _preview.MatchedCount, _preview.MissingCount);
        StatusText = HasAddable ? "" : _preview.MissingCount > 0
            ? LocalizationService.Instance["M3uImport_MissingStatus"]
            : LocalizationService.Instance["M3uImport_AllFoundStatus"];
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogResult = null;
        CloseRequested?.Invoke();
    }

    [RelayCommand]
    private void Import()
    {
        // Pass the preview and the user-chosen name back to the caller
        DialogResult = new M3uImportResult(PlaylistName, _preview, HasAddable && AddMissing);
        CloseRequested?.Invoke();
    }

    public event Action? CloseRequested;
    public sealed record M3uImportResult(string PlaylistName, M3uImportPreview Preview, bool AddMissing = false);
}