using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Threading;
using NullWave.Helpers.Logging;
using NullWave.Models;
using NullWave.Services;
using NullWave.Helpers;
using Serilog;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private void WireMaintenanceEvents()
    {
        Settings.SweepOrphanedFilesRequested += dryRun => RunMaintenanceTask("SweepOrphanedFiles", dryRun, async () =>
        {
            var configuredDirectory = _prefsService.Current.DownloadDirectory;
            var result = dryRun
                ? await OrphanSweepCoordinator.PreviewAsync(_library, configuredDirectory, NullWavePaths.DownloadsDir)
                : await OrphanSweepCoordinator.SweepAsync(
                    _library,
                    configuredDirectory,
                    NullWavePaths.DownloadsDir,
                    ConfirmOrphanSweepAsync);
            return () => { if (result.Relinked > 0) Library.Refresh(); Settings.ReportSweepComplete(result, dryRun); };
        });

        Settings.VacuumDatabaseRequested += () => RunMaintenanceTask("VacuumDatabase", false, async () =>
        {
            var (before, after) = await Task.Run(() => _library.VacuumDatabase());
            return () => Settings.ReportVacuumComplete(before, after);
        });

        Settings.RebuildSearchIndexRequested += () => RunMaintenanceTask("RebuildSearchIndex", false, async () =>
        {
            try
            {
                await Task.Run(_library.RebuildFtsIndex);
                return () => Settings.ReportSearchIndexRebuildComplete();
            }
            catch (Exception ex)
            {
                return () => Settings.ReportSearchIndexRebuildFailed(ex.Message);
            }
        });

        Settings.HealthScoreRequested += async () =>
        {
            var tracks = _library.GetAll().ToList();
            var health = await Task.Run(() => LibraryHealth.Compute(tracks, File.Exists));
            Settings.ReportHealth(health);
            Settings.ReportTagCoverage(TagCoverage.Compute(tracks)); // on the UI thread, where tag lists are edited
        };

        Settings.ReadFileTagsRequested += () => RunMaintenanceTask("ReadFileTags", false, async ct =>
        {
            var untagged = _library.GetAll().Where(t => t.IsMusic && t.Tags.Count == 0).ToList();
            var found = await Task.Run(() => untagged.TakeWhile(_ => !ct.IsCancellationRequested)
                .Where(t => File.Exists(t.FilePath)).Select(t => (t, _metadata.FetchTags(t.FilePath!))).ToList(), ct);
            return () =>
            {
                var changed = _library.SetMissingTags(found);
                Settings.ReportTagCoverage(TagCoverage.Compute(_library.GetAll()));
                Library.Refresh();
                ToastService.Instance.Show(string.Format(LocalizationService.Instance["Settings_Maintenance_ReadTags_Done"], changed), ToastType.Info, scope: "maintenance");
            };
        });

        Settings.CheckFilesRequested += () => RunMaintenanceTask("CheckFiles", false, async ct =>
        {
            var report = await Task.Run(() => _library.CheckFileIntegrity(ct), ct);
            _prefsService.Update(p => p.LastIntegrityCheckUtc = DateTime.UtcNow);
            return () =>
            {
                Settings.ReportCheckFilesComplete(report.Checked, report.Missing.Count, report.Changed.Count);
                OfferRedownload(report);
            };
        });
        ScheduleWeeklyIntegrityCheck();
        Settings.InboxFolderPicked += () => _inbox?.ScanNow();
        _inbox = new InboxWatcher(_library, _prefsService, r => Dispatcher.UIThread.Post(() =>
            ToastService.Instance.Show(string.Format(LocalizationService.Instance["Toast_Inbox_Added"], r.Added + r.Relinked), ToastType.Success, scope: "inbox")));

        Settings.VerifyLinksRequested += () => RunMaintenanceTask("VerifyLinks", false, async () =>
        {
            var (checkedCount, mismatches) = await Task.Run(() => _library.VerifyLinks());
            return () => Settings.ReportVerifyLinksComplete(checkedCount, mismatches.Count);
        });

        Settings.RemoveDuplicatesRequested += dryRun => RunMaintenanceTask("RemoveDuplicates", dryRun, async () =>
        {
            var (scanned, groups, removed) = await Task.Run(() => _library.RemoveDuplicates(dryRun));
            return () => { Settings.ReportDedupeComplete(scanned, groups, removed, dryRun); Library.Refresh(); };
        });

        Settings.ReviewDuplicatesRequested += async () =>
        {
            var groups = await Task.Run(() => _library.FindDuplicateGroups());
            await ReviewDuplicateGroupsAsync(groups, startSkipped: false);
        };

        Settings.CompareBySoundRequested += () => RunMaintenanceTask("CompareSound", false, async ct =>
        {
            var tracks = _library.GetAll();
            var (groups, read) = await SoundMatcher.FindGroupsAsync(tracks, ct);
            return () =>
            {
                if (read == 0 && tracks.Any(t => !string.IsNullOrEmpty(t.FilePath)))
                    ToastService.Instance.Show(LocalizationService.Instance["Dup_Sound_NoFfmpeg"], ToastType.Warning, 10000);
                else _ = ReviewDuplicateGroupsAsync(groups, startSkipped: true);
            };
        });

        Settings.CountMusicVideosRequested += async () =>
        {
            var strings = LocalizationService.Instance;
            if (_metadataLookup.LengthSource == null) { ToastService.Instance.Show(strings["Version_NoSource"], ToastType.Warning, scope: "maintenance"); return; }
            var songs = _library.GetAll().Where(t => VersionPicker.CanCheck(t) && TrackEditService.CanEdit(t)).ToList();
            if (!await DialogService.Instance.ShowDialogAsync<bool>(new Views.ConfirmDialog(strings["Version_Count_Title"],
                string.Format(strings["Version_Count_Ask"], songs.Count, Math.Max(1, (int)Math.Ceiling(songs.Count / 120.0)))))) return;
            RunMaintenanceTask("MusicVideos", false, async ct =>
            {
                var progress = new Progress<int>(n => Settings.ReportMusicVideos($"{n} / {songs.Count}"));
                var (videos, unknown) = await VersionPicker.CountAsync(songs, _metadataLookup.AskLengthAsync, t => Task.Delay(500, t), progress, ct);
                return () => Settings.ReportMusicVideos(string.Format(strings["Version_Count_Result"], videos, unknown));
            });
        };

        Settings.ForceCleanTitlesRequested += () => RunMaintenanceTask("ForceCleanTitles", false, async () =>
        {
            var plan = await Task.Run(() => _library.PlanTitleCleanup());
            // Nothing to show means nothing to confirm; the tracks are still marked as checked.
            var approved = plan.Changes.Count == 0 || await ConfirmTitleCleanupAsync(plan);
            var cleaned = approved ? await Task.Run(() => _library.ApplyTitleCleanup(plan)) : -1;
            return () => { Settings.ReportForceCleanComplete(cleaned); Library.Refresh(); };
        });

        Settings.MergeSimilarArtistsRequested += () => RunMaintenanceTask("MergeSimilarArtists", false, async () =>
        {
            var groups = await Task.Run(() => _library.FindSimilarArtistGroups());
            int merged = 0;
            foreach (var group in groups) merged += _library.MergeArtistGroup(group);
            return () => { Settings.ReportArtistMergeComplete(groups.Count, merged); Library.Refresh(); };
        });

        Settings.ClearThumbnailsRequested += () => RunMaintenanceTask("ClearThumbnails", false, async ct =>
        {
            int cleared = await Task.Run(() => { var count = _library.GetAll().Count(t => !string.IsNullOrEmpty(t.AlbumArtPath)); _library.ClearAllArt(); return count; });
            _library.RebackfillThumbnails(ct);
            ct.ThrowIfCancellationRequested();
            await Task.Delay(500);
            _enrichment.BackfillAsync(manual: true);
            await Task.Delay(1500);
            return () => { Settings.ReportThumbnailsCleared(cleared); Library.Refresh(); };
        });

        Settings.RefetchYouTubeThumbsRequested += () => RunMaintenanceTask("RefetchYouTubeThumbs", false, async ct =>
        {
            var count = await Task.Run(() => { var n = _library.RefetchYouTubeThumbnails(); _library.RebackfillThumbnails(ct); return n; });
            ct.ThrowIfCancellationRequested();
            return () => Settings.ReportYouTubeThumbsRefetched(count);
        });

        Settings.RepairPathsRequested += () => RunMaintenanceTask("RepairPaths", false, async () =>
        {
            // 1. Auto-relink them using the [nw-id-videoId] suffix FIRST!
            var relinked = await Task.Run(() => _library.RelinkMissingFiles());
            
            // 2. Clear remaining dead paths
            var (total, missing, removed) = await Task.Run(() => _library.RepairPaths(removeDeadEntries: true));

            return () => { Library.Refresh(); Settings.ReportRepairPathsComplete(total, missing, removed, relinked); };
        });

        Settings.RebuildFromFilesRequested += () => RunMaintenanceTask("RebuildFromFiles", false, async ct =>
        {
            var result = await Task.Run(() => _library.RebuildFromFiles(ct), ct);
            return () => { Library.Refresh(); Settings.ReportRebuildComplete(result); };
        });

        Settings.ReimportAssetsRequested += () => RunMaintenanceTask("ReimportAssets", false, async () =>
        {
            var dir = NullWavePaths.ResolveDownloadsDir(_prefsService.Current.DownloadDirectory);
            var relinked = await Task.Run(() => _library.ReimportAssets(dir));
            return () => { Library.Refresh(); Settings.ReportReimportComplete(relinked); };
        });

        Settings.ForceMetaResyncRequested += () => RunMaintenanceTask("ForceMetaResync", false, async () =>
        {
            int songs = await Task.Run(_enrichment.ResyncTags);
            return () => Settings.ReportMetaResync(songs);
        });

        Settings.SyncFilesRequested += dryRun => RunMaintenanceTask("SyncFiles", dryRun, async () =>
        {
            string? playing = null;
            await Dispatcher.UIThread.InvokeAsync(() => playing = Player.CurrentTrack?.FilePath);
            var r = _library.SyncLocalFilesWithLibrary(dryRun, playing);
            return () => { Settings.ReportSyncFilesComplete(r, dryRun); Library.Refresh(); };
        });

        Settings.SortArtistFoldersRequested += () => RunMaintenanceTask("SortArtistFolders", false, async ct =>
        {
            var plan = await Task.Run(() => _library.PlanArtistFolders(), ct);
            if (plan.Count == 0) return () => Settings.ReportArtistFolders(new ArtistFolderResult(0, 0, 0));
            if (!await ConfirmArtistFoldersAsync(plan)) return () => Settings.ReportArtistFolders(null);
            var result = await SortAsync(plan, ct); // what is playing is read now, not when the preview was made
            return () => { Library.Refresh(); Settings.ReportArtistFolders(result); };
        });
        WireArtistFoldersForNewDownloads();

        Settings.BackfillDurationsRequested += () => RunMaintenanceTask("BackfillDurations", false, async () =>
        {
            int updated = await Task.Run(() => _library.BackfillDurations());
            return () => Settings.ReportBackfillDurationsComplete(updated);
        });

        Settings.RestoreDatabaseRequested += () => RunMaintenanceTask("RestoreDatabase", false, async () =>
        {
            string? selectedFile = null;
            await Dispatcher.UIThread.InvokeAsync(async () =>
            {
                if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop && desktop.MainWindow != null)
                {
                    var files = await desktop.MainWindow.StorageProvider.OpenFilesAsync(new Avalonia.Platform.Storage.FilePickerOpenOptions
                    {
                        Title = LocalizationService.Instance["Settings_Maintenance_Restore_Picker_Title"],
                        AllowMultiple = false,
                        FileTypeFilter = new[] { new Avalonia.Platform.Storage.FilePickerFileType(LocalizationService.Instance["Settings_Maintenance_Restore_FileType"]) { Patterns = new[] { "*.db", "*" + EncryptedBackup.Extension } } }
                    });
                    if (files.Count > 0) selectedFile = files[0].Path.LocalPath;
                }
            });

            if (string.IsNullOrEmpty(selectedFile)) return () => ToastService.Instance.Show(LocalizationService.Instance["Settings_Maintenance_Status_RestoreCancelled"], ToastType.Info);

            string targetPath = NullWavePaths.DatabasePath;
            string tempPath = targetPath + ".restoring";
            RestoreCheck check;
            if (selectedFile.EndsWith(EncryptedBackup.Extension, StringComparison.OrdinalIgnoreCase))
            {
                // Asked here, not read from the Backup boxes: what is left in them may belong to another file.
                var password = await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow: { } main }) return null;
                    var dialog = new Views.ConfirmDialog(LocalizationService.Instance["Settings_Maintenance_Restore_Picker_Title"],
                        string.Format(LocalizationService.Instance["Settings_Maintenance_Restore_PasswordPrompt"], Path.GetFileName(selectedFile))).AskPassword();
                    return await dialog.ShowDialog<bool>(main) ? dialog.Password : null;
                });
                if (password == null) return () => ToastService.Instance.Show(LocalizationService.Instance["Settings_Maintenance_Status_RestoreCancelled"], ToastType.Info);
                var folder = Path.Combine(NullWavePaths.DataDir, "restore-" + Guid.NewGuid().ToString("N"));
                try
                {
                    var opened = await Task.Run(() => EncryptedBackup.Open(selectedFile, password, folder));
                    if (opened == null)
                        return () => ToastService.Instance.Show(LocalizationService.Instance["Settings_Maintenance_Status_RestoreBadPassword"], ToastType.Error, 10000, scope: "maintenance");
                    check = DatabaseService.StageRestore(opened, tempPath);
                }
                finally { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); }
            }
            else check = DatabaseService.StageRestore(selectedFile, tempPath);
            if (check != RestoreCheck.Ready)
            {
                var key = check == RestoreCheck.Damaged ? "Settings_Maintenance_Status_RestoreDamaged" : "Settings_Maintenance_Status_RestoreNewer";
                return () => ToastService.Instance.Show(LocalizationService.Instance[key], ToastType.Error, 10000, scope: "maintenance");
            }
            return () => ToastService.Instance.Show(LocalizationService.Instance["Settings_Maintenance_Status_RestoreStaged"], ToastType.Success, 10000, scope: "maintenance");
        });

        Settings.BackupDatabaseRequested += path => RunMaintenanceTask("BackupDatabase", false, async () =>
        {
            var password = Settings.BackupPassword;
            await Task.Run(() =>
            {
                if (!path.EndsWith(EncryptedBackup.Extension, StringComparison.OrdinalIgnoreCase))
                {
                    _library.BackupDatabase(path);
                    return;
                }
                // The plain copy stays inside the data folder and only until it is encrypted.
                var folder = Directory.CreateDirectory(Path.Combine(NullWavePaths.DataDir, "backup-" + Guid.NewGuid().ToString("N"))).FullName;
                try
                {
                    var plain = Path.Combine(folder, "library.db");
                    _library.BackupDatabase(plain);
                    EncryptedBackup.Create(plain, path, password);
                }
                finally { Directory.Delete(folder, recursive: true); }
            });
            return () => Settings.ReportBackupComplete(Path.GetFileName(path));
        });
    }

    /// <summary>Once a week, a minute after start, quietly: a toast only appears when something is wrong.</summary>
    private void ScheduleWeeklyIntegrityCheck()
    {
        _ = Task.Run(async () =>
        {
            await Task.Delay(TimeSpan.FromSeconds(60));
            var p = _prefsService.Current;
            if (!p.WeeklyIntegrityCheck || UtcTime.IsRecent(p.LastIntegrityCheckUtc, TimeSpan.FromDays(7))) return;
            try
            {
                var report = _library.CheckFileIntegrity();
                _prefsService.Update(x => x.LastIntegrityCheckUtc = DateTime.UtcNow);
                if (report.HasProblems) Dispatcher.UIThread.Post(() => { Settings.ReportCheckFilesComplete(report.Checked, report.Missing.Count, report.Changed.Count); OfferRedownload(report); });
            }
            catch (Exception ex) { Serilog.Log.Warning(ex, "[Integrity] weekly check failed"); }
        });
    }

    private void OfferRedownload(IntegrityReport report)
    {
        if (!report.HasProblems) return;
        var loc = LocalizationService.Instance;
        var again = report.Missing.Where(IntegrityReport.CanRedownload).ToList();
        ToastService.Instance.Show(string.Format(loc["Toast_Integrity_Problems"], report.Missing.Count, report.Changed.Count),
            ToastType.Warning, durationMs: 12000, scope: "integrity",
            actionText: again.Count > 0 ? loc["Toast_Integrity_Redownload"] : null,
            actionCallback: again.Count == 0 ? null : () =>
            {
                ToastService.Instance.Show(string.Format(loc["Toast_Integrity_Redownloading"], again.Count), ToastType.Info, scope: "integrity");
                foreach (var t in again)
                    _ = Task.Run(() => _downloadService.DownloadAsync(t.Id.ToString(), t.Url!, Settings.AudioFormat, Settings.AudioQuality, title: t.Title, artist: t.Artist));
            });
    }

    private async Task ReviewDuplicateGroupsAsync(System.Collections.Generic.List<System.Collections.Generic.List<Track>> groups, bool startSkipped)
    {
        if (groups.Count == 0) { ToastService.Instance.Show(LocalizationService.Instance["Dup_None"], ToastType.Info); return; }
        var vm = new ViewModels.Dialogs.DuplicateResolverViewModel(_library, groups, startSkipped);
        var dialog = new Views.Dialogs.DuplicateResolverDialog { DataContext = vm };
        vm.CloseRequested += () => dialog.Close();
        await DialogService.Instance.ShowDialogAsync(dialog);
        if (vm.Removed > 0) { Library.Refresh(); }
    }

    /// <summary>
    /// Different tasks run side by side (the database serializes its own writes); the same task never
    /// runs twice at once. The task is always released, success or failure, so one crash can no longer
    /// lock every Maintenance button until restart.
    /// </summary>
    private void RunMaintenanceTask(string taskName, bool dryRun, Func<Task<Action>> taskFactory)
        => RunMaintenanceTask(taskName, dryRun, _ => taskFactory(), cancellable: false);

    /// <summary>Cancellable form: the live toast gets a Cancel button that trips the token.</summary>
    private void RunMaintenanceTask(string taskName, bool dryRun, Func<CancellationToken, Task<Action>> taskFactory, bool cancellable = true)
    {
        string taskLabel = LocalizationService.Instance[$"Settings_Maintenance_Task_{taskName}"];
        lock (_runningMaintenance)
        {
            if (!_runningMaintenance.Add(taskName))
            {
                ToastService.Instance.Show(
                    string.Format(LocalizationService.Instance["Settings_Maintenance_Task_AlreadyRunning"], taskLabel),
                    ToastType.Info, scope: "maintenance");
                return;
            }
        }

        _ = Task.Run(async () =>
        {
            LiveNotification? activity = null;
            using var cts = new CancellationTokenSource();
            string activityLabel = string.Format(
                LocalizationService.Instance[dryRun ? "Settings_Maintenance_Task_Previewing" : "Settings_Maintenance_Task_Running"],
                taskLabel);
            
            await Dispatcher.UIThread.InvokeAsync(() =>
                activity = ToastService.Instance.StartLiveActivity(
                    activityLabel,
                    LocalizationService.Instance["Settings_Maintenance_Task_Processing"],
                    isIndeterminate: true,
                    scope: "maintenance"));

            if (cancellable && activity != null)
            {
                var live = activity;
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    live.ActionButtonText = LocalizationService.Instance["Common_Cancel"];
                    live.ActionCommand = new RelayCommand(() =>
                    {
                        try { cts.Cancel(); } catch (ObjectDisposedException) { } // task already finished
                        live.ShowActionButton = false;
                        live.Message = LocalizationService.Instance["Settings_Maintenance_Task_Cancelling"];
                    });
                    live.ShowActionButton = true;
                });
            }

            try
            {
                var uiCallback = await taskFactory(cts.Token);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    uiCallback();
                    // A result toast takes the place of the "running" one; a task that shows none must not leave it running.
                    if (activity is { IsLiveActivity: true, IsCompleted: false }) ToastService.Instance.Dismiss(activity);
                });
            }
            catch (OperationCanceledException) when (cts.IsCancellationRequested)
            {
                var cancelled = string.Format(LocalizationService.Instance["Settings_Maintenance_Task_Cancelled"], taskLabel);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    ToastService.Instance.CompleteLiveActivity(activity, cancelled, finalType: ToastType.Info);
                    Settings.ReportMaintenanceFailed(taskName, cancelled);
                    Library.Refresh();
                });
            }
            catch (Exception ex)
            {
                NullActionLogger.Error(nameof(MainViewModel), ex, $"{taskName} failed");
                var failed = string.Format(LocalizationService.Instance["Settings_Maintenance_Task_Failed"], taskLabel);
                await Dispatcher.UIThread.InvokeAsync(() =>
                {
                    ToastService.Instance.CompleteLiveActivity(activity, failed, finalType: ToastType.Error);
                    Settings.ReportMaintenanceFailed(taskName, failed);
                });
            }
            finally
            {
                lock (_runningMaintenance) _runningMaintenance.Remove(taskName);
            }
        });
    }

    /// <summary>"Identify by sound" is offered once NullWave has its AcoustID application key and the user saved their own.</summary>
    public bool CanIdentifySongs => SongIdentifier.AppKey.Length > 0 && !string.IsNullOrEmpty(_keyStore.GetKey(SongIdentifier.KeyName));

    /// <summary>Asks AcoustID what these songs are, shows the names it gave and saves the ones the user leaves ticked.</summary>
    public void IdentifySongs(System.Collections.Generic.IReadOnlyList<Track> tracks) => RunMaintenanceTask("Identify", false, async ct =>
    {
        var strings = LocalizationService.Instance;
        using var http = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        var songs = tracks.Where(SongIdentifier.CanIdentify).ToList();
        var (found, result) = await new SongIdentifier(http, SongIdentifier.AppKey, _keyStore.GetKey(SongIdentifier.KeyName) ?? "").FindAsync(songs, ct);
        if (result != IdentifyResult.Done)
            await Dispatcher.UIThread.InvokeAsync(() => ToastService.Instance.Show(strings[$"Identify_{result}"], ToastType.Warning, 10000));
        if (found.Count == 0)
            return () => { if (result == IdentifyResult.Done) ToastService.Instance.Show(strings["Identify_None"], ToastType.Info); };

        Views.ConfirmDialog? dialog = null;
        var yes = await DialogService.Instance.ShowDialogAsync<bool>(() =>
        {
            dialog = new Views.ConfirmDialog(strings["Identify_Title"], string.Format(strings["Identify_Review"], found.Count, songs.Count)).Safe();
            dialog.Width = 520;
            foreach (var (track, match) in found) dialog.AddOption($"{track.Artist} - {track.Title}\n→ {match.Artist} - {match.Title}", true);
            return dialog;
        });
        if (!yes) return () => { };
        var accepted = await Dispatcher.UIThread.InvokeAsync(() => found.Where((_, i) => dialog!.IsOptionChecked(i)).ToList());
        var saved = await Task.Run(() => _library.ApplyIdentified(accepted));
        return () => { Library.Refresh(); ToastService.Instance.Show(string.Format(strings["Identify_Saved"], saved), ToastType.Success); };
    });

    private async Task<bool> ConfirmTitleCleanupAsync(LibraryService.TitleCleanupPlan plan)
    {
        var strings = LocalizationService.Instance;
        const int shown = 12;
        var lines = plan.Changes.Take(shown).Select(c => $"{c.Before}\n   → {c.After}").ToList();
        if (plan.Changes.Count > shown) lines.Add(string.Format(strings["Settings_Maintenance_Cleanup_More"], plan.Changes.Count - shown));
        var message = string.Format(strings["Settings_Maintenance_Cleanup_Confirm"], plan.Changes.Count, Math.Min(shown, plan.Changes.Count), string.Join("\n", lines));
        return await DialogService.Instance.ShowDialogAsync<bool>(
            () => new Views.ConfirmDialog(strings["Settings_Maintenance_Cleanup_Confirm_Title"], message));
    }

    private async Task<ArtistFolderResult> SortAsync(System.Collections.Generic.List<ArtistFolderMove> plan, CancellationToken ct = default)
    {
        string? playing = null;
        // A stopped player keeps its last song but no longer holds the file.
        await Dispatcher.UIThread.InvokeAsync(() => playing = Player.State == PlaybackState.Stopped ? null : Player.CurrentTrack?.FilePath);
        return await Task.Run(() => _library.ApplyArtistFolders(plan, playing, ct), ct);
    }

    // shortcut: the list of new downloads is kept in memory only; what is still waiting when NullWave closes is sorted
    // by the button in Maintenance.
    private void WireArtistFoldersForNewDownloads()
    {
        var waiting = new System.Collections.Concurrent.ConcurrentDictionary<Guid, byte>();
        // Only what arrives while the switch is on: turning it on later must not move songs without the preview.
        _downloadService.DownloadCompleted += (id, _, _) =>
        {
            if (_prefsService.Current.SortDownloadsByArtist && Guid.TryParse(id, out var g)) waiting[g] = 0;
        };
        var scheduled = 0;
        void SortSoon() => _ = Task.Run(async () =>
        {
            if (waiting.IsEmpty || !_prefsService.Current.SortDownloadsByArtist || Interlocked.Exchange(ref scheduled, 1) == 1) return;
            try
            {
                // The tags, cover and name of the last song are still being written when the queue turns idle.
                await Task.Delay(TimeSpan.FromSeconds(15));
                if (_downloadService.IsBusy || !_prefsService.Current.SortDownloadsByArtist) return;
                var ids = waiting.Keys.ToArray();
                var plan = _library.PlanArtistFolders(ids);
                var result = await SortAsync(plan);
                var left = plan.Where(m => File.Exists(m.From)).Select(m => m.Track.Id).ToHashSet();
                foreach (var id in ids.Where(i => !left.Contains(i))) waiting.TryRemove(id, out _);
                if (result.Moved > 0) Dispatcher.UIThread.Post(() => Library.Refresh());
            }
            catch (Exception ex) { Log.Warning(ex, "[Library] Sorting new downloads into artist folders failed"); }
            finally { Interlocked.Exchange(ref scheduled, 0); }
        });
        _downloadService.BecameIdle += SortSoon;
        // A single new song plays as soon as it arrives, so it can only move once the player has gone on or stopped.
        Player.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is nameof(Player.CurrentTrack) or nameof(Player.State)) SortSoon();
        };
    }

    private async Task<bool> ConfirmArtistFoldersAsync(System.Collections.Generic.List<ArtistFolderMove> plan)
    {
        var strings = LocalizationService.Instance;
        const int shown = 12;
        var lines = plan.Take(shown).Select(m => $"{m.Track.Title}\n   → {Path.GetFileName(Path.GetDirectoryName(m.To))}").ToList();
        if (plan.Count > shown) lines.Add(string.Format(strings["Settings_Maintenance_Cleanup_More"], plan.Count - shown));
        var message = string.Format(strings["Settings_Maintenance_Folders_Confirm"], plan.Count, string.Join("\n", lines));
        return await DialogService.Instance.ShowDialogAsync<bool>(
            () => new Views.ConfirmDialog(strings["Settings_Maintenance_Folders_Confirm_Title"], message));
    }

    private async Task<bool> ConfirmOrphanSweepAsync(int scanned, int orphaned)
    {
        var strings = LocalizationService.Instance;
        var message = string.Format(strings["Settings_Maintenance_Sweep_Confirm"], orphaned, scanned);
        // Runs inside RunMaintenanceTask's Task.Run, so the dialog is built on the UI thread.
        return await DialogService.Instance.ShowDialogAsync<bool>(
            () => new Views.ConfirmDialog(strings["Settings_Maintenance_Sweep_Confirm_Title"], message, holdToConfirm: true));
    }
}