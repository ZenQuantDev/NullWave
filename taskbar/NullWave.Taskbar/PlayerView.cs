using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace NullWave.Taskbar;

/// <summary>Where a player is seen: in the taskbar, larger above it, for some seconds when the song changes, or on the desktop (as the larger one, without the keyboard).</summary>
internal enum Look { Small, Large, Song, Card }

/// <summary>What is seen. All looks are made of the same parts, found by their names; a look leaves out what it has no room for (Find gives null then).</summary>
internal sealed class PlayerView
{
    // --- The looks, as XAML text: with compiled XAML this project could not be built on Linux. Start and Cover are the same in all of them. ---

    // Nearly invisible instead of transparent: a fully transparent place lets the click through to the taskbar.
    private const string Start = """
        <Grid xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
              Background="#01808080" TextElement.Foreground="White" TextElement.FontFamily="Segoe UI Variable Text, Segoe UI" UseLayoutRounding="True">
          <Grid.Resources>
            <Style TargetType="Button">
              <Setter Property="Width" Value="30"/><Setter Property="Height" Value="30"/><Setter Property="FocusVisualStyle" Value="{x:Null}"/>
              <Setter Property="FontFamily" Value="Segoe Fluent Icons, Segoe MDL2 Assets"/><Setter Property="FontSize" Value="14"/>
              <Setter Property="RenderTransformOrigin" Value="0.5,0.5"/>
              <Setter Property="Foreground" Value="{Binding (TextElement.Foreground), RelativeSource={RelativeSource AncestorType=Grid}}"/>
              <Setter Property="Template"><Setter.Value><ControlTemplate TargetType="Button">
                <Border Background="{TemplateBinding Background}" CornerRadius="4"><ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center"/></Border>
              </ControlTemplate></Setter.Value></Setter>
            </Style>
            <Style x:Key="Cover" TargetType="Grid"><Setter Property="Cursor" Value="Hand"/><Setter Property="RenderTransformOrigin" Value="0.5,0.5"/></Style>
          </Grid.Resources>
        """;

    private const string Cover = """
            <Border x:Name="Picture"/><Border x:Name="Before"/>
            <TextBlock x:Name="Note" Visibility="Collapsed" Text="&#xE8D6;" FontFamily="Segoe Fluent Icons, Segoe MDL2 Assets" HorizontalAlignment="Center" VerticalAlignment="Center"/>
            <Ellipse x:Name="Hole" Fill="#CC202020" Stroke="#66FFFFFF" HorizontalAlignment="Center" VerticalAlignment="Center"/>
          </Grid>
        """;

    private const string Small = Start + """
          <Border x:Name="Card" CornerRadius="6" Margin="0,2"/>
          <ContentControl x:Name="WaveHere" Height="13" VerticalAlignment="Bottom" Margin="4,0,4,2" Focusable="False"/>
          <DockPanel Margin="6,0,4,4">
            <Grid x:Name="Art" DockPanel.Dock="Left" Style="{StaticResource Cover}" Width="32" Height="32" Margin="0,0,8,0">
        """ + Cover + """
            <StackPanel x:Name="Buttons" DockPanel.Dock="Right" Orientation="Horizontal" VerticalAlignment="Center" Margin="4,0,0,0">
              <Button x:Name="Favorite" Focusable="False"/><Button x:Name="Previous" Content="&#xE892;" Focusable="False"/><Button x:Name="PlayPause" Focusable="False"/><Button x:Name="Next" Content="&#xE893;" Focusable="False"/>
            </StackPanel>
            <StackPanel x:Name="Names" VerticalAlignment="Center">
              <ContentControl x:Name="TitleHere" FontSize="12" FontWeight="SemiBold" Focusable="False"/>
              <ContentControl x:Name="ArtistHere" FontSize="11" Opacity="0.75" Focusable="False"/>
            </StackPanel>
          </DockPanel>
        </Grid>
        """;

