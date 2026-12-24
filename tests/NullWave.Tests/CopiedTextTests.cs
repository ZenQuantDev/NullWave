using NullWave.Helpers;
using NullWave.ViewModels;

namespace NullWave.Tests;

public class CopiedTextTests
{
    [Theory]
    [InlineData("  https://youtu.be/abc  \n", "https://youtu.be/abc")]
    [InlineData("http://example.com/x", "http://example.com/x")]
    [InlineData("https://user:password@example.com/x", null)]
    [InlineData("https://user@example.com/x", null)]
    [InlineData("https://example.com/@artist", "https://example.com/@artist")]
    [InlineData("file:///C:/secret.txt", null)]
    [InlineData("C:\\Music\\a.mp3", null)]
    [InlineData("my password is https://x.y", null)]
    [InlineData("https://a.b/1\nhttps://a.b/2", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Only_one_web_link_is_offered(string? copied, string? expected) => Assert.Equal(expected, ClipboardHelper.WebLink(copied));

    [Theory]
    [InlineData("gemma3", true)]
    [InlineData("gemma3:12b", true)]
    [InlineData("someone/model:q4_K_M", true)]
    [InlineData("hf.co/someone/Model-GGUF:Q4", true)]
    [InlineData("https://ollama.com/library/gemma3", false)]
    [InlineData("two words", false)]
    [InlineData("../x", false)]
    [InlineData("a:b:c", false)]
    public void Model_names_are_checked_before_the_download(string name, bool ok) => Assert.Equal(ok, SettingsViewModel.IsModelName(name));
}
