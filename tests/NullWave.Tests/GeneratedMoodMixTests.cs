using NullWave.Models;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>Generating a mood mix deletes the previous one, so it must recognise only its own playlists.</summary>
public class GeneratedMoodMixTests
{
    [Theory]
    [InlineData("Mood Mix", true)]
    [InlineData("Mood: Calm (Rain, 12°C)", true)] // the name older versions gave it
    [InlineData("Mood: evening", false)]
    [InlineData("Mood Mix 2", false)]
    public void Only_the_generators_own_playlists_are_replaced(string name, bool generated) =>
        Assert.Equal(generated, MainViewModel.IsGeneratedMoodMix(new Playlist { Name = name }));
}
