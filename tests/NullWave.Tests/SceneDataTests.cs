using NullWave.Helpers.Localization;
using NullWave.Services;

namespace NullWave.Tests.Wallpaper;

public class SceneDataTests
{
    [Fact]
    public void A_valid_scene_parses_and_values_are_clamped()
    {
        var scene = SceneData.Parse("""{"id":"mine","layers":[{"type":"stars","count":99999,"opacity":7,"drift":0.5,"reactive":2}]}""", out var error);
        Assert.Null(error);
        Assert.NotNull(scene);
        var layer = Assert.Single(scene!.Layers);
        Assert.Equal(SceneData.MaxStars, layer.Count);
        Assert.Equal(1, layer.Opacity);
        Assert.Equal(1, layer.Reactive);
        Assert.True(scene.HasMotion);
        Assert.True(scene.IsReactive);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"id":"Bad Id","layers":[{"type":"stars"}]}""")]
    [InlineData("""{"id":"ok","layers":[]}""")]
    [InlineData("""{"id":"ok","layers":[{"type":"video"}]}""")]
    [InlineData("""{"id":"ok","layers":[{"type":"stars","color":"nope"}]}""")]
    [InlineData("""{"id":"ok","background":"zzz","layers":[{"type":"stars"}]}""")]
    public void Unusable_scenes_are_refused_with_a_reason(string json)
    {
        Assert.Null(SceneData.Parse(json, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }

    [Fact]
    public void Too_many_layers_are_cut_and_big_files_refused()
    {
        var layers = string.Join(",", Enumerable.Repeat("""{"type":"stars"}""", 50));
        Assert.Equal(SceneData.MaxLayers, SceneData.Parse($$"""{"id":"many","layers":[{{layers}}]}""", out _)!.Layers.Count);
        Assert.Null(SceneData.Parse(new string(' ', SceneData.MaxFileBytes + 1), out _));
    }

    [Fact]
    public void Points_are_the_same_every_time_and_inside_the_window()
    {
        var a = SceneData.Points(7, 50);
        Assert.Equal(a, SceneData.Points(7, 50));
        Assert.NotEqual(a, SceneData.Points(8, 50));
        Assert.All(a, p => Assert.InRange(p.X, 0, 1));
    }

    [Fact]
    public void Built_in_data_scenes_load_and_user_files_cannot_take_a_built_in_id()
    {
        var dir = Path.Combine(Path.GetTempPath(), "nw-scenes-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            File.WriteAllText(Path.Combine(dir, "a.json"), """{"id":"mine","name":"Mine","layers":[{"type":"gradient"}]}""");
            File.WriteAllText(Path.Combine(dir, "b.json"), """{"id":"aurora","layers":[{"type":"gradient"}]}""");
            File.WriteAllText(Path.Combine(dir, "c.json"), "garbage");
            DataScenes.Load(dir);

            var ids = DataScenes.All.Select(s => s.Id).ToArray();
            Assert.Contains("nightsky", ids);
            Assert.Contains("embers", ids);
            Assert.Contains("snowynight", ids);
            Assert.Contains("mine", ids);
            Assert.DoesNotContain("aurora", ids);
            Assert.Equal("Mine", WallpaperScenes.Find("mine")!.Name);
            foreach (var scene in DataScenes.All.Where(s => s.Id != "mine"))
                foreach (var locale in new[] { Locales.English, Locales.Russian })
                    Assert.True(locale.ContainsKey(scene.NameKey) && locale.ContainsKey(scene.DescriptionKey), scene.Id);
        }
        finally { DataScenes.Load(Path.Combine(dir, "gone")); Directory.Delete(dir, true); }
    }
}

public class LevelEnvelopeTests
{
    private static byte[] Tone(int ms, short amplitude, int rate = 8000)
    {
        var bytes = new byte[rate * ms / 1000 * 2];
        for (var i = 0; i < bytes.Length / 2; i++)
            BitConverter.GetBytes(i % 2 == 0 ? amplitude : (short)-amplitude).CopyTo(bytes, i * 2);
        return bytes;
    }

    [Fact]
    public void Loud_parts_read_higher_than_quiet_parts_and_silence_is_zero()
    {
        var pcm = Tone(1000, 20000).Concat(Tone(1000, 2000)).Concat(new byte[16000]).ToArray();
        var envelope = LevelEnvelope.FromPcm(pcm);
        Assert.True(envelope.At(0.5) > envelope.At(1.5));
        Assert.True(envelope.At(1.5) > 0);
        Assert.Equal(0, envelope.At(2.5), 3);
        Assert.Equal(0, envelope.At(99));
        Assert.Equal(0, envelope.At(-1));
    }

    [Fact]
    public void An_empty_or_silent_file_gives_a_flat_envelope()
    {
        Assert.Equal(0, LevelEnvelope.FromPcm([]).Steps);
        Assert.Equal(0, LevelEnvelope.FromPcm(new byte[16000]).At(0.5));
    }
}
