using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Threading;
using NullWave.Helpers;
using NullWave.Models;
using NullWave.Services;
using NullWave.Services.Radio;
using Serilog;

namespace NullWave.ViewModels;

public partial class MainViewModel
{
    private async Task PreviewRadioHealAsync()
    {
        var activity = ToastService.Instance.StartLiveActivity(
            LocalizationService.Instance["RadioHeal_Check"],
            LocalizationService.Instance["RadioHeal_Checking"],
            isIndeterminate: true, scope: "radio-heal");
        try
        {
            if (!_radioHealer.IsProviderAvailable)
            {
                ToastService.Instance.CompleteLiveActivity(
                    activity, LocalizationService.Instance["RadioHeal_ProviderUnavailable"], finalType: ToastType.Warning);
                return;
            }

            var preview = await _radioHealer.PreviewAsync();
            var healthy = preview.Count(item => item.Status == RadioHealStatus.Healthy);
            var moved = preview.Count(item => item.Status == RadioHealStatus.Moved);
            var dead = preview.Count(item => item.Status == RadioHealStatus.Dead);
            ToastService.Instance.CompleteLiveActivity(
                activity, string.Format(LocalizationService.Instance["RadioHeal_CheckedFormat"], healthy, moved, dead));
            foreach (var item in preview.Where(item =>
                         item.Status is RadioHealStatus.Moved or RadioHealStatus.Dead))
            {
                Log.Information("[RadioHeal] {Status}: {Title}", item.Status, item.Track.Title);
            }
        }
        catch (Exception ex)
        {
            ToastService.Instance.CompleteLiveActivity(
                activity, LocalizationService.Instance["RadioHeal_CheckFailed"], finalType: ToastType.Error);
            Log.Warning(ex, "[RadioHeal] preview failed");
        }
    }

    private async Task RepairRadioHealAsync()
    {
        try
        {
            if (!_radioHealer.IsProviderAvailable)
            {
                ToastService.Instance.Show(
                    LocalizationService.Instance["RadioHeal_ProviderUnavailable"], ToastType.Warning, scope: "radio-heal");
                return;
            }

            var preview = await _radioHealer.PreviewAsync();
            var moved = preview.Where(item => item.Status == RadioHealStatus.Moved).ToList();
            var dead = preview.Where(item => item.Status == RadioHealStatus.Dead).ToList();

            if (moved.Count == 0 && dead.Count == 0)
            {
                ToastService.Instance.Show(
                    LocalizationService.Instance["RadioHeal_AllUpToDate"], ToastType.Info, scope: "radio-heal");
                return;
            }

            var message = new StringBuilder();
            message.AppendLine(string.Format(LocalizationService.Instance["RadioHeal_MovedSummaryFormat"], moved.Count));
            foreach (var item in moved.Take(10)) message.AppendLine($"  • {item.Track.Title}");
            if (moved.Count > 10)
                message.AppendLine(string.Format(
                    LocalizationService.Instance["RadioHeal_MoreFormat"], moved.Count - 10));
            message.AppendLine();
            message.AppendLine(string.Format(LocalizationService.Instance["RadioHeal_DeadSummaryFormat"], dead.Count));
            message.AppendLine(LocalizationService.Instance["RadioHeal_DeadKept"]);
            foreach (var item in dead.Take(10)) message.AppendLine($"  • {item.Track.Title}");

            var confirmed = await DialogService.Instance.ShowDialogAsync<bool>(
                new Views.ConfirmDialog(LocalizationService.Instance["RadioHeal_RepairTitle"], message.ToString()).Safe());
            if (!confirmed) return;

            var changed = await _radioHealer.ApplyAsync(preview);
            Dispatcher.UIThread.Post(() => { Library.Refresh(); RadioLibrary.Refresh(); });
            ToastService.Instance.Show(
                string.Format(LocalizationService.Instance["RadioHeal_RepairedFormat"], changed),
                ToastType.Success, scope: "radio-heal");
        }
        catch (Exception ex)
        {
            ToastService.Instance.Show(LocalizationService.Instance["RadioHeal_RepairFailed"], ToastType.Error, scope: "radio-heal");
            Log.Warning(ex, "[RadioHeal] repair failed");
        }
    }

    private async void OnRadioPlaybackFailed(Track track)
    {
        try
        {
            if (await _radioHealer.TryHealOnFailureAsync(track))
            {
                Dispatcher.UIThread.Post(() =>
                {
                    if (Player.CurrentTrack?.Id != track.Id) return; // another station or song since
                    Player.RetryTrack(track);
                    ToastService.Instance.Show(
                        string.Format(LocalizationService.Instance["RadioHeal_StreamMoved"], track.Title),
                        ToastType.Info,
                        scope: "radio-heal");
                });
            }
        }
        catch (Exception ex)
        {
            Log.Warning(ex, "[RadioHeal] auto-heal failed");
        }
    }
}
