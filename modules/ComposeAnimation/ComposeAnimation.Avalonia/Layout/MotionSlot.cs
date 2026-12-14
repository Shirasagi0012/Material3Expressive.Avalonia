using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Styling;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

/// <summary>One live child. Only a change of LayoutState can start a new transition.</summary>
/// <remarks>
/// Change LayoutState in the same UI turn as the layout inputs. The parent reserves
/// the destination immediately. A new state can redirect a running motion.
/// Unmarked placement changes, including ordinary scrolling, follow native layout.
/// </remarks>
public class MotionSlot : Decorator
{
    /// <summary>
    /// Set on the slot or a common ancestor. A new value marks the next placement
    /// as a transition. A Boolean, enum or immutable layout ID works well.
    /// </summary>
    public static readonly AttachedProperty<object?> LayoutStateProperty =
        AvaloniaProperty.RegisterAttached<MotionSlot, Control, object?>(nameof(LayoutState), inherits: true);

    /// <summary>Returns the effective layout state, including any value inherited from an ancestor.</summary>
    public static object? GetLayoutState(Control owner) => owner.GetValue(LayoutStateProperty);

    /// <summary>Marks the layout change for this control and slots inheriting its state.</summary>
    public static void SetLayoutState(Control owner, object? value) => owner.SetValue(LayoutStateProperty, value);

    /// <inheritdoc cref="LayoutStateProperty"/>
    public object? LayoutState
    {
        get => GetLayoutState(this);
        set => SetLayoutState(this, value);
    }

    public static readonly StyledProperty<IFiniteAnimationSpec<Rect>?> SpecProperty =
        AvaloniaProperty.Register<MotionSlot, IFiniteAnimationSpec<Rect>?>(nameof(Spec));

    /// <summary>Animation for the next destination change. Null selects the default spring.</summary>
    public IFiniteAnimationSpec<Rect>? Spec
    {
        get => GetValue(SpecProperty);
        set => SetValue(SpecProperty, value);
    }

    static MotionSlot()
    {
        AffectsMeasure<MotionSlot>(LayoutStateProperty, Container.SizingProperty);
    }

    private readonly record struct Measurement(Size Constraint, Size Request);

    private readonly BoundsMotion _motion;
    private Measurement _destination;
    private object? _placedState;

    public MotionSlot()
    {
        _motion = new BoundsMotion(this, InvalidateMeasure);
    }

    private bool StateChanged => _motion.Target.HasValue && !Equals(_placedState, LayoutState);

    protected override Size MeasureOverride(Size availableSize)
    {
        try
        {
            return MeasureSlot(availableSize);
        }
        catch
        {
            AbortLayout();
            throw;
        }
    }

    private Size MeasureSlot(Size availableSize)
    {
        if (_motion.IsRunning && !StateChanged)
        {
            if (availableSize == _destination.Constraint)
            {
                // Only the child sees the sample. Sample changes must never
                // feed back into the parent's destination request.
                base.MeasureOverride(_motion.Value!.Value.Size);
                return _destination.Request;
            }
            _motion.Reset();
        }

        // A bounded size container has already accepted both constraints.
        // Its body can follow the live width without a speculative style change.
        if (StateChanged && Container.GetSizing(this) == ContainerSizing.WidthAndHeight &&
            double.IsFinite(availableSize.Width) && double.IsFinite(availableSize.Height))
        {
            base.MeasureOverride(_motion.Value!.Value.Size);
            _destination = new Measurement(availableSize, availableSize);
        }
        else
        {
            _destination = new Measurement(availableSize, base.MeasureOverride(availableSize));
        }
        return _destination.Request;
    }

    // Resolve native margins, alignment and rounding before placing the child.
    protected override Size ArrangeOverride(Size finalSize) => finalSize;

    protected override void ArrangeCore(Rect finalRect)
    {
        try
        {
            base.ArrangeCore(finalRect);
            PlaceChild();
        }
        catch
        {
            AbortLayout();
            throw;
        }
    }

    private void PlaceChild()
    {
        if (!IsVisible || Child is not { } child)
        {
            return;
        }

        var next = LayoutState;
        var frame = _motion.Value ?? Bounds;
        var redirect = StateChanged && frame != Bounds;
        if (redirect)
        {
            // Restore the first display constraint after measuring the destination.
            // A child may retire itself during this call.
            base.MeasureOverride(frame.Size);
            if (_motion.Value == null)
            {
                return;
            }
        }
        else if (_motion.Target != Bounds)
        {
            if (_motion.IsRunning)
            {
                InvalidateMeasure();
            }
            frame = Bounds;
        }

        var padding = UseLayoutRounding
            ? LayoutHelper.RoundLayoutThickness(Padding, LayoutHelper.GetLayoutScale(this))
            : Padding;
        var offset = frame.Position - Bounds.Position;
        child.Arrange(new Rect(frame.Size).Translate(offset).Deflate(padding));

        if (Child == child && IsVisible && this.IsAttachedToVisualTree())
        {
            _placedState = next;
            if (redirect)
            {
                _motion.Approach(Bounds, Spec);
            }
            else if (_motion.Target != Bounds)
            {
                _motion.SnapTo(Bounds);
            }
        }
    }

    private void AbortLayout()
    {
        _motion.Reset();
        _placedState = null;
        // Avalonia marks these passes valid before calling the layout overrides.
        // A failed sample has no placement from which the motion can continue.
        Child?.InvalidateMeasure();
        InvalidateMeasure();
        // The interrupted parent can still cache the previous allocation.
        this.GetVisualParent<Layoutable>()?.InvalidateMeasure();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ChildProperty || change.Property == IsVisibleProperty && !IsVisible)
        {
            _motion.Reset();
            _placedState = null;
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _placedState = null;
        base.OnDetachedFromVisualTree(e);
    }
}
