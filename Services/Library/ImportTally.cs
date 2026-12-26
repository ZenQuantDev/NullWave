using System;
using System.Collections.Generic;
using System.Linq;
using NullWave.Helpers;
using NullWave.Models;

namespace NullWave.Services;

/// <summary>The message after a playlist import: how many songs are new, already there and missing.</summary>
public static class ImportTally
{
    /// <summary>"New: 3 · Already in library: 5 · Missing: 2", without the parts that are zero.</summary>
    public static string Counts(int added, int had, int missing, string missingKey = "Import_Tally_Missing")
    {
        var parts = new[] { ("Import_Tally_New", added), ("Import_Tally_Had", had), (missingKey, missing) }
            .Where(p => p.Item2 > 0)
            .DefaultIfEmpty(("Import_Tally_New", 0)) // an empty or cancelled list
            .Select(p => string.Format(LocalizationService.Instance[p.Item1], p.Item2));
        return string.Join(" · ", parts);
    }

    /// <summary>One line of the missing list.</summary>
    public static string Line(string? artist, string? title, string? address) =>
        string.IsNullOrWhiteSpace(title) ? address ?? "" : string.IsNullOrWhiteSpace(artist) ? title : $"{artist} - {title}";

    /// <summary>Shows the counts; with missing songs the message stays longer and offers to copy their names.</summary>
    public static void Show(string playlist, int added, int had, IReadOnlyList<string> missing) =>
        Show(string.Format(LocalizationService.Instance["Import_Tally_Done"], playlist, Counts(added, had, missing.Count)), missing);

    public static void Show(string text, IReadOnlyList<string> missing)
    {
        var loc = LocalizationService.Instance;
        if (missing.Count == 0) { ToastService.Instance.Show(text, ToastType.Success, scope: "import"); return; }
        ToastService.Instance.Show(text, ToastType.Warning, 12000, scope: "import",
            actionText: loc["Import_Tally_Copy"],
            actionCallback: async () =>
            {
                if (await ClipboardHelper.SetTextAsync(string.Join(Environment.NewLine, missing)))
                    ToastService.Instance.Show(LocalizationService.Instance["Import_Tally_Copied"], ToastType.Success);
            });
    }
}
