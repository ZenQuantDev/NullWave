using System.IO;
using System.Text;
using NullWave.Helpers;
using Xunit;

namespace NullWave.Tests;

/// <summary>Titles and artists come from tags and web pages, so they may be hostile.</summary>
public class FileNamerHostileTests
{
    [Theory]
    [InlineData("..\\..\\Windows\\evil", "x")]
    [InlineData("../../etc/passwd", "x")]
    [InlineData("C:\\Windows\\System32", "drive")]
    [InlineData("/absolute", "x")]
    [InlineData("CON", "NUL")]
    [InlineData("a\0b", "tail\0")]
    [InlineData("  trailing dots...", "title. ")]
    [InlineData("..", "..")]
    [InlineData("", "")]
    [InlineData("名前\u202Egnp.exe", "right-to-left override")]
    public void A_generated_name_is_one_plain_file_name(string artist, string title)
    {
        var name = FileNamer.Generate(artist, title, "0123456789abcdef", "mp3");
        Assert.Equal(name, Path.GetFileName(name));          // no folder part
        Assert.DoesNotContain("..", name.Replace("...", "")); // no parent-folder step (dots in a title are allowed)
        Assert.False(name.StartsWith(' ') || name.StartsWith('.'));
        foreach (var c in Path.GetInvalidFileNameChars()) Assert.DoesNotContain(c, name);
        Assert.DoesNotContain('\u202E', name);
        Assert.True(Encoding.UTF8.GetByteCount(name) <= 255);
        Assert.EndsWith(".mp3", name);
    }

    [Fact]
    public void A_huge_title_still_fits_the_file_system_limit()
    {
        var name = FileNamer.Generate(new string('a', 400), new string('ж', 400), "0123456789abcdef", "flac");
        Assert.True(Encoding.UTF8.GetByteCount(name) <= 255);
        Assert.Contains("[nw-", name); // the id survives, so Relink can still find the file
    }

    [Theory]
    [InlineData("a|b", "a_b")]
    [InlineData("AC/DC: Live?", "AC_DC_ Live_")]
    [InlineData("fine name", "fine name")]
    [InlineData("tab\there", "tab_here")]
    public void ReplaceInvalid_uses_the_same_set_on_every_system(string input, string expected)
        => Assert.Equal(expected, FileNamer.ReplaceInvalid(input));
}
