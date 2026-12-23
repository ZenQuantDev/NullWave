using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using NullWave.Services;

namespace NullWave.Views.Dialogs;

/// <summary>
/// How many tracks of a YouTube Mix to import; "All" comes with a warning.
/// Result: the count, <see cref="MixImport.All"/> for everything, or null for "just this song" / cancel.
/// </summary>
public partial class MixImportDialog : Window
{
    private int _count = MixImport.Default;

    public MixImportDialog() : this(offerSingleSong: true) { }

    /// <param name="offerSingleSong">The link points at one song in the mix, so adding only that song is an option.</param>
    public MixImportDialog(bool offerSingleSong)
    {
        InitializeComponent();
        SingleButton.Content = LocalizationService.Instance[offerSingleSong ? "Dialog_YtMix_SingleSong" : "Dialog_Cancel"];
        foreach (var count in MixImport.Counts)
        {
            var chip = new Button { Classes = { "chip" }, Margin = new(0, 0, 6, 6), Tag = count, Content = MixImport.Label(count) };
            chip.Click += (_, _) => Select((int)chip.Tag!);
            Counts.Children.Add(chip);
        }
        Select(_count);
        KeyDown += (_, e) => { if (e.Key == Avalonia.Input.Key.Escape) Close((int?)null); };
    }

    private void Select(int count)
    {
        _count = count;
        foreach (var child in Counts.Children)
            if (child is Button b) b.Classes.Set("active", (int)b.Tag! == count);
        AllWarning.IsVisible = count == MixImport.All;
        ImportButton.Content = MixImport.ImportLabel(count);
    }

    private void OnImport(object? sender, RoutedEventArgs e) => Close((int?)_count);
    private void OnSingle(object? sender, RoutedEventArgs e) => Close((int?)null);
}

/// <summary>Choices and texts for the mix count picker.</summary>
public static class MixImport
{
    public const int All = 0, Default = 50;
    public static readonly int[] Counts = [25, 50, 100, 200, All];

    /// <summary>The text of one choice: a number or "All".</summary>
    public static string Label(int count) => count == All ? LocalizationService.Instance["Dialog_YtMix_All"] : count.ToString();

    /// <summary>The text of the import button for this choice.</summary>
    public static string ImportLabel(int count) => count == All
        ? LocalizationService.Instance["Dialog_YtMix_ImportAll"]
        : string.Format(LocalizationService.Instance["Dialog_YtMix_ImportN"], count);
}
