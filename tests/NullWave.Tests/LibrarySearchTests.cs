using System;
using System.Linq;
using NullWave.Models;
using NullWave.Services;
using NullWave.ViewModels;
using Xunit;

namespace NullWave.Tests;

[Collection("Database")]
public sealed class LibrarySearchTests : IDisposable
{
    private readonly DatabaseService _db = new();
    private readonly LibraryViewModel _page;
    private readonly Track[] _tracks =
    [
        new() { Title = "Re:Zero Opening", Artist = "Konomi" },
        new() { Title = "Elephant", Artist = "Tame Impala", IsFavorite = true },
        new() { Title = "Other", Artist = "Someone" },
    ];

    public LibrarySearchTests()
    {
        var prefs = new PreferencesService();
        _page = new LibraryViewModel(new LibraryService(_db, null, prefs, startBackgroundWork: false), null!, prefs, null!);
    }

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("Re:Zero", "Re:Zero Opening")] // a colon that is no filter once listed the whole library
    [InlineData("Tame Impala - Elephant", "Elephant")] // the lone dash once hid every song
    [InlineData("artist:tame impala", "Elephant")]
    [InlineData("Artist:Tame", "Elephant")]
    [InlineData("is:favorite", "Elephant")]
    [InlineData("-is:favorite", "Re:Zero Opening|Other")]
    public void A_search_finds_what_it_names(string query, string titles)
        => Assert.Equal(titles.Split('|'), _page.ApplySmartSearch(_tracks, query).Select(t => t.Title));

    [Fact]
    public void An_empty_page_says_how_to_fill_it()
    {
        var start = _page.EmptyHint;
        _page.MediaTypeFilter = MediaType.Radio;
        var radio = _page.EmptyHint;
        _page.MediaTypeFilter = MediaType.Audiobook;
        var books = _page.EmptyHint;
        _page.SearchQuery = "nothing like this";
        Assert.Equal(4, new[] { start, radio, books, _page.EmptyHint }.Distinct().Count());
    }
}
