using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NullWave.Helpers;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Plugins;
using NullWave.Services.Security;
using NullWave.Services.SmartSorting;
using NullWave.ViewModels.Settings;
using Serilog;
using Serilog.Events;

namespace NullWave.ViewModels;

public partial class SettingsViewModel
{
    [ObservableProperty] private string _thumbnailStatus = string.Empty;
    [ObservableProperty] private string _repairStatus = string.Empty;
    [ObservableProperty] private string _sweepStatus = string.Empty;
    [ObservableProperty] private string _vacuumStatus = string.Empty;
    [ObservableProperty] private string _verifyLinksStatus = string.Empty;
    [ObservableProperty] private string _checkFilesStatus = string.Empty;
    [ObservableProperty] private string _healthStatus = string.Empty;
    [ObservableProperty] private string _tagCoverageStatus = string.Empty;
    [ObservableProperty] private string _forceCleanStatus = string.Empty;
    [ObservableProperty] private string _dedupeStatus = string.Empty;
    [ObservableProperty] private string _syncFilesStatus = string.Empty;

    [RelayCommand] private void ClearThumbnails() { ThumbnailStatus = L("Settings_Maintenance_Status_ClearingThumbnails"); ClearThumbnailsRequested?.Invoke(); }
    [RelayCommand] private void RepairPaths() { RepairStatus = L("Settings_Maintenance_Status_ScanningPaths"); RepairPathsRequested?.Invoke(); }
    [RelayCommand] private void RebuildFromFiles() { RepairStatus = L("Settings_Maintenance_Status_ScanningDownloads"); RebuildFromFilesRequested?.Invoke(); }
    [RelayCommand] private void ReimportAssets() { RepairStatus = L("Settings_Maintenance_Status_ScanningDownloads"); ReimportAssetsRequested?.Invoke(); }
    [RelayCommand] private void ForceMetaResync() { RepairStatus = L("Settings_Maintenance_Status_ResyncStarting"); ForceMetaResyncRequested?.Invoke(); }
    [RelayCommand] private void PreviewOrphanedFiles() { SweepStatus = LocalizationService.Instance["Settings_Maintenance_Sweep_Scanning"]; SweepOrphanedFilesRequested?.Invoke(true); }
    [RelayCommand] private void SweepOrphanedFiles() { SweepStatus = LocalizationService.Instance["Settings_Maintenance_Sweep_Moving"]; SweepOrphanedFilesRequested?.Invoke(false); }
    [RelayCommand] private void VacuumDatabase() { VacuumStatus = L("Settings_Maintenance_Status_OptimizingDatabase"); VacuumDatabaseRequested?.Invoke(); }
    [RelayCommand] private void RebuildSearchIndex() { RebuildSearchIndexRequested?.Invoke(); }
    [RelayCommand] private void CheckHealth() { HealthStatus = L("Settings_Maintenance_Status_CheckingHealth"); HealthScoreRequested?.Invoke(); }
    [RelayCommand] private void CheckFiles() { CheckFilesStatus = L("Settings_Maintenance_Status_CheckingFiles"); CheckFilesRequested?.Invoke(); }
    public bool WeeklyIntegrityCheck { get => _prefsService.Current.WeeklyIntegrityCheck; set { _prefsService.Update(p => p.WeeklyIntegrityCheck = value); OnPropertyChanged(); } }
    [RelayCommand] private void VerifyLinks() { VerifyLinksStatus = L("Settings_Maintenance_Status_CheckingLinks"); VerifyLinksRequested?.Invoke(); }
    [RelayCommand] private void ForceCleanTitles() { ForceCleanStatus = L("Settings_Maintenance_Status_CleaningTitles"); ForceCleanTitlesRequested?.Invoke(); }
    [RelayCommand] private void MergeSimilarArtists() => MergeSimilarArtistsRequested?.Invoke();
    [RelayCommand] private void PreviewDuplicates() { DedupeStatus = L("Settings_Maintenance_Status_ScanningDuplicates"); RemoveDuplicatesRequested?.Invoke(true); }
    [RelayCommand] private void RemoveDuplicates() { DedupeStatus = L("Settings_Maintenance_Status_RemovingDuplicates"); RemoveDuplicatesRequested?.Invoke(false); }
    [RelayCommand] private void ReviewDuplicates() => ReviewDuplicatesRequested?.Invoke();
    public event Action? CompareBySoundRequested;
    [RelayCommand] private void CompareBySound() => CompareBySoundRequested?.Invoke();
    public event Action? SortArtistFoldersRequested;
    private string _artistFoldersStatus = "";
    public string ArtistFoldersStatus { get => _artistFoldersStatus; set { _artistFoldersStatus = value; OnPropertyChanged(); } }
    [RelayCommand] private void SortArtistFolders() { ArtistFoldersStatus = L("Settings_Maintenance_Status_ScanningFiles"); SortArtistFoldersRequested?.Invoke(); }
    /// <summary>Null means the preview was turned down; all zeros that there was nothing to move.</summary>
    public void ReportArtistFolders(ArtistFolderResult? result)
    {
        ArtistFoldersStatus = result switch
        {
            null => L("Settings_Maintenance_Folders_Cancelled"),
            { Moved: 0, Skipped: 0, Failed: 0 } => L("Settings_Maintenance_Folders_Nothing"),
            _ => string.Format(L("Settings_Maintenance_Folders_Done"), result.Moved, result.Skipped, result.Failed)
        };
        ToastService.Instance.Show(ArtistFoldersStatus, result is { Failed: > 0 } ? ToastType.Warning : ToastType.Info, scope: "maintenance");
    }
    [RelayCommand] private void PreviewSyncFiles() { SyncFilesStatus = L("Settings_Maintenance_Status_ScanningFiles"); SyncFilesRequested?.Invoke(true); }
    [RelayCommand] private void SyncFiles() { SyncFilesStatus = L("Settings_Maintenance_Status_SyncingFiles"); SyncFilesRequested?.Invoke(false); }
    [RelayCommand] private void RequestBackfillDurations() => BackfillDurationsRequested?.Invoke();
    public event Action<string>? BackupDatabaseRequested;
    [RelayCommand] private void RequestBackup(string path) => BackupDatabaseRequested?.Invoke(path);

