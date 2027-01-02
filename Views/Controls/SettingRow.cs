using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;

namespace NullWave.Views.Controls;

/// <summary>
/// One setting: title and description on the left, its control (the content) on the right. The look is in ControlStyles.axaml;
/// the class "sub" is a smaller row for a choice that belongs to the setting above it.
/// </summary>
public sealed class SettingRow : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Title));
    public static readonly StyledProperty<string?> DescriptionProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Description));
    public static readonly StyledProperty<string?> HelpProperty = AvaloniaProperty.Register<SettingRow, string?>(nameof(Help));

    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string? Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    /// <summary>A longer text behind a "?" beside the title.</summary>
    public string? Help { get => GetValue(HelpProperty); set => SetValue(HelpProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        // For screen readers. AccessibleNames looks for a title beside the control and cannot see one inside a template.
        if (change.Property == ContentProperty && change.NewValue is Control control && !control.IsSet(AutomationProperties.NameProperty))
            control.Bind(AutomationProperties.NameProperty, this.GetObservable(TitleProperty), BindingPriority.Style);
    }
}
