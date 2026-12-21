using System.Threading.Tasks;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using NullWave.Models;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

/// <summary>Applies the edition in the headless app: its surfaces appear, and leaving it restores the XAML theme exactly.</summary>
[Collection("Database")]
public sealed class ChristmasRoseApplyTests
{
    private static Color Resolve(string key) =>
        Application.Current!.TryGetResource(key, Application.Current.ActualThemeVariant, out var v) && v is Color c ? c : default;

    [Fact]
    public Task Choosing_and_leaving_the_edition_swaps_the_surfaces_and_restores_them() =>
        SettingsViewBindingTests.Session.Dispatch(() =>
        {
            var theme = ThemeService.Instance;
            try
            {
                foreach (var (mode, expectedBase, xamlBase) in new[] { ("Dark", "#0F1A1C", "#111827"), ("Light", "#FCF9F9", "#FFFFFF") })
                {
                    theme.ApplyThemeMode(mode);
                    theme.ApplyAccent("Christmas Rose");
                    Assert.Equal(Color.Parse(expectedBase), Resolve("ColorBase"));
                    Assert.Equal(Color.Parse("#14D4819A"), Resolve("ColorRowHover"));

                    theme.ApplyAccent("Sky");
                    Assert.False(Application.Current!.Resources.ContainsKey("ColorBase"));
                    Assert.False(Application.Current.Resources.ContainsKey("ColorRowHover"));
                    Assert.Equal(Color.Parse(xamlBase), Resolve("ColorBase"));
                }

                // TrueBlack keeps pure black surfaces; only the accent is the edition's.
                theme.ApplyAccent("Christmas Rose");
                theme.ApplyThemeMode("TrueBlack");
                Assert.Equal(Colors.Black, Resolve("ColorBase"));
                Assert.Equal(Color.Parse("#D4819A"), Resolve("ColorAccent"));
                Assert.Equal(ThemeVariant.Dark, Application.Current!.ActualThemeVariant);
            }
            finally
            {
                theme.ApplyAll(new Preferences()); // shared singleton: back to the defaults for other tests
            }
        }, System.Threading.CancellationToken.None);
}
