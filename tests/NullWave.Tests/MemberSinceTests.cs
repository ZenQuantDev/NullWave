using System;
using NullWave.Models;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

/// <summary>The start date of a profile that was saved without one.</summary>
public class MemberSinceTests
{
    private static readonly DateTime Folder = new(2026, 12, 23, 0, 0, 0, DateTimeKind.Utc); // on Linux: its last change

    private static Track Added(DateTime at) => new() { DateAdded = at };

    [Fact]
    public void The_first_song_is_older_than_the_folder_seems() =>
        Assert.Equal(new DateTime(2026, 3, 5), UserProfileViewModel.FirstUse(Folder, [Added(new(2026, 8, 1)), Added(new(2026, 3, 5))]));

    [Fact]
    public void Without_songs_or_with_newer_ones_the_folder_counts()
    {
        Assert.Equal(Folder, UserProfileViewModel.FirstUse(Folder, []));
        Assert.Equal(Folder, UserProfileViewModel.FirstUse(Folder, [Added(Folder.AddDays(3))]));
    }

    [Fact]
    public void A_song_without_a_date_is_left_out() =>
        Assert.Equal(Folder, UserProfileViewModel.FirstUse(Folder, [Added(default), Added(DateTime.UnixEpoch)]));
}