    [RelayCommand] private void RestoreDatabase() => RestoreDatabaseRequested?.Invoke();   

    #region Reporters
    /// <summary>A task threw: replace its "Scanning…" text so the row does not look stuck.</summary>
    public void ReportMaintenanceFailed(string taskName, string message)
    {
        switch (taskName)
        {
            case "SweepOrphanedFiles": SweepStatus = message; break;
            case "VacuumDatabase": VacuumStatus = message; break;
            case "VerifyLinks": VerifyLinksStatus = message; break;
            case "CheckFiles": CheckFilesStatus = message; break;
            case "ForceCleanTitles": ForceCleanStatus = message; break;
            case "RemoveDuplicates": DedupeStatus = message; break;
            case "SyncFiles": SyncFilesStatus = message; break;
            case "SortArtistFolders": ArtistFoldersStatus = message; break;
            case "ClearThumbnails": ThumbnailStatus = message; break;
            case "RepairPaths" or "ReimportAssets" or "ForceMetaResync" or "RebuildFromFiles": RepairStatus = message; break;
        }
    }
    /// <summary>Shows the duplicate-removal result: a preview (groups, tracks that would go) for a dry run, otherwise how many were removed. Also toasts it.</summary>
    public void ReportDedupeComplete(int scanned, int groups, int removed, bool wasDryRun)
    {
        DedupeStatus = wasDryRun
            ? string.Format(L("Settings_Maintenance_Status_DedupePreview"), groups, removed, scanned)
            : string.Format(L("Settings_Maintenance_Status_DedupeComplete"), removed, groups);
        ToastService.Instance.Show(DedupeStatus, ToastType.Success, scope: "maintenance");
    }
    /// <summary>Builds the orphan-sweep message: auto-fixes and skips first, then the outcome (guard refused, cancelled, preview, done, partly failed). Warns when something was skipped or failed.</summary>
    public void ReportSweepComplete(OrphanSweepResult r, bool wasDryRun)
    {
        var strings = LocalizationService.Instance;
        // What NullWave fixed or skipped on its own comes first, so the user sees why the numbers look as they do.
        var notes = new List<string>();
        if (r.UsedFallback) notes.Add(strings["Settings_Maintenance_Sweep_Fallback"]);
        if (r.Relinked > 0) notes.Add(string.Format(strings["Settings_Maintenance_Sweep_AutoRelinked"], r.Relinked));
        if (r.SkippedFolders > 0) notes.Add(strings["Settings_Maintenance_Sweep_SkippedOldFolder"]);

        string outcome;
        if (r.GuardRefused) outcome = strings["Settings_Maintenance_Sweep_Guard"];
        else if (r.Cancelled) outcome = strings["Settings_Maintenance_Sweep_Cancelled"];
        else if (wasDryRun) outcome = string.Format(strings["Settings_Maintenance_Sweep_Preview"], r.Orphaned, r.Scanned);
        else if (r.Failed == 0) outcome = string.Format(strings["Settings_Maintenance_Sweep_Complete"], r.Moved);
        else outcome = string.Format(strings["Settings_Maintenance_Sweep_Failed"], r.Moved, r.Failed);

        notes.Add(outcome);
        SweepStatus = string.Join(" ", notes);
        var warn = r.GuardRefused || r.UsedFallback || r.SkippedFolders > 0 || r.Failed > 0;
        ToastService.Instance.Show(SweepStatus, warn ? ToastType.Warning : ToastType.Success, scope: "maintenance");
    }
    /// <summary>Shows how much the database shrank after compacting, or that it was already as small as it can be.</summary>
    public void ReportVacuumComplete(long beforeKB, long afterKB)
    {
        var saved = beforeKB - afterKB;
        VacuumStatus = saved > 0
            ? string.Format(L("Settings_Maintenance_Status_VacuumComplete"), beforeKB, afterKB, saved)
            : string.Format(L("Settings_Maintenance_Status_VacuumAlreadyOptimal"), afterKB);
        ToastService.Instance.Show(VacuumStatus, ToastType.Success, scope: "maintenance");
    }
    /// <summary>Toasts that the search index was rebuilt.</summary>
    public void ReportSearchIndexRebuildComplete()
    {
        ToastService.Instance.Show(L("Settings_Maintenance_Status_SearchIndexComplete"), ToastType.Success, scope: "maintenance");
    }
    /// <summary>Logs the real reason and toasts a generic failure message.</summary>
    public void ReportSearchIndexRebuildFailed(string reason)
    {
        Log.Error("[Settings] Search index rebuild failed: {Reason}", reason);
        ToastService.Instance.Show(L("Settings_Maintenance_Status_SearchIndexFailed"), ToastType.Error, scope: "maintenance");
    }
    /// <summary>Fills the library health line (score, totals, missing files, no cover/artist/length).</summary>
    public void ReportHealth(LibraryHealth h) =>
        HealthStatus = string.Format(L("Settings_Maintenance_Status_Health"), h.Score, h.Total, h.MissingFiles, h.NoCover, h.NoArtist, h.NoLength);
    /// <summary>Fills the tag coverage line under the health line.</summary>
    public void ReportTagCoverage(TagCoverage c) =>
        TagCoverageStatus = c.Total == 0 ? string.Empty : string.Format(L("Settings_Maintenance_Status_TagCoverage"),
            c.TaggedPercent, c.Tagged, c.Total, c.AverageTags.ToString("0.0", System.Globalization.CultureInfo.CurrentCulture), c.NoAlbum,
            c.TopTags.Count == 0 ? "-" : string.Join(", ", c.TopTags.Select(x => $"{x.Tag} ({x.Count})")));
    /// <summary>Shows "all files fine" or how many files are missing or changed on disk.</summary>
    public void ReportCheckFilesComplete(int checkedCount, int missing, int changed)
    {
        CheckFilesStatus = missing + changed == 0
            ? string.Format(L("Settings_Maintenance_Status_CheckFilesClean"), checkedCount)
            : string.Format(L("Settings_Maintenance_Status_CheckFilesProblems"), checkedCount, missing, changed);
    }
    /// <summary>Shows how many tracks were checked and how many have a mismatching link; warns if any.</summary>
    public void ReportVerifyLinksComplete(int checkedCount, int mismatchCount)
    {
        VerifyLinksStatus = mismatchCount == 0
            ? string.Format(L("Settings_Maintenance_Status_VerifyLinksClean"), checkedCount)
            : string.Format(L("Settings_Maintenance_Status_VerifyLinksMismatch"), checkedCount, mismatchCount);
        ToastService.Instance.Show(VerifyLinksStatus, mismatchCount > 0 ? ToastType.Warning : ToastType.Success, scope: "maintenance");
    }
    /// <summary>Shows how many titles were cleaned; a negative count means the user declined the cleanup.</summary>
    public void ReportForceCleanComplete(int cleaned)
    {
        ForceCleanStatus = cleaned < 0 ? L("Settings_Maintenance_Status_CleanupDeclined")
            : cleaned == 0 ? L("Settings_Maintenance_Status_NoTitlesToClean")
            : string.Format(L("Settings_Maintenance_Status_TitlesCleaned"), cleaned);
        ToastService.Instance.Show(ForceCleanStatus, ToastType.Success, scope: "maintenance");
    }
    /// <summary>Toasts how many duplicate artist groups were merged and how many tracks changed (or that none were found).</summary>
    public void ReportArtistMergeComplete(int groupsFound, int tracksUpdated)
    {
        var message = groupsFound == 0
            ? L("Settings_Maintenance_Status_NoDuplicateArtists")
            : string.Format(L("Settings_Maintenance_Status_ArtistsMerged"), groupsFound, tracksUpdated);
        ToastService.Instance.Show(message, ToastType.Info, scope: "maintenance");
    }
    /// <summary>Shows the tag/file-name sync result: a preview for a dry run, otherwise the counts including failures.</summary>
    public void ReportSyncFilesComplete(FileSyncReport r, bool wasDryRun)
    {
        SyncFilesStatus = wasDryRun
            ? string.Format(L("Settings_Maintenance_Status_SyncPreview"), r.Retagged, r.Renamed, r.Scanned)
            : string.Format(L("Settings_Maintenance_Status_SyncComplete"), r.Scanned, r.Retagged, r.Renamed, r.Failed);
        ToastService.Instance.Show(SyncFilesStatus, r.Failed > 0 ? ToastType.Warning : ToastType.Success, scope: "maintenance");
    }
    /// <summary>Shows how many cached thumbnails were cleared.</summary>
    public void ReportThumbnailsCleared(int count)
    {
        ThumbnailStatus = string.Format(L("Settings_Maintenance_Status_ThumbnailsCleared"), count);
        ToastService.Instance.Show(ThumbnailStatus, ToastType.Success, scope: "maintenance");
    }
    /// <summary>Toasts how many tracks got a duration filled in.</summary>
    public void ReportBackfillDurationsComplete(int updated)
    {
        ToastService.Instance.Show(string.Format(L("Settings_Maintenance_Status_DurationsUpdated"), updated), ToastType.Success, scope: "maintenance");
    }
    /// <summary>Shows the path repair result: all valid, or how many were missing, cleared and relinked.</summary>
    public void ReportRepairPathsComplete(int total, int missing, int cleared, int relinked)
    {
        if (missing == 0)
        {
            RepairStatus = string.Format(L("Settings_Maintenance_Status_PathsValid"), total);
        }
        else
        {
            RepairStatus = string.Format(L("Settings_Maintenance_Status_PathsMissing"), missing, cleared, relinked);
        }
        ToastService.Instance.Show(RepairStatus, missing == 0 ? ToastType.Success : ToastType.Warning, scope: "maintenance");
    }
    /// <summary>Shows how many tracks a rebuild from files added and relinked (and skipped).</summary>
    public void ReportRebuildComplete(RebuildResult r)
    {
        RepairStatus = r.Added + r.Relinked == 0
            ? L("Settings_Maintenance_Status_RebuildNothing")
            : string.Format(L("Settings_Maintenance_Status_RebuildDone"), r.Added, r.Relinked, r.Skipped);
        ToastService.Instance.Show(RepairStatus, r.Added + r.Relinked > 0 ? ToastType.Success : ToastType.Info, scope: "maintenance");
    }
    /// <summary>Shows how many tracks were relinked by re-importing assets, or that nothing matched.</summary>
    public void ReportReimportComplete(int relinked)
    {
        RepairStatus = relinked == 0
            ? L("Settings_Maintenance_Status_NoReimportMatches")
            : string.Format(L("Settings_Maintenance_Status_ReimportComplete"), relinked);
        ToastService.Instance.Show(RepairStatus, relinked > 0 ? ToastType.Success : ToastType.Info, scope: "maintenance");
    }
    /// <summary>Shows how many tracks had their tags cleared so they re-sync from the files.</summary>
    public void ReportMetaResyncComplete(int cleared)
    {
        RepairStatus = string.Format(L("Settings_Maintenance_Status_ResyncComplete"), cleared);
        ToastService.Instance.Show(RepairStatus, ToastType.Success, scope: "maintenance");
    }
    /// <summary>Shows a failed repair operation with its reason as an error.</summary>
    public void ReportRepairFailed(string operation, string reason)
    {
        RepairStatus = string.Format(L("Settings_Maintenance_Status_OperationFailed"), operation, reason);
        ToastService.Instance.Show(RepairStatus, ToastType.Error, scope: "maintenance");
    }

    /// <summary>Toasts that the backup file was written.</summary>
    public void ReportBackupComplete(string fileName)
    {
        ToastService.Instance.Show(string.Format(L("Settings_Maintenance_Status_BackupComplete"), fileName), ToastType.Success, scope: "maintenance");
    }
    /// <summary>Toasts that the backup failed, with the reason.</summary>
    public void ReportBackupFailed(string reason)
    {
        ToastService.Instance.Show(string.Format(L("Settings_Maintenance_Status_BackupFailed"), reason), ToastType.Error, scope: "maintenance");
    }
    #endregion
}