using Avalonia.Controls;
using Avalonia.Platform.Storage;
using NullWave.Helpers;
using NullWave.Services;
using NullWave.ViewModels.Dialogs;

namespace NullWave.Views.Dialogs;

public partial class SpotifyImportDialog : Window
{
    public SpotifyImportDialog() => InitializeComponent();

    public SpotifyImportDialog(SpotifyImportViewModel vm) : this()
    {
        DataContext = vm;
        vm.CloseRequested += Close;
        vm.PickFile = async () =>
        {
            var picked = await StorageProvider.OpenFilesAsync(new FilePickerOpenOptions
            {
                Title = LocalizationService.Instance["SpotifyFile_Title"],
                FileTypeFilter = [new FilePickerFileType("Spotify") { Patterns = ["*.zip", "*.json"] }]
            });
            return picked.Count > 0 ? picked[0].TryGetLocalPath() : null;
        };
        Closing += (_, e) => e.Cancel = vm.IsAdding; // a moment: songs without their playlists would be worse
        Closed += (_, _) => vm.Closed();
    }
}
