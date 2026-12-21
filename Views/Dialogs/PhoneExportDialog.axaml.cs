using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class PhoneExportDialog : Window
{
    public PhoneExportDialog() => InitializeComponent();

    public PhoneExportDialog(PhoneExportViewModel vm) : this()
    {
        DataContext = vm;
        vm.CloseRequested += Close;
        vm.PickFolder = async () =>
        {
            var picked = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = LocalizationService.Instance["Phone_Folder"] });
            return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
        };
        Closed += (_, _) => vm.Stop();
    }
}
