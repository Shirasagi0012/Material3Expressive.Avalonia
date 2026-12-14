using Avalonia;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>ContentScale policies used by SharedBounds in ScaleToBounds mode.</summary>
public enum SharedContentScale { FillWidth, FillHeight, FillBounds, Fit, Crop, Inside, None }

/// <summary>
/// Shares animated bounds while both sides keep their own content. Source fades out and target
/// fades in inside the same Runtime rectangle. Fade and bounds may use different specs; the
/// session waits for both.
/// </summary>
public partial class SharedBounds : SharedTransitionContent
{
    private LookaheadEntry? _lookaheadEntry;

    public static readonly StyledProperty<SharedContentScale> ContentScaleProperty =
        AvaloniaProperty.Register<SharedBounds, SharedContentScale>(nameof(ContentScale),
            SharedContentScale.FillWidth, validate: value => Enum.IsDefined(value));

    public static readonly StyledProperty<VisibilityAlignment> ScaleAlignmentProperty =
        AvaloniaProperty.Register<SharedBounds, VisibilityAlignment>(nameof(ScaleAlignment),
            VisibilityAlignment.Center, validate: value => Enum.IsDefined(value));

    /// <summary>Scale each participant from its own content size. FillBounds restores legacy stretching.</summary>
    public SharedContentScale ContentScale { get => GetValue(ContentScaleProperty); set => SetValue(ContentScaleProperty, value); }

    /// <summary>Place the scaled content within the shared rectangle. Start and End follow the endpoint.</summary>
    public VisibilityAlignment ScaleAlignment { get => GetValue(ScaleAlignmentProperty); set => SetValue(ScaleAlignmentProperty, value); }

    // SkipToLookaheadSizeNode measures with resting constraints and aligns the rounded
    // layer. Drawing uses the original scale, including its fractional trailing edge.
    internal Rect ContentRect(Rect bounds, Size content, double density)
    {
        if (Remeasures || ContentScale == SharedContentScale.FillBounds || content.Width <= 0 || content.Height <= 0)
            return bounds;
        var width = bounds.Width / content.Width;
        var height = bounds.Height / content.Height;
        var scale = ContentScale switch
        {
            SharedContentScale.FillWidth => width,
            SharedContentScale.FillHeight => height,
            SharedContentScale.Fit => Math.Min(width, height),
            SharedContentScale.Crop => Math.Max(width, height),
            SharedContentScale.Inside => Math.Min(1, Math.Min(width, height)),
            _ => 1
        };
        var scaled = content * scale;
        double Rounded(double dip) => Math.Floor(dip * density + .5) / density;
        var size = new Size(Rounded(scaled.Width), Rounded(scaled.Height));
        var offset = ScaleAlignment.Align(size, bounds.Size, FlowDirection, density);
        return new Rect(bounds.TopLeft + (Vector)offset, scaled);
    }

    public static readonly StyledProperty<IFiniteAnimationSpec<double>> FadeSpecProperty =
        AvaloniaProperty.Register<SharedBounds, IFiniteAnimationSpec<double>>(nameof(FadeSpec),
            new SpringSpec<double>(), validate: value => value is not null);

    public IFiniteAnimationSpec<double> FadeSpec
    {
        get => GetValue(FadeSpecProperty);
        set => SetValue(FadeSpecProperty, value);
    }

    internal override SharedContentKind Kind => SharedContentKind.Bounds;
}
