using Avalonia;
using Avalonia.Layout;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>ContentScale policies used by SharedBounds in ScaleToBounds mode.</summary>
public enum SharedContentScale { FillWidth, FillHeight, FillBounds, Fit, Crop, Inside, None }

/// <summary>How the live capture surface follows a shared rectangle.</summary>
public enum SharedBoundsResizeMode
{
    /// <summary>Keep the endpoint at its native size and scale its capture in the overlay.</summary>
    ScaleToBounds,
    /// <summary>Lay out the live content at each sampled size while the endpoint reserves its destination.</summary>
    RemeasureToBounds
}

/// <summary>
/// Shares animated bounds while both sides keep their own content. Source fades out and target
/// fades in inside the same Runtime rectangle. Fade and bounds may use different specs; the
/// session waits for both.
/// </summary>
public partial class SharedBounds : SharedTransitionContent
{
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

    public static readonly StyledProperty<SharedBoundsResizeMode> ResizeModeProperty =
        AvaloniaProperty.Register<SharedBounds, SharedBoundsResizeMode>(nameof(ResizeMode),
            validate: mode => Enum.IsDefined(mode));

    /// <summary>
    /// RemeasureToBounds accepts ordinary Avalonia content. In an explicit lookahead domain,
    /// the domain supplies the destination and the direct content must participate in prediction.
    /// </summary>
    public SharedBoundsResizeMode ResizeMode
    {
        get => GetValue(ResizeModeProperty);
        set => SetValue(ResizeModeProperty, value);
    }

    private bool CanPassConstraints =>
        Content is IConstrainedLayout && ContentTemplate is null &&
        Padding == default && BorderThickness == default &&
        HorizontalContentAlignment == HorizontalAlignment.Stretch &&
        VerticalContentAlignment == VerticalAlignment.Stretch;

    static SharedBounds() => AffectsMeasure<SharedBounds>(ResizeModeProperty);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentScaleProperty || change.Property == ScaleAlignmentProperty ||
            change.Property == FlowDirectionProperty)
            SharedHost?.Overlay?.InvalidateVisual();
        if (change.Property == ResizeModeProperty && Participant is { } participant && SharedHost?.Scope is { } scope)
        {
            // The endpoint can belong to a scale-only session with no live flight.
            scope.Sessions.FirstOrDefault(session => session.Uses(participant))?.Cancel(SharedSessionEndReason.Cancelled);
        }
    }

    protected override Size MeasureOverride(Size availableSize) =>
        MeasureContent(LayoutConstraints.AtMost(availableSize).ApplyTo(this), passConstraints: false);

    Size IConstrainedLayout.MeasureConstrained(LayoutConstraints constraints) =>
        MeasureContent(constraints, passConstraints: true);

    private Size MeasureContent(LayoutConstraints constraints, bool passConstraints)
    {
        try
        {
            if (Context != null)
            {
                return MeasurePredictedContent(constraints);
            }

            // ContentPresenter handles native templates, alignment and chrome. Only
            // forward positive minima through a transparent, constrained path.
            var propagate = passConstraints && Remeasures && CanPassConstraints;
            Size MeasureLayer(LayoutConstraints size) => propagate
                ? ConstrainedMeasure.Measure(Suppress!, size)
                : ConstrainedMeasure.Measure(Suppress!, size.MaxSize);

            if (_flight is not { } flight)
            {
                return MeasureLayer(constraints);
            }

            // A fixed slot needs no terminal probe. With intrinsic content the
            // in-flight DesiredSize alone cannot reveal a new destination.
            var destination = constraints.HasFixedWidth && constraints.HasFixedHeight
                ? constraints.MaxSize
                : MeasureLayer(constraints);
            MeasureLayer(LayoutConstraints.Fixed(flight.Bounds.Size));
            return destination;
        }
        catch (Exception error)
        {
            FailFlight(error);
            throw;
        }
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        try
        {
            if (Context is { } root)
            {
                return ArrangePredictedContent(root, finalSize);
            }
            // A native flight needs this endpoint's committed Bounds in ArrangeCore.
            return _flight == null ? base.ArrangeOverride(finalSize) : finalSize;
        }
        catch (Exception error)
        {
            // Record a failed session before the constrained bridge rolls back
            // the prediction and cancels remaining approach motion.
            FailFlight(error);
            throw;
        }
    }

    protected override Size MeasureCore(Size availableSize) =>
        ConstrainedMeasure.TryMeasureCore(this, availableSize, out var desired) ? desired : base.MeasureCore(availableSize);

    protected override void ArrangeCore(Rect finalRect)
    {
        if (ConstrainedMeasure.TryArrangeCore(this, finalRect, ArrangeOverride, out var bounds))
        {
            Bounds = bounds;
        }
        else
        {
            base.ArrangeCore(finalRect);
        }
        if (_flight is { Context: null } native)
        {
            try
            {
                Suppress!.Arrange(NativeSlot(native.Bounds));
            }
            catch (Exception error)
            {
                FailFlight(error);
                throw;
            }
        }
    }

    private Rect NativeSlot(Rect bounds)
    {
        // An ancestor may still be committing its own arrangement. LayoutCompleted
        // compares this slot again once the host is valid.
        var origin = SharedLayoutBounds.ReadLayout(this, SharedHost!)?.TopLeft ?? default;
        return new Rect(bounds.TopLeft - (Vector)origin, bounds.Size);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        ConstrainedMeasure.Forget(this);
        base.OnDetachedFromVisualTree(e);
    }

    internal override Rect? ReadLayoutBounds()
    {
        if (Context is not { } root)
        {
            // The capture is moving. The outer endpoint still holds the resting layout.
            return Remeasures && SharedHost is { } host
                ? SharedLayoutBounds.ReadLayout(this, host)
                : base.ReadLayoutBounds();
        }
        return ReadPredictedBounds(root);
    }
}