    private const string Large = Start + """
          <Border x:Name="Card" CornerRadius="7"/>
          <StackPanel Margin="14">
            <DockPanel>
              <Grid x:Name="Art" DockPanel.Dock="Left" Style="{StaticResource Cover}" Width="84" Height="84" Margin="0,0,14,0">
        """ + Cover + """
              <StackPanel x:Name="Words" VerticalAlignment="Center">
                <StackPanel x:Name="Names">
                  <ContentControl x:Name="TitleHere" FontSize="14" FontWeight="SemiBold" HorizontalAlignment="Center" Focusable="False"/>
                  <ContentControl x:Name="ArtistHere" FontSize="12" Opacity="0.75" HorizontalAlignment="Center" Focusable="False"/>
                </StackPanel>
                <StackPanel Orientation="Horizontal" HorizontalAlignment="Center" Margin="0,8,0,0">
                  <Button x:Name="Previous" Content="&#xE892;"/><Button x:Name="PlayPause" Width="36" Height="36" Margin="8,0" FontSize="18"/><Button x:Name="Next" Content="&#xE893;"/>
                </StackPanel>
              </StackPanel>
            </DockPanel>
            <DockPanel x:Name="Seek" Margin="0,8,0,0">
              <TextBlock x:Name="Time" DockPanel.Dock="Left" FontSize="11" Opacity="0.75" VerticalAlignment="Center" Margin="0,0,8,0"/>
              <TextBlock x:Name="Length" DockPanel.Dock="Right" FontSize="11" Opacity="0.75" VerticalAlignment="Center" Margin="8,0,0,0"/>
              <ContentControl x:Name="WaveHere" Height="32" Focusable="False"/>
            </DockPanel>
          </StackPanel>
        </Grid>
        """;

    private const string Song = Start + """
          <DockPanel Margin="12">
            <Grid x:Name="Art" DockPanel.Dock="Left" Style="{StaticResource Cover}" Width="64" Height="64" Margin="0,0,12,0">
        """ + Cover + """
            <StackPanel x:Name="Names" VerticalAlignment="Center">
              <ContentControl x:Name="TitleHere" FontSize="14" FontWeight="SemiBold" Focusable="False"/>
              <ContentControl x:Name="ArtistHere" FontSize="12" Opacity="0.75" Focusable="False"/>
              <TextBlock x:Name="UpNext" FontSize="11" Opacity="0.6" Margin="0,6,0,0" TextTrimming="CharacterEllipsis"/>
            </StackPanel>
          </DockPanel>
        </Grid>
        """;

    private readonly Look _look;
    private readonly ScrollText _title = new(), _artist = new();
    private readonly SungText _sung;
    private readonly DispatcherTimer _volumeSeen = new() { Interval = TimeSpan.FromSeconds(1.2) }; // runs while the volume is shown
    private readonly SolidColorBrush _ink = new(Colors.White), _back = new(Colors.Transparent); // text and buttons; the card behind them
    private readonly TranslateTransform _names = new(); // the small step up of a new title
    private readonly RotateTransform _angle = new();    // of the record
    private readonly Wave? _wave;
    private PlayerState _state = new();
    private string? _cover = ""; // none yet; null = a song without one
    private AnimationClock? _turning;    // null = the record lies still
    private bool _light, _shown, _still; // _shown: a first state has come, so a change may move

