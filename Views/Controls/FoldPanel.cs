using System;
using Avalonia;
using Avalonia.Controls;

namespace NullWave.Views.Controls;

/// <summary>Shows or hides its child by growing and shrinking to the child's real height, so the rows below slide along.
/// The speed is a transition on <see cref="Fraction"/> in the style; without one it switches at once.</summary>
public sealed class FoldPanel : Decorator
{
    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<FoldPanel, bool>(nameof(IsOpen), true);
    /// <summary>How much of the child shows, from 0 to 1.</summary>
    public static readonly StyledProperty<double> FractionProperty = AvaloniaProperty.Register<FoldPanel, double>(nameof(Fraction), 1);

    static FoldPanel()
    {
        ClipToBoundsProperty.OverrideDefaultValue<FoldPanel>(true);
        AffectsMeasure<FoldPanel>(FractionProperty);
    }

    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    public double Fraction { get => GetValue(FractionProperty); set => SetValue(FractionProperty, value); }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsOpenProperty) Fraction = IsOpen ? 1 : 0;
        else if (change.Property == FractionProperty || change.Property == ChildProperty)
        {
            if (Child == null) return;
            Child.IsVisible = Fraction > 0; // a folded row must not take the keyboard focus
            Child.Opacity = Math.Clamp(Fraction, 0, 1);
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is not { IsVisible: true } child) return default;
        child.Measure(availableSize.WithHeight(double.PositiveInfinity));
        return child.DesiredSize.WithHeight(child.DesiredSize.Height * Math.Clamp(Fraction, 0, 1));
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(0, 0, finalSize.Width, Child.DesiredSize.Height));
        return finalSize;
    }
}
