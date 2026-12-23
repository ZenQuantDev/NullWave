using System.Text.RegularExpressions;
using NullWave.Tests.Support;
using Xunit;
using Xunit.Abstractions;

namespace NullWave.Tests;

/// <summary>
/// ROADMAP Phase 9 "audit user actions for feedback", as a ratchet. A [RelayCommand] that changes the library, files or the network
/// but never mentions a toast, dialog, status text or [ACTION] log is "silent". The silent ones that exist today are listed in
/// <see cref="Known"/> (review them one by one; remove a name when it is fixed or judged fine). A NEW silent command fails the test.
/// The scan is a text heuristic, not a proof: it reads the command body only, not the methods it calls.
/// </summary>
public class CommandFeedbackAuditTests(ITestOutputHelper output)
{
    private static readonly Regex Command = new(@"\[RelayCommand[^\]]*\]\s*(?:\[[^\]]*\]\s*)*(?:public|private|internal|protected)\s+(?:static\s+)?(?:async\s+)?[\w<>\[\]?., ]+?\s+(\w+)\s*\(", RegexOptions.Compiled);
    private static readonly Regex Changes = new(@"\.(Add|Remove|Update|Delete|Save|Rename|Move|Import|Clear)\w*\(|File\.(Delete|Move|Copy|Write)|Directory\.(Delete|Move)|Http|Process\.Start", RegexOptions.Compiled);
    private static readonly Regex Feedback = new(@"Toast|ShowDialog|Dialog|Status\s*=|NullActionLogger|\[ACTION\]|Message\s*=|Confirm|Undo", RegexOptions.Compiled);

    // Reviewed 19-Dec-2026. Each change shows on the same screen (the setting moves, the item disappears, the dialog closes) or is a
    // developer tool, so a toast would only repeat it. DeleteApiKeys and DeleteLogs were silent and now toast.
    // 24-Dec-2026: DeclineOffer ("No, thanks" to a list from a paired device): the offer disappears.
    private static readonly HashSet<string> Known = new(StringComparer.Ordinal)
    {
        "Accept", "CompleteOnboarding", "DeclineOffer", "DevPurgeArtCache", "DevRefreshBinariesAsync", "RemoveRecentWallpaper", "ResetAppearance",
        "ResetEqualizer", "SelectWallpaperScene", "SetEffectsMode", "StopSlideshow", "TogglePinCurrentFolder",
    };

    internal static IEnumerable<(string File, string Name)> Silent()
    {
        foreach (var file in Directory.EnumerateFiles(Path.Combine(RepoFiles.Root, "ViewModels"), "*.cs", SearchOption.AllDirectories))
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Command.Matches(text))
            {
                var body = BodyAfter(text, m.Index + m.Length);
                if (Changes.IsMatch(body) && !Feedback.IsMatch(body)) yield return (Path.GetFileName(file), m.Groups[1].Value);
            }
        }
    }

    /// <summary>The text of the method starting after its parameter list: a { } block, or an expression up to ';'.</summary>
    private static string BodyAfter(string text, int from)
    {
        var open = text.IndexOf('{', from);
        var arrow = text.IndexOf("=>", from, StringComparison.Ordinal);
        if (arrow >= 0 && (open < 0 || arrow < open)) { var end = text.IndexOf(';', arrow); return end < 0 ? "" : text[arrow..end]; }
        if (open < 0) return "";
        for (int depth = 0, i = open; i < text.Length; i++)
        {
            if (text[i] == '{') depth++;
            else if (text[i] == '}' && --depth == 0) return text[open..i];
        }
        return "";
    }

    [Fact]
    public void No_new_silent_commands()
    {
        var silent = Silent().Select(s => s.Name).Distinct().Order().ToList();
        foreach (var s in Silent().OrderBy(s => s.File)) output.WriteLine($"{s.File}: {s.Name}");
        var added = silent.Where(n => !Known.Contains(n)).ToList();
        Assert.True(added.Count == 0,
            "These commands change data but give no feedback (toast, dialog, status or [ACTION] log): " + string.Join(", ", added)
            + ". Add feedback, or add the name to Known with a reason.");
    }
}