    /// <summary>command: a button, as NullWave knows it. volume: steps of the mouse wheel. seek: a place in the song, 0 to 1.</summary>
    public PlayerView(Look look, Action<string> command, Action<double> volume, Action<double> seek)
    {
        _look = look;
        Root = (Grid)XamlReader.Parse(look switch { Look.Small => Small, Look.Song => Song, _ => Large });
        TextElement.SetForeground(Root, _ink);
        Find<ContentControl>("TitleHere")!.Content = _title;
        Find<ContentControl>("ArtistHere")!.Content = _artist;
        _sung = new SungText(rows: look == Look.Small ? 1 : 2, centred: look != Look.Small);
        Find<StackPanel>("Names")!.RenderTransform = _names;
        Art.RenderTransform = _angle;
        foreach (var picture in new[] { Picture, Before }) RenderOptions.SetBitmapScalingMode(picture, BitmapScalingMode.HighQuality);
        if (Find<Border>("Card") is { } card) card.Background = _back;
        if (Find<ContentControl>("WaveHere") is { } here) here.Content = _wave = new Wave(seek, slim: look == Look.Small);
        foreach (var (name, what) in new[] { ("Previous", "previous"), ("PlayPause", "playPause"), ("Next", "next"), ("Favorite", "favorite") })
            if (Find<Button>(name) is { } button)
            {
                Lively(button, () => command(what));
                if (look == Look.Card) button.Focusable = false;
            }
        if (look == Look.Card) _wave!.Focusable = false;
        Root.MouseEnter += (_, _) =>
        {
            _title.Run();
            if (!_state.Looks.Hover || look != Look.Small) return;
            Arrange();
            Motion.To(Find<StackPanel>("Buttons")!, UIElement.OpacityProperty, 1, Motion.Leave, Motion.Even, from: 0);
        };
        Root.MouseLeave += (_, _) => Arrange();
        _volumeSeen.Tick += (_, _) => { _volumeSeen.Stop(); Volume(); };
        Root.MouseRightButtonUp += (_, _) => command("menu");
        Root.MouseWheel += (_, e) =>
        {
            volume(e.Delta / 120.0);
            _volumeSeen.Stop(); // and from the beginning
            _volumeSeen.Start();
            Volume();
        };
    }

    public Grid Root { get; }
    /// <summary>A click there opens NullWave. Without a cover the names do it, but not in the taskbar, where they open the larger player.</summary>
    public bool IsCover(DependencyObject? clicked)
    {
        UIElement opens = Art.Visibility == Visibility.Visible || _look == Look.Small ? Art : Find<StackPanel>("Names")!;
        return clicked is Visual v && (v == opens || opens.IsAncestorOf(v));
    }

