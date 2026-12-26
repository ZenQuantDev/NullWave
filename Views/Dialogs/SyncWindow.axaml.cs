using Avalonia.Controls;
using NullWave.Services;
using NullWave.ViewModels.Settings;

namespace NullWave.Views.Dialogs;

/// <summary>Library sync with one own device: what is synced, the preview, open questions.</summary>
public partial class SyncWindow : Window
{
    public SyncWindow() => InitializeComponent();   // the designer

    public SyncWindow(SyncViewModel vm) : this()
    {
        DataContext = vm;
        Title = string.Format(LocalizationService.Instance["Sync_Title"], vm.DeviceName);
        Closed += (_, _) => vm.Dispose();
    }
}
