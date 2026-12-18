using System.Text.Json;

namespace NullWave.DevMcp;

/// <summary>
/// README screenshots: Library, Appearance and Profile in Dark and Light at one fixed window size, copied to a folder.
/// Run it on your own dev data (real music and covers); seeded "Dev Seed" rows do not make good pictures.
/// Changes only theme and window size, and puts the theme back.
/// </summary>
public static class ScreenshotRun
{
    public static readonly (string Name, string Page, string? Tab, string? Window)[] Shots =
    [
        ("library", "Library", null, null),
        ("appearance", "Settings", "Appearance", "SettingsWindow"),
        ("profile", "Profile", null, "ProfileWindow"),
    ];

    public static async Task<string[]> RunAsync(PipeClient pipe, string outDir, CancellationToken ct)
    {
        Directory.CreateDirectory(outDir);
        var saved = new List<string>();
        Task<JsonElement> Call(string cmd, object? args = null) => pipe.CallAsync(cmd, ToDictionary(args), TimeSpan.FromSeconds(30), ct);

        var theme = (await Call("get_setting", new { name = "ThemeMode" })).GetProperty("value").GetString()!;
        try
        {
            await Call("window", new { state = "normal", width = 1400, height = 860 });
            foreach (var mode in new[] { "Dark", "Light" })
            {
                await Call("set_setting", new { name = "ThemeMode", value = mode });
                foreach (var (name, page, tab, window) in Shots)
                {
                    await Call("navigate", new { page, settingsTab = tab });
                    await Call("wait_idle");
                    await Task.Delay(600, ct);
                    var path = (await Call("screenshot", new { window })).GetProperty("path").GetString()!;
                    var dest = Path.Combine(outDir, $"{name}-{mode.ToLowerInvariant()}.png");
                    File.Copy(path, dest, overwrite: true);
                    saved.Add(dest);
                    if (window != null) await Call("window", new { window, state = "close" });
                }
            }
        }
        finally { await Call("set_setting", new { name = "ThemeMode", value = theme }); }
        return [.. saved];
    }

    private static Dictionary<string, object?>? ToDictionary(object? args) =>
        args?.GetType().GetProperties().Where(p => p.GetValue(args) != null)
            .ToDictionary(p => p.Name, p => p.GetValue(args));
}
