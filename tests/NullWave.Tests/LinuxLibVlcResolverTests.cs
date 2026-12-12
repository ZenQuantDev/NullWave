using System.Linq;
using NullWave.Services;
using Xunit;

namespace NullWave.Tests;

public class LinuxLibVlcResolverTests
{
    [Fact]
    public void The_versioned_name_is_tried_before_the_development_name()
    {
        var all = LinuxLibVlcResolver.Candidates("libvlc", new[] { "/usr/lib64" }).ToList();

        Assert.Equal(new[] { "libvlc.so.5", "libvlc.so", "/usr/lib64/libvlc.so.5", "/usr/lib64/libvlc.so" }, all);
    }

    [Fact]
    public void Fedora_and_Debian_library_folders_are_searched()
    {
        var all = LinuxLibVlcResolver.Candidates("libvlc").ToList();

        Assert.Contains("/usr/lib64/libvlc.so.5", all);
        Assert.Contains("/usr/lib/x86_64-linux-gnu/libvlc.so.5", all);
        Assert.Contains("/usr/lib/aarch64-linux-gnu/libvlc.so.5", all);
    }

    [Fact]
    public void libvlccore_uses_its_own_version()
        => Assert.Equal("libvlccore.so.9", LinuxLibVlcResolver.Candidates("libvlccore").First());

    [Fact]
    public void Other_libraries_are_left_to_the_runtime()
        => Assert.Empty(LinuxLibVlcResolver.Candidates("libSkiaSharp"));

    [Fact]
    public void A_library_is_loaded_once_however_often_it_is_asked_for()
    {
        var attempts = 0;
        bool Fake(string name, out System.IntPtr handle) { attempts++; handle = 42; return true; }

        // A made-up entry would have no candidates, so use libvlccore: nothing else in the tests loads it through here.
        var first = LinuxLibVlcResolver.Load("libvlccore", Fake);
        var second = LinuxLibVlcResolver.Load("libvlccore", Fake);

        Assert.Equal(first, second);
        Assert.True(attempts <= 1);
    }

    [Fact]
    public void A_library_that_is_not_ours_is_never_loaded()
    {
        bool Fail(string name, out System.IntPtr handle) => throw new System.InvalidOperationException(name);

        Assert.Equal(System.IntPtr.Zero, LinuxLibVlcResolver.Load("libSkiaSharp", Fail));
    }
}
