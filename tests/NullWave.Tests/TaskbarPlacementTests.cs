using NullWave.Taskbar;
using Xunit;

namespace NullWave.Tests;

// Real pixels from the left end of the taskbar; the tray begins at 1605 and Windows shows everything at 125%.
public sealed class TaskbarPlacementTests
{
    // "at" is where the user wants it: 0 = left end, 1 = right end, or where they dragged it.
    [Theory]
    [InlineData(0, 849, 1070, 0, 10, 375)]        // the owner's taskbar on 02-Jan-2027
    [InlineData(0, 849, 1070, 1, 1220, 375)]
    [InlineData(0, 300, 1070, 0, 10, 280)]        // little room: narrower
    [InlineData(0, 200, 1300, 0, 1310, 285)]      // left is full: right side
    [InlineData(0, 849, 1500, 1, 10, 375)]        // right is full: left side
    [InlineData(0, 0, 500, 0, 1220, 375)]         // icons on the left: beside the clock, where new icons do not push it
    [InlineData(190, 849, 1070, 0, 200, 375)]     // beside the Widgets button
    [InlineData(0, 849, 1070, 0.2589, 400, 375)]  // dragged: stays there
    [InlineData(0, 700, 1070, 0.2589, 10, 375)]   // icons came too near: back to the end of its side
    [InlineData(0, 849, 1070, 0.5, 10, 375)]      // dragged onto the icons
    public void The_player_covers_no_icon(int left, int appsLeft, int appsRight, double at, int x, int width) =>
        Assert.Equal((x, width), Placement.Place((left, appsLeft, appsRight, 1605), 1920, 1.25, at, (300, 180)));

    [Theory] // (the setting, buttons shown): the buttons and a bit of the name always have room
    [InlineData(300, 3, 300, 180)]
    [InlineData(300, 4, 300, 210)]
    [InlineData(480, 0, 480, 120)]
    [InlineData(180, 4, 210, 210)]
    [InlineData(0, 1, 120, 120)]
    public void The_width_follows_the_setting_and_the_buttons(int setting, int buttons, int wanted, int least) =>
        Assert.Equal((wanted, least), Placement.Widths(setting, buttons));

    [Theory] // it glides only where it covers nothing on the way
    [InlineData(10, 400, true)]
    [InlineData(1220, 1100, true)]
    [InlineData(10, 1220, false)]
    [InlineData(1220, 10, false)]
    public void It_does_not_glide_over_the_icons(int from, int to, bool glides) =>
        Assert.Equal(glides, Placement.SameSide((0, 849, 1070, 1605), from, to));

    [Fact] // where the full player no longer fits, the compact one still does
    public void The_compact_player_needs_less_room()
    {
        var edges = (0, 180, 1500, 1605);
        Assert.Null(Placement.Place(edges, 1920, 1.25, 0, Placement.Widths(300, 3)));
        Assert.Equal((10, 160), Placement.Place(edges, 1920, 1.25, 0, Placement.Widths(210, 0)));
    }

    [Fact]
    public void A_full_taskbar_shows_no_player() => Assert.Null(Placement.Place((0, 200, 1500, 1605), 1920, 1.25, 0, (300, 180)));

    // Two screens: 1920 x 1032 without the taskbar, and a smaller one on its left.
    private static readonly (int, int, int, int)[] Screens = [(0, 0, 1920, 1032), (-1280, 100, 0, 1084)];

    [Theory] // a card of 400 x 200
    [InlineData(1400, 50, 1400, 50)]
    [InlineData(1800, 1000, 1520, 832)]   // half off the screen
    [InlineData(-1000, 300, -1000, 300)]  // on the other screen
    [InlineData(-250, 300, -400, 300)]    // between both: the nearer one
    [InlineData(-5000, -5000, -1280, 100)] // its screen is gone
    public void The_card_is_always_wholly_on_a_screen(int x, int y, int left, int top) =>
        Assert.Equal((left, top), Placement.OnScreen(x, y, 400, 200, Screens));

    [Fact]
    public void A_card_larger_than_the_screen_shows_its_upper_left_corner() => Assert.Equal((0, 0), Placement.OnScreen(50, 50, 3000, 2000, [(0, 0, 1920, 1032)]));

    // Two columns of desktop icons at the left and one at the right, each 95 x 122.
    private static readonly (int, int, int, int)[] Icons = [.. from x in new[] { 0, 95, 1822 } from y in new[] { 2, 124, 246 } select (x, y, x + 95, y + 120)];

    [Theory] // a card of 400 x 200
    [InlineData(900, 300, 900, 300)]    // free already
    [InlineData(1496, 24, 1414, 24)]    // the first place, over the right column: beside it
    [InlineData(20, 100, 198, 100)]     // dragged onto the left columns
    [InlineData(0, 340, 0, 374)]        // below them is nearer
    public void The_card_covers_no_icon(int x, int y, int left, int top) =>
        Assert.Equal((left, top), Placement.Clear(x, y, 400, 200, 8, Screens, Icons));

    [Fact]
    public void Without_a_free_place_the_card_stays_where_it_was_wanted() =>
        Assert.Equal((50, 50), Placement.Clear(50, 50, 400, 200, 8, [(0, 0, 1920, 1032)], [(0, 0, 1920, 1032)]));

    private static readonly (string, int, int)[] Buttons =
        [("StartButton", 518, 574), ("SearchButton", 577, 852), ("Appid: Microsoft.Windows.Explorer", 909, 964), ("SystemTrayIcon", 1206, 1261)];

    [Fact]
    public void The_edges_come_from_the_buttons() => Assert.Equal((0, 518, 964, 1206), Placement.Edges(Buttons, 1207));

    [Theory]
    [InlineData(10, 190, 190, 1206)]    // icons in the middle: Widgets at the left end
    [InlineData(1010, 1190, 0, 1010)]   // icons on the left: Widgets beside the tray
    public void The_Widgets_button_is_not_covered(int from, int to, int left, int tray) =>
        Assert.Equal((left, 518, 964, tray), Placement.Edges([.. Buttons, ("WidgetsButton", from, to)], 1207));

    [Fact]
    public void Without_known_icons_there_is_no_guess() => Assert.Null(Placement.Edges([("SystemTrayIcon", 1206, 1261)], 1207));
}