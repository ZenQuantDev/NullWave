using System;
using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace NullWave.Views;

public partial class ConfirmDialog : Window
{
    /// <summary>How long Yes must be held in hold-to-confirm mode.</summary>
    public static readonly TimeSpan HoldTime = TimeSpan.FromMilliseconds(800);

    private readonly bool _hold;
    private readonly Stopwatch _held = new();
    private DispatcherTimer? _timer;

    public ConfirmDialog() { InitializeComponent(); }

    /// <param name="holdToConfirm">For actions that cannot be undone: Yes has to be held (mouse, or Space/Enter) for <see cref="HoldTime"/>.</param>
    public ConfirmDialog(string title, string message, bool holdToConfirm = false)
    {
        InitializeComponent();
        Title = $"NullWave - {title}";
        MessageText.Text = message;
        _hold = holdToConfirm;
        HoldHint.IsVisible = holdToConfirm;
        if (!holdToConfirm) return;
        // Focus on No, so a stray Enter cannot confirm; Yes is never the default.
        NoButton.IsDefault = true;
        YesButton.AddHandler(PointerPressedEvent, (_, e) => { if (e.GetCurrentPoint(YesButton).Properties.IsLeftButtonPressed) StartHold(); }, RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        YesButton.AddHandler(PointerReleasedEvent, (_, _) => CancelHold(), RoutingStrategies.Tunnel | RoutingStrategies.Bubble, true);
        YesButton.PointerCaptureLost += (_, _) => CancelHold();
        YesButton.AddHandler(KeyDownEvent, OnYesKeyDown, RoutingStrategies.Tunnel);
        YesButton.AddHandler(KeyUpEvent, (_, e) => { if (e.Key is Key.Space or Key.Enter) { CancelHold(); e.Handled = true; } }, RoutingStrategies.Tunnel);
        YesButton.LostFocus += (_, _) => CancelHold();
    }

    /// <summary>What was typed, after <see cref="AskPassword"/>.</summary>
    public string Password => PasswordBox.Text ?? "";

    /// <summary>Adds a tick box under the message (for choices that belong to this confirmation); read it back with <see cref="IsOptionChecked"/>.</summary>
    public ConfirmDialog AddOption(string label, bool isChecked)
    {
        OptionsPanel.Children.Add(new CheckBox { Content = new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap }, IsChecked = isChecked });
        OptionsPanel.IsVisible = true;
        return this;
    }

    /// <summary>Whether the tick box added as number <paramref name="index"/> (0 = first) was ticked when the dialog closed.</summary>
    public bool IsOptionChecked(int index) => OptionsPanel.Children[index] is CheckBox { IsChecked: true };

    /// <summary>For a Yes that deletes nothing: the accent button instead of the red one.</summary>
    public ConfirmDialog Safe()
    {
        YesButton.Classes.Remove("danger");
        YesButton.Classes.Add("primary");
        return this;
    }

    /// <summary>Adds a password box to the question.</summary>
    public ConfirmDialog AskPassword()
    {
        PasswordBox.IsVisible = true;
        YesButton.IsDefault = true; // Enter in the box confirms
        Opened += (_, _) => PasswordBox.Focus();
        return this;
    }

    private void OnYesKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key is not (Key.Space or Key.Enter)) return;
        e.Handled = true;               // the button's own click must not fire
        StartHold();             // a key repeat finds the timer already running
    }

    private void StartHold()
    {
        if (_timer != null) return;
        _held.Restart();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) =>
        {
            var p = Math.Min(1.0, _held.Elapsed.TotalMilliseconds / HoldTime.TotalMilliseconds);
            HoldFill.Width = YesButton.Bounds.Width * p;
            if (p >= 1.0) { CancelHold(); Close(true); }
        };
        _timer.Start();
    }

    private void CancelHold()
    {
        _timer?.Stop();
        _timer = null;
        _held.Reset();
        HoldFill.Width = 0;
    }

    private void OnYes(object? sender, RoutedEventArgs e) { if (!_hold) Close(true); }
    private void OnNo(object? sender, RoutedEventArgs e) => Close(false);
}
