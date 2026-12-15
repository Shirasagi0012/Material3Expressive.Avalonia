using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using ComposeAnimation;
using ComposeAnimation.Runtime;

namespace Catalog.Demos.Motion;

// Both children use native layout. Only the first needs the frame clock.
// The second reads the slider's fraction, so it can scrub in either direction.
public sealed class TrackPanel : Panel
{
    public static readonly StyledProperty<double> FractionProperty =
        AvaloniaProperty.Register<TrackPanel, double>(nameof(Fraction));
    public static readonly StyledProperty<bool> ExpandedProperty =
        AvaloniaProperty.Register<TrackPanel, bool>(nameof(Expanded));

    public double Fraction
    {
        get => GetValue(FractionProperty);
        set => SetValue(FractionProperty, value);
    }

    public bool Expanded
    {
        get => GetValue(ExpandedProperty);
        set => SetValue(ExpandedProperty, value);
    }

    private static readonly TweenSpec<Rect> Slide = new(TimeSpan.FromMilliseconds(560), easing: new LinearEasing());
    private static readonly Rect Start = new(0, 20, 104, 48);
    private readonly BoundsMotion _timed;
    private readonly BoundsTracker _scrub = new();

    static TrackPanel() => AffectsArrange<TrackPanel>(ExpandedProperty, FractionProperty);

    public TrackPanel()
    {
        _timed = new BoundsMotion(this);
        _scrub.Approach(Start, 1);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var end = new Rect(finalSize.Width - 220, 4, 220, 80);
        Children[0].Arrange(_timed.Approach(Expanded ? end : Start, Slide));
        var sample = _scrub.Approach(end, Fraction, Slide);
        Children[1].Arrange(sample.Translate(new Vector(0, 112)));
        return finalSize;
    }
}
