    using Avalonia.Controls;
    using Avalonia.Input;
    using Avalonia.Interactivity;

    namespace NullWave.Views.Dialogs;

    public partial class CreatePlaylistDialog : Window
    {
        public CreatePlaylistDialog()
        {
            InitializeComponent();
            NameInput.AttachedToVisualTree += (_, _) => NameInput.Focus();
        }

        /// <param name="suggestedName">Filled in and selected, so typing replaces it.</param>
        public CreatePlaylistDialog(string suggestedName) : this()
        {
            NameInput.Text = suggestedName;
            NameInput.AttachedToVisualTree += (_, _) => NameInput.SelectAll();
        }

        /// <summary>The same small window, asking for the link of a YouTube playlist to follow.</summary>
        public static CreatePlaylistDialog ForLink()
        {
            var l = Services.LocalizationService.Instance;
            var dialog = new CreatePlaylistDialog { Title = l["Follow_LinkTitle"] };
            dialog.NameLabel.Text = l["Follow_LinkLabel"];
            dialog.NameInput.PlaceholderText = "https://www.youtube.com/playlist?list=…";
            dialog.CreateButton.Content = l["Follow_Button"];
            return dialog;
        }

        private void OnCreate(object? sender, RoutedEventArgs e) => CloseWithResult();

        private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);

        private void OnNameInputKeyDown(object? sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter) CloseWithResult();
            else if (e.Key == Key.Escape) Close(null);
        }

        private void CloseWithResult()
        {
            var name = NameInput.Text?.Trim();
            Close(string.IsNullOrWhiteSpace(name) ? null : name);
        }
    }