using System.Text.Json;

namespace NullWave.DevMcp;

/// <summary>
/// Walks every page, panel and settings tab at two window sizes in two languages, plays a track, and reports
/// the warnings and errors each step produced. Changes only language and window size, and puts both back.
/// </summary>
public static class SmokeRun
{
    private static readonly string[] Pages = ["Library", "Playlists", "Radio", "Audiobooks", "FileBrowser"];
    private static readonly string[] Tabs =
        ["General", "Appearance", "Desktop", "Audio", "Downloads", "Integrations", "ApiKeys", "SmartFeatures", "Maintenance", "Updates", "About", "Help", "DevTools"];
    private static readonly string[] Panels = ["ToggleQueueCommand", "ToggleLyricsCommand"];

    public sealed record Step(string Name, bool Ok, string? Error, string[] Problems, string? Screenshot);

    public static async Task<object> RunAsync(PipeClient pipe, CancellationToken ct)
    {
        var steps = new List<Step>();
        Task<JsonElement> Call(string cmd, object? args = null) => pipe.CallAsync(cmd, ToDictionary(args), TimeSpan.FromSeconds(30), ct);

        async Task<string[]> Problems()
        {
            var found = await Call("problems", new { reset = true });
            return found.GetProperty("problems").EnumerateArray()
                .Select(p => $"{p.GetProperty("level").GetString()} x{p.GetProperty("times").GetInt32()}: {p.GetProperty("message").GetString()}").ToArray();
        }

        async Task Do(string name, Func<Task> work, string? shotWindow = null, bool shot = true)
        {
            string? error = null, path = null;
            try
            {
                await work();
                await Call("wait_idle");
                await Task.Delay(400, ct);
                if (shot) path = (await Call("screenshot", new { window = shotWindow })).GetProperty("path").GetString();
            }
            catch (DevControlException ex) { error = ex.Message; }
            var problems = await Problems();
            steps.Add(new Step(name, error == null && !problems.Any(p => p.StartsWith("Error") || p.StartsWith("Fatal")), error, problems, path));
        }

        steps.Add(new Step("start-up", true, null, await Problems(), null));
        var language = (await Call("get_setting", new { name = "SelectedLanguage" })).GetProperty("value").GetString()!;
        try
        {
            foreach (var lang in new[] { "en-US", "ru-RU" })
            {
                await Do($"{lang}: language", () => Call("set_setting", new { name = "SelectedLanguage", value = lang }), shot: false);
                foreach (var size in new[] { "normal", "maximized" })
                {
                    await Do($"{lang} {size}: window", () => Call("window", new { state = size }), shot: false);
                    foreach (var page in Pages)
                        await Do($"{lang} {size}: {page}", () => Call("navigate", new { page }));
                    await Do($"{lang} {size}: back to Library", () => Call("navigate", new { page = "Library" }), shot: false);
                    foreach (var panel in Panels)
                    {
                        await Do($"{lang} {size}: {panel}", () => Call("invoke", new { path = panel }));
                        await Do($"{lang} {size}: close {panel}", () => Call("invoke", new { path = panel }), shot: false);
                    }
                }
                foreach (var tab in Tabs)
                    await Do($"{lang}: Settings/{tab}", () => Call("navigate", new { page = "Settings", settingsTab = tab }), "SettingsWindow");
                await Do($"{lang}: close settings", () => Call("window", new { window = "SettingsWindow", state = "close" }), shot: false);
                await Do($"{lang}: Profile", () => Call("navigate", new { page = "Profile" }), "ProfileWindow");
                await Do($"{lang}: close profile", () => Call("window", new { window = "ProfileWindow", state = "close" }), shot: false);
            }

            // An empty library (a --scratch run, as in CI) has nothing to play.
            var library = (await Call("list_tracks", new { limit = 200 })).GetProperty("tracks");
            if (library.GetArrayLength() > 0) await Do("playback: a library track plays", async () =>
            {
                var tracks = library.EnumerateArray();
                var track = tracks.FirstOrDefault(t => t.GetProperty("duration").GetDouble() > 30);
                if (track.ValueKind == JsonValueKind.Undefined) throw new DevControlException("no track longer than 30 s");
                await Call("play", new { id = track.GetProperty("id").GetString() });
                await Task.Delay(3000, ct); // far below any scrobble or play-count threshold
                var now = (await Call("state")).GetProperty("nowPlaying");
                var position = now.ValueKind == JsonValueKind.Object ? now.GetProperty("position").GetDouble() : 0;
                await Call("pause");
                if (position < 1) throw new DevControlException($"playback did not move (position {position})");
            });
        }
        finally
        {
            await Call("set_setting", new { name = "SelectedLanguage", value = language });
            await Call("window", new { state = "normal" });
        }

        var failed = steps.Where(s => !s.Ok).ToArray();
        return new { steps = steps.Count, failed = failed.Length, failures = failed, warnings = steps.Where(s => s.Ok && s.Problems.Length > 0), screenshots = steps.Where(s => s.Screenshot != null).Select(s => s.Screenshot) };
    }

    internal static Dictionary<string, object?>? ToDictionary(object? args) =>
        args?.GetType().GetProperties().Where(p => p.GetValue(args) != null)
            .ToDictionary(p => p.Name, p => p.GetValue(args));
}
