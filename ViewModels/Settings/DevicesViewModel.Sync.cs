using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.P2P;
using NullWave.Services.Sync;
using Serilog;

namespace NullWave.ViewModels.Settings;

/// <summary>How a sync ended. <see cref="Waiting"/>: the preview has to be accepted first.</summary>
public sealed record SyncOutcome(string Status, SyncResult? Result = null, SyncSnapshot? Waiting = null);

// Library sync with own devices (docs/guides/14-library-sync.md): the button, and running by itself.
public partial class DevicesViewModel
{
    private static readonly TimeSpan LookEvery = TimeSpan.FromMinutes(1);

    private readonly HashSet<string> _syncing = [];
    private readonly HashSet<string> _again = [];      // asked for while it was running
    private readonly HashSet<string> _wereOnline = [];
    private DispatcherTimer? _look;
    private SyncService? _sync;

    /// <summary>Set by MainViewModel; makes the sync for this library from this device's key hash.</summary>
    public Func<string, SyncService>? SyncFactory { get; set; }

    /// <summary>Opens the sync window of a device. Set by MainViewModel.</summary>
    public Action<PairedDevice>? OpenSync { get; set; }

    public bool ShowSync => ShowLinks && DevMode.ShowFutureFeatures && SyncFactory != null;

    public SyncService? Sync => !ShowSync ? null : _sync ??= SyncFactory!(Identity.PublicKeyHash);

    /// <summary>Makes the sync at the start when it is on: songs joined before it exists would look deleted to the other device.</summary>
    public void StartSyncNotes()
    {
        // Not with a locked keyring: under another key the sync takes the library for another one and starts over.
        if (_prefs.Current.PairedDevices.Any(d => d.IsMine && d.Sync != SyncKinds.None) && !Identity.IsKeyUnreadable) _ = Sync;
    }

    private void StartSync(PeerNode node)
    {
        if (!ShowSync) return;
        node.SyncWanted += key => Dispatcher.UIThread.Post(() => _ = SyncByItselfAsync(key));
        // Changes made here: a look once a minute, and only while a device is there to hear of them.
        _look = new DispatcherTimer(LookEvery, DispatcherPriority.Background, (_, _) =>
        {
            if (SyncTargets().Count > 0 && TryScan()) TellAll();
        });
        _look.Start();
    }

    private bool TryScan()
    {
        try { return Sync?.Scan() == true; }
        catch (Exception ex) { Log.Warning(ex, "[Sync] The library could not be compared"); return false; }
    }

    private List<PairedDevice> SyncTargets() => _node is not { } node || !ShowSync ? []
        : _prefs.Current.PairedDevices.Where(d => d.IsMine && d.Sync != SyncKinds.None && node.Can(d.KeyHash, PeerProtocol.CanSync)).ToList();

    private void SyncNewlyOnline()
    {
        if (!ShowSync) return;
        var targets = SyncTargets().Select(d => d.KeyHash).ToHashSet();
        _wereOnline.IntersectWith(targets);
        foreach (var key in targets)
            if (_wereOnline.Add(key)) _ = SyncByItselfAsync(key);
    }