    /// <summary>The card without a background: a shadow keeps the words readable on any wallpaper. Not on the line, which is drawn all the time.</summary>
    public bool Bare
    {
        set
        {
            foreach (var name in new[] { "Words", "Time", "Length" })
                Find<FrameworkElement>(name)!.Effect = value ? new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.9 } : null;
        }
    }

    private Grid Art => Find<Grid>("Art")!;
    private Border Picture => Find<Border>("Picture")!;
    private Border Before => Find<Border>("Before")!;

    /// <summary>A soft background under the mouse, a little smaller while pressed.</summary>
    private static void Lively(Button button, Action click)
    {
        var (back, size) = (new SolidColorBrush(Color.FromArgb(1, 0x80, 0x80, 0x80)), new ScaleTransform());
        (button.Background, button.RenderTransform) = (back, size);
        void Look()
        {
            Motion.To(back, Color.FromArgb((byte)(button.IsPressed || button.IsKeyboardFocused ? 0x55 : button.IsMouseOver ? 0x33 : 1), 0x80, 0x80, 0x80), Motion.Fade);
            Resize(size, button.IsPressed ? 0.88 : 1, Motion.Fade);
        }
        button.Click += (_, _) => click();
        button.MouseEnter += (_, _) => Look();
        button.MouseLeave += (_, _) => Look();
        button.IsKeyboardFocusedChanged += (_, _) => Look();
        button.PreviewMouseLeftButtonDown += (_, _) => button.Dispatcher.BeginInvoke(Look); // after it knows that it is pressed
        button.PreviewMouseLeftButtonUp += (_, _) => button.Dispatcher.BeginInvoke(Look);
    }

    private static void Resize(ScaleTransform size, double to, int ms, double? from = null)
    {
        Motion.To(size, ScaleTransform.ScaleXProperty, to, ms, from: from);
        Motion.To(size, ScaleTransform.ScaleYProperty, to, ms, from: from);
    }

    /// <summary>A click or a drag on everything but the buttons and the line. drag: moves the window to this place (null: only asks) and returns where it is.</summary>
    public void Movable(Func<int?, int> drag, Action dropped, Action<bool> click)
    {
        var (pressed, dragging, cover, mouse, start) = (false, false, false, 0, 0);
        Root.MouseLeftButtonDown += (_, e) => (pressed, cover, mouse, start) = (Root.CaptureMouse(), IsCover(e.OriginalSource as DependencyObject), MouseX(), drag(null));
        Root.MouseMove += (_, _) =>
        {
            if (!pressed) return;
            var by = MouseX() - mouse;
            dragging |= Math.Abs(by) > SystemParameters.MinimumHorizontalDragDistance * VisualTreeHelper.GetDpi(Root).DpiScaleX;
            if (dragging) drag(start + by);
        };
        Root.LostMouseCapture += (_, _) =>
        {
            if (dragging) { drag(start + MouseX() - mouse); dropped(); } // WPF leaves out moves that end at the same place of the window
            (pressed, dragging) = (false, false);
        };
        Root.MouseLeftButtonUp += (_, _) =>
        {
            var isClick = pressed && !dragging;
            Root.ReleaseMouseCapture();
            if (isClick) click(cover);
        };
    }

    /// <summary>Everything new from NullWave. Called about once a second while music plays, so what did not change must cost nothing.</summary>
    public void Show(PlayerState state)
    {
        var (newSong, pressed) = (_shown && state.Song != _state.Song, _shown && state.Playing != _state.Playing);
        (_state, _shown) = (state, true);
        var (looks, texts) = (state.Looks, state.Texts);
        _title.Allowed = _artist.Allowed = looks.Scroll && !_still;
        if (newSong && Motion.On && !_still) Dip(); else Names();
        Name("Previous", texts.Previous);
        Name("PlayPause", texts.PlayPause);
        Name("Next", texts.Next);
        Name("Favorite", texts.Favorite);
        if (Find<Button>("Favorite") is { } favorite) favorite.Content = state.Favorite ? "\uE735" : "\uE734";
        if (Find<Button>("PlayPause") is { } play)
        {
            play.Content = state.Playing ? "\uE769" : "\uE768";
            if (pressed) Resize((ScaleTransform)play.RenderTransform, 1, Motion.Come, from: 0.6);
        }
        Art.ToolTip = texts.Open;
        if (_wave != null)
        {
            _wave.Flat = looks.Line != "wave" && _look == Look.Small;
            _wave.Show(state.Progress, state.Playing, state.Length);
        }
        if (Find<TextBlock>("Time") is { } time && Find<TextBlock>("Length") is { } length)
        {
            (time.Text, length.Text) = (Clock(state.Length * state.Progress), Clock(state.Length));
            AutomationProperties.SetName(_wave, $"{time.Text} / {length.Text}"); // the keyboard can reach this line, so a screen reader has to say something
        }
        if (_volumeSeen.IsEnabled && _wave != null) _wave.Level = state.Volume;
        Arrange();
        Colours();
        Turn();
        if (state.Cover != _cover) Change(state.Cover);
    }

    /// <summary>The old cover stays until the new one is read. Not read here: this thread shares its input with the taskbar, and a large picture takes half a second.</summary>
    private async void Change(string? cover)
    {
        _cover = cover;
        var picture = await Task.Run(() => Load(cover));
        if (_cover != cover) return; // the next song was faster
        Before.Background = Picture.Background;
        Picture.Background = picture == null ? new SolidColorBrush(Color.FromArgb(0x33, 0x80, 0x80, 0x80)) : new ImageBrush(picture) { Stretch = Stretch.UniformToFill };
        Motion.To(Before, UIElement.OpacityProperty, 0, Motion.Come, Motion.Even, from: 1);
        Visible(Find<TextBlock>("Note")!, picture == null);
    }

    /// <summary>The names go down to 40% and come back with a small step up. All the way to nothing would look like a flash.</summary>
    private void Dip()
    {
        var names = Find<StackPanel>("Names")!;
        Motion.To(names, UIElement.OpacityProperty, 0.4, Motion.Fade, Motion.Even, done: () =>
        {
            Names();
            Motion.To(names, UIElement.OpacityProperty, 1, Motion.Come, Motion.Even);
            Motion.To(_names, TranslateTransform.YProperty, 0, Motion.Come, from: 6);
        });
    }

    private void Names()
    {
        _title.Text = _state.Title;
        Second();
        if (Find<TextBlock>("UpNext") is not { } next) return;
        next.Text = $"{_state.Texts.UpNext}: {_state.UpNext}";
        Visible(next, !string.IsNullOrEmpty(_state.UpNext));
    }

    /// <summary>The line below the title: the volume while it changes, the words that are sung, or the artist.</summary>
    private void Second()
    {
        var (lyric, volume) = (_look == Look.Song ? null : _state.Lyric, _volumeSeen.IsEnabled);
        var artist = _look != Look.Small || _state.Looks.Artist ? _state.Artist : "";
        var text = volume ? $"{_state.Texts.Volume} {Math.Round(_state.Volume * 100)}%" : artist;
        _artist.Text = text;
        if (lyric != null) _sung.Show(lyric, _state.Playing);
        var place = Find<ContentControl>("ArtistHere")!;
        place.Content = volume || string.IsNullOrEmpty(lyric?.Text) ? _artist : _sung;
        // With the words wanted its room stays between two lines too, else everything would jump up and down.
        place.MinHeight = lyric == null ? 0 : _sung.Rows * Math.Ceiling(place.FontSize * place.FontFamily.LineSpacing);
        Visible(place, lyric != null || !string.IsNullOrEmpty(text));
    }

    /// <summary>The volume was changed, or its time on the line is over.</summary>
    private void Volume()
    {
        if (_wave != null) _wave.Level = _volumeSeen.IsEnabled ? _state.Volume : null;
        Second();
        Arrange();
    }

    /// <summary>Dark text on a light taskbar, white on a dark one.</summary>
    public bool Light { set { _light = value; Colours(); } }

    /// <summary>Nobody can see it just now.</summary>
    public bool Still
    {
        set
        {
            _still = value;
            if (_wave != null) _wave.Still = value;
            foreach (var text in new[] { _title, _artist }) { text.Allowed = _state.Looks.Scroll && !value; if (value) text.Rest(); }
            Turn();
        }
    }

    /// <summary>Which parts are there, and the shape of the cover, from the settings and the song.</summary>
    private void Arrange()
    {
        var (song, looks) = (_state.Progress >= 0, _state.Looks); // radio has no end
        var cover = looks.Cover;
        Visible(Art, cover != "none");
        var size = Art.Width;
        Picture.CornerRadius = Before.CornerRadius = new CornerRadius(cover == "square" ? Math.Max(4, size / 14) : size / 2);
        Find<TextBlock>("Note")!.FontSize = Art.Width * 0.4;
        var hole = Find<Ellipse>("Hole")!;
        hole.Width = hole.Height = size / 5;
        Visible(hole, cover == "record");
        if (Find<FrameworkElement>("Seek") is { } seek) Visible(seek, song && _state.Length > 0);
        if (_look != Look.Small) return;
        Visible(Find<FrameworkElement>("WaveHere")!, _volumeSeen.IsEnabled || (song && looks.Line != "none"));
        Visible(Find<Button>("Favorite")!, looks.Buttons == "favorite");
        Visible(Find<Button>("Previous")!, looks.Buttons is "all" or "favorite");
        Visible(Find<Button>("Next")!, looks.Buttons is "all" or "favorite");
        Visible(Find<StackPanel>("Buttons")!, looks.Buttons != "none" && (!looks.Hover || Root.IsMouseOver));
    }

    /// <summary>The record turns while the music plays, once in 12 seconds. The only movement without an end, so it is stopped with the music and with the window.</summary>
    private void Turn()
    {
        var turn = _state.Looks.Cover == "record" && _state.Playing && Motion.On && !_still;
        if (!turn) Stop();
        if (_state.Looks.Cover != "record") _angle.Angle = 0;
        if (!turn || _turning != null) return;
        var round = new DoubleAnimation(_angle.Angle, _angle.Angle + 360, TimeSpan.FromSeconds(12)) { RepeatBehavior = RepeatBehavior.Forever };
        Timeline.SetDesiredFrameRate(round, 15);
        _angle.ApplyAnimationClock(RotateTransform.AngleProperty, _turning = round.CreateClock());
    }

    /// <summary>The record stays as it lies. Call it before the view goes away too. Ended by its clock: paused, or only taken off, it goes on costing as much as before (measured).</summary>
    public void Stop()
    {
        if (_turning == null) return;
        var angle = _angle.Angle % 360;
        _turning.Controller.Stop();
        _turning.Controller.Remove();
        _turning = null;
        _angle.ApplyAnimationClock(RotateTransform.AngleProperty, null);
        _angle.Angle = angle;
    }

    /// <summary>Text from the taskbar (light or dark), the line as the user chose it. The card on the desktop has a background of its own.</summary>
    private void Colours()
    {
        var text = _light ? Color.FromRgb(0x1A, 0x1A, 0x1A) : Colors.White;
        var colour = Colour(_state.Colour);
        Motion.To(_ink, text, _shown ? Motion.Blend : 0); // not white first on a light taskbar
        _wave?.Colour(Colour(_state.Accent) is { } own && LineColour.Readable((own.R, own.G, own.B), _light) is var seen ? Color.FromRgb(seen.R, seen.G, seen.B) : text);
        Motion.To(_back, (_look == Look.Card ? "none" : _state.Looks.Back) switch
        {
            "cover" when colour is { } c => Color.FromArgb(0x55, c.R, c.G, c.B),
            "card" or "cover" => _light ? Color.FromArgb(0x80, 0xFF, 0xFF, 0xFF) : Color.FromArgb(0x1C, 0xFF, 0xFF, 0xFF),
            _ => Colors.Transparent,
        }, Motion.Blend);
    }

    /// <summary>"#RRGGBB" from NullWave; null when there is none.</summary>
    internal static Color? Colour(string? hex)
    {
        try { return hex == null ? null : (Color)ColorConverter.ConvertFromString(hex); }
        catch (FormatException) { return null; }
    }

    private static string Clock(double seconds)
    {
        var t = TimeSpan.FromSeconds(Math.Max(0, seconds));
        return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t:mm\\:ss}" : $"{t:m\\:ss}";
    }

    private static void Visible(UIElement part, bool visible) => part.Visibility = visible ? Visibility.Visible : Visibility.Collapsed;

    private void Name(string button, string? text)
    {
        if (Find<Button>(button) is not { } b) return;
        b.ToolTip = text;
        AutomationProperties.SetName(b, text ?? "");
    }

    private T? Find<T>(string name) where T : class => Root.FindName(name) as T;

    // Asked from Windows: WPF counts from the window, and that one moves with the mouse.
    private static int MouseX() => GetCursorPos(out var at) ? at.X : 0;
    [StructLayout(LayoutKind.Sequential)] private struct ScreenPoint { public int X, Y; }
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out ScreenPoint at);

    /// <summary>Call off the UI thread. Null: no picture, or a damaged one.</summary>
    private static BitmapImage? Load(string? file)
    {
        if (!File.Exists(file)) return null;
        try
        {
            var picture = new BitmapImage();
            picture.BeginInit();
            picture.CacheOption = BitmapCacheOption.OnLoad; // the file is free again at once
            picture.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            picture.DecodePixelHeight = 220; // the large card at 200%
            picture.UriSource = new Uri(file);
            picture.EndInit();
            picture.Freeze(); // made on another thread
            return picture;
        }
        catch (Exception) // a damaged picture fails in many ways, and ending here would end the player for this run
        {
            return null; // the note is shown
        }
    }
}