    private void TellAll()
    {
        foreach (var device in SyncTargets()) _ = TellAsync(device.KeyHash);

        async Task TellAsync(string key)
        {
            try { await Node.TellSyncAsync(key); }
            catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException) { } // it asks when it is back
        }
    }

    private async Task SyncByItselfAsync(string keyHash)
    {
        if (Sync is not { } sync || Find(keyHash) is not { IsMine: true, SyncByItself: true } device || !sync.IsAccepted(keyHash)) return;
        if (_syncing.Contains(keyHash)) { _again.Add(keyHash); return; }
        var outcome = await SyncNowAsync(keyHash, byHand: false);
        if (outcome.Result?.NewQuestions > 0)
            ToastService.Instance.Show(L("Sync_Toast_Questions", device.Name, outcome.Result.NewQuestions), ToastType.Info, 10000,
                actionText: L("Share_Look"), actionCallback: () => OpenSync?.Invoke(device), scope: "sync-" + keyHash);
    }

    private PairedDevice? Find(string keyHash) => _prefs.Current.PairedDevices.FirstOrDefault(d => d.KeyHash == keyHash);

    /// <summary>Takes over what the other device has, or shows what it would do when the preview was not accepted yet. Never throws.</summary>
    public async Task<SyncOutcome> SyncNowAsync(string keyHash, bool byHand = true)
    {
        if (Sync is not { } sync || Find(keyHash) is not { } device) return new SyncOutcome("");
        if (sync.IsPartlyRead) return new SyncOutcome(L("Library_PartlyRead"));
        if (device.Sync == SyncKinds.None) return new SyncOutcome(L("Sync_NothingTicked"));
        if (_node?.Can(keyHash, PeerProtocol.CanSync) != true) return new SyncOutcome(L(_node?.IsOnline(keyHash) == true ? "Sync_NoSync" : "Sync_Offline", device.Name));
        if (!_syncing.Add(keyHash)) return new SyncOutcome(L("Sync_Running"));
        try
        {
            if (await Node.FetchSyncAsync(keyHash) is not { } data) return new SyncOutcome(L("Sync_OffThere", device.Name));
            var theirs = await Task.Run(() => SyncSnapshot.Decode(data));
            if (!sync.IsAccepted(keyHash)) return new SyncOutcome(L("Sync_Preview"), sync.Preview(keyHash, theirs), theirs);
            return Take(sync, keyHash, theirs, byHand);
        }
        catch (Exception ex) when (ex is IOException or TimeoutException or OperationCanceledException or InvalidDataException)
        {
            Log.Information("[Sync] Stopped: {Error}", ex.GetType().Name);
            return new SyncOutcome(L("Sync_Cut", device.Name));
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Sync] Failed, nothing was changed");
            return new SyncOutcome(L("Sync_Failed"));
        }
        finally
        {
            _syncing.Remove(keyHash);
            if (_again.Remove(keyHash)) Dispatcher.UIThread.Post(() => _ = SyncByItselfAsync(keyHash));
        }
    }

    private SyncOutcome Take(SyncService sync, string keyHash, SyncSnapshot theirs, bool byHand)
    {
        var result = sync.Run(keyHash, theirs);
        if (byHand || !result.IsNothing) TellAll(); // they may not know yet what this device has
        return new SyncOutcome(L(result.IsNothing ? "Sync_Same" : "Sync_Done"), result);
    }

    /// <summary>The user accepted the preview: backup first, then the sync. Never throws.</summary>
    public async Task<SyncOutcome> AcceptSyncAsync(string keyHash, SyncSnapshot theirs)
    {
        if (Sync?.IsPartlyRead == true) return new SyncOutcome(L("Library_PartlyRead"));
        if (Sync is not { } sync || !_syncing.Add(keyHash)) return new SyncOutcome(L("Sync_Running"));
        try
        {
            await sync.AcceptAsync(keyHash);
            return Take(sync, keyHash, theirs, byHand: true);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Sync] The first sync failed, nothing was changed");
            return new SyncOutcome(L("Sync_Failed"));
        }
        finally
        {
            _syncing.Remove(keyHash);
            _ = SyncByItselfAsync(keyHash); // the preview may be old, and changes made there since then were not looked at before the yes
        }
    }

    /// <summary>Changes what is synced with a device.</summary>
    public void SetSync(string keyHash, SyncKinds kinds, bool byItself)
    {
        Sync?.Update(keyHash, d => d with { Sync = kinds, SyncByItself = byItself });
        if (byItself) _ = SyncByItselfAsync(keyHash);
    }

    public PairedDevice? Device(string keyHash) => Find(keyHash);
    /// <summary>A question was answered: the others get to know.</summary>
    public void Answered() => TellAll();
}
