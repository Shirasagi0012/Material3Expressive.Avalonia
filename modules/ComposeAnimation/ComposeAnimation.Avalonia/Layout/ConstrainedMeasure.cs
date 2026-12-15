using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// A native-layout control that accepts explicit minimum and maximum constraints.
/// Forward MeasureCore and ArrangeCore to <see cref="ConstrainedMeasure"/> and call
/// <see cref="ConstrainedMeasure.Forget"/> on detach. No predictive layout root is needed.
/// </summary>
public interface IConstrainedLayout
{
    /// <summary>
    /// Measure under the effective constraints after margin and local size preferences.
    /// Return a finite, non-negative size. The bridge applies limits and layout rounding.
    /// </summary>
    Size MeasureConstrained(LayoutConstraints constraints);
}

/// <summary>
/// Pass full constraints through Avalonia's size-based measure and arrange calls.
/// Use the Size overload for a return to ordinary native measurement.
/// </summary>
public static class ConstrainedMeasure
{
    private sealed class State
    {
        public LayoutConstraints Requested;
        public LayoutConstraints Effective;
        public Visual? Parent;
        public LookaheadContext? Context;
        public long MembershipEpoch;
        public bool Applied;
    }
    private static readonly ConditionalWeakTable<Control, State> States = new();

    /// <summary>Real full-constraint measurement; rejects controls without the full protocol.</summary>
    public static Size Measure(Control control, LayoutConstraints constraints)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.VerifyAccess();
        if (control is not IConstrainedLayout)
        {
            throw new NotSupportedException($"{control.GetType().Name} does not implement IConstrainedLayout.");
        }
        var root = LookaheadScope.FindParticipatingContext(control);
        root?.VerifyLayoutAllowed();
        var parent = control.GetVisualParent();
        if (!States.TryGetValue(control, out var state) || state.Requested != constraints ||
            state.Parent != parent || state.Context != root || state.MembershipEpoch != (root?.MembershipEpoch ?? 0))
        {
            state = new State
            {
                Requested = constraints,
                Parent = parent,
                Context = root,
                MembershipEpoch = root?.MembershipEpoch ?? 0
            };
            States.Remove(control);
            States.Add(control, state);
            // Avalonia's native cache key contains only the maximum Size, not the minima/mode.
            control.InvalidateMeasure();
            control.InvalidateArrange();
        }
        try
        {
            // An invalidated control must acknowledge this pass even with an unchanged
            // maximum. A previous successful pass cannot validate a skipped MeasureCore.
            if (!control.IsMeasureValid) state.Applied = false;
            control.Measure(constraints.MaxSize);
            if (!state.Applied)
            {
                throw new InvalidOperationException($"{control.GetType().Name} must forward MeasureCore to ConstrainedMeasure.TryMeasureCore.");
            }
            return control.DesiredSize;
        }
        catch
        {
            Forget(control); // A failed Measure must not leave a valid native cache or active constraint mode.
            throw;
        }
    }

    /// <summary>Native maximum-size measurement, clearing any previous full-constraint request.</summary>
    public static Size Measure(Control control, Size available)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.VerifyAccess();
        LookaheadScope.FindParticipatingContext(control)?.VerifyLayoutAllowed();
        Forget(control);
        control.Measure(available);
        return control.DesiredSize;
    }

    /// <summary>
    /// Capable children use the full protocol. Ordinary children
    /// may use native Measure only if no positive minimum would be lost. Their own Avalonia hard
    /// sizes/overflow semantics remain native. Use Measure(control, constraints) to require capability.
    /// </summary>
    public static Size MeasureChild(Control control, LayoutConstraints constraints)
    {
        if (control is IConstrainedLayout)
        {
            return Measure(control, constraints);
        }
        if (constraints.HasMinimum)
        {
            throw new NotSupportedException($"Cannot pass minimum constraints to {control.GetType().Name}. " +
                "Use a full-constraint participant or explicitly loosen the child constraints.");
        }
        return Measure(control, constraints.MaxSize);
    }

    /// <summary>Call at the start of an opted-in control's MeasureCore; false means call base.</summary>
    public static bool TryMeasureCore(Control control, Size available, out Size desired)
    {
        var root = LookaheadScope.FindParticipatingContext(control);
        root?.VerifyLayoutAllowed();
        desired = default;
        if (!TryState(control, root, out var state))
        {
            return false;
        }
        if (available != state.Requested.MaxSize)
        {
            // A native caller changed maximum constraints without using the explicit bridge.
            Forget(control);
            return false;
        }
        state.Applied = false;
        if (!control.IsVisible)
        {
            state.Applied = true;
            return true;
        }
        if (root?.TryPreparationMeasure(control, out var unplaced) == true)
        {
            state.Effective = unplaced.Constraints;
            state.Applied = true;
            desired = unplaced.DesiredSize;
            return true;
        }
        var direct = root?.BeginDirectApproach();
        Exception? failure = null;
        try
        {
            control.ApplyStyling();
            control.ApplyTemplate();
            var margin = Margin(control);
            state.Effective = state.Requested.Deflate(margin).ApplyTo(control);
            var measured = ((IConstrainedLayout)control).MeasureConstrained(state.Effective);
            desired = Desired(control, measured, state.Effective, state.Requested, margin);
            state.Applied = true;
            return true;
        }
        catch (Exception error)
        {
            Forget(control);
            failure = error;
            throw;
        }
        finally
        {
            direct?.EndDirectApproach(failure);
        }
    }

    /// <summary>
    /// Call from ArrangeCore; assign returned bounds to the protected Bounds property when true,
    /// otherwise call base. The callback is the real ArrangeOverride, not a speculative layout.
    /// </summary>
    public static bool TryArrangeCore(Control control, Rect slot, Func<Size, Size> arrange, out Rect bounds)
    {
        var root = LookaheadScope.FindParticipatingContext(control);
        root?.VerifyLayoutAllowed();
        bounds = control.Bounds;
        if (!TryState(control, root, out var state) || !state.Applied)
        {
            return false;
        }
        if (!control.IsVisible)
        {
            return true;
        }
        bounds = ResolveBounds(control, slot, control.DesiredSize, default, state.Effective);
        var direct = root?.BeginDirectApproach();
        Exception? failure = null;
        try
        {
            var actual = arrange(bounds.Size);
            if (actual != bounds.Size)
            {
                throw new InvalidOperationException("Full-constraint ArrangeOverride must return its supplied finalSize.");
            }
            return true;
        }
        catch (Exception error)
        {
            control.InvalidateArrange();
            failure = error;
            throw;
        }
        finally
        {
            direct?.EndDirectApproach(failure);
        }
    }

    /// <summary>Forget constraint mode on detach or an explicit return to native layout.</summary>
    public static void Forget(Control control)
    {
        ArgumentNullException.ThrowIfNull(control);
        control.VerifyAccess();
        if (!States.Remove(control))
        {
            return;
        }
        control.InvalidateMeasure();
        control.InvalidateArrange();
    }

    internal static LayoutConstraints? ActualConstraints(Control control)
        => TryState(control, LookaheadScope.FindParticipatingContext(control), out var state) && state.Applied
            ? state.Effective : null;

    internal static Size Desired(Control control, Size measured, LayoutConstraints effective,
        LayoutConstraints incoming, Thickness margin, bool? hasLayoutFootprint = null)
    {
        if (!(hasLayoutFootprint ?? LookaheadPolicyRuntime.HasLayoutFootprint(control)))
        {
            return default;
        }
        if (!double.IsFinite(measured.Width) || !double.IsFinite(measured.Height) || measured.Width < 0 || measured.Height < 0)
        {
            throw new InvalidOperationException("A full-constraint policy must return a finite non-negative size.");
        }
        var size = effective.Constrain(measured);
        if (control.UseLayoutRounding)
        {
            size = LayoutHelper.RoundLayoutSizeUp(size, LayoutHelper.GetLayoutScale(control));
        }
        // DIP constraints take precedence if a fixed fractional size lies between physical pixels.
        return incoming.Constrain(effective.Constrain(size).Inflate(margin));
    }

    internal static bool IsSizeInput(AvaloniaProperty p) =>
        p == Control.WidthProperty || p == Control.HeightProperty || p == Control.MinWidthProperty ||
        p == Control.MaxWidthProperty || p == Control.MinHeightProperty || p == Control.MaxHeightProperty ||
        p == Control.MarginProperty || p == Control.IsVisibleProperty || p == Control.UseLayoutRoundingProperty;

    internal static Size NativeDesired(Control control, Size measured, Size available, Thickness margin)
    {
        var desired = LayoutHelper.ApplyLayoutConstraints(control, measured);
        if (control.UseLayoutRounding)
            desired = LayoutHelper.RoundLayoutSizeUp(desired, LayoutHelper.GetLayoutScale(control));
        return desired.Inflate(margin).Constrain(available);
    }

    // Match Decorator's physical, parent-rounded inset on both layout passes.
    internal static Thickness Padding(Decorator owner)
    {
        var padding = owner.Padding;
        ValidatePadding(padding);
        return owner.UseLayoutRounding
            ? LayoutHelper.RoundLayoutThickness(padding, LayoutHelper.GetLayoutScale(owner)) : padding;
    }

    internal static void ValidatePadding(Thickness padding)
    {
        if (!double.IsFinite(padding.Left) || !double.IsFinite(padding.Top) ||
            !double.IsFinite(padding.Right) || !double.IsFinite(padding.Bottom) ||
            padding.Left < 0 || padding.Top < 0 || padding.Right < 0 || padding.Bottom < 0)
            throw new ArgumentOutOfRangeException(nameof(padding));
    }

    // Both passes use the same inset and constraints. Native maximum-only measurement
    // clears any earlier request for minimum constraints on the content.
    internal static Size MeasureContent(Decorator owner, LayoutConstraints constraints,
        Func<Control, LayoutConstraints, Size> measure)
    {
        var padding = Padding(owner);
        var inner = constraints.Deflate(padding);
        var desired = owner.Child is { } child ? measure(child, inner) : inner.MinSize;
        return constraints.Constrain(desired.Inflate(padding));
    }

    internal static Size MeasureContent(Decorator owner, Size available)
        => MeasureContent(owner, LayoutConstraints.AtMost(available),
            static (child, inner) => Measure(child, inner.MaxSize));

    internal static Thickness Margin(Control control) => control.UseLayoutRounding
        ? LayoutHelper.RoundLayoutThickness(control.Margin, LayoutHelper.GetLayoutScale(control)) : control.Margin;

    // Shared geometry for policies whose ArrangeOverride returns its supplied size.
    // Actual placement passes use the real DesiredSize; target passes use independent results.
    internal static Rect ResolveBounds(Control control, Rect slot, Size desiredSize, Point parentOrigin,
        LayoutConstraints? constraints, bool? hasLayoutFootprint = null)
    {
        if (!(hasLayoutFootprint ?? LookaheadPolicyRuntime.HasLayoutFootprint(control)))
        {
            // The slot already includes the parent origin in the target pass.
            return new Rect(slot.TopLeft, default(Size));
        }
        var margin = Margin(control);
        var available = slot.Size.Deflate(margin);
        var size = available;
        if (control.HorizontalAlignment != HorizontalAlignment.Stretch)
        {
            size = size.WithWidth(Math.Min(size.Width, Math.Max(0, desiredSize.Width - margin.Left - margin.Right)));
        }
        if (control.VerticalAlignment != VerticalAlignment.Stretch)
        {
            size = size.WithHeight(Math.Min(size.Height, Math.Max(0, desiredSize.Height - margin.Top - margin.Bottom)));
        }
        size = constraints?.Constrain(size) ?? LayoutHelper.ApplyLayoutConstraints(control, size);
        if (control.UseLayoutRounding)
        {
            size = LayoutHelper.RoundLayoutSizeUp(size, LayoutHelper.GetLayoutScale(control));
            if (constraints is { } full)
            {
                size = full.Constrain(size);
            }
            available = LayoutHelper.RoundLayoutSizeUp(available, LayoutHelper.GetLayoutScale(control));
        }
        var x = slot.X + control.Margin.Left;
        var y = slot.Y + control.Margin.Top;
        x += control.HorizontalAlignment switch
        {
            HorizontalAlignment.Left => 0,
            HorizontalAlignment.Right => available.Width - size.Width,
            _ => (available.Width - size.Width) / 2
        };
        y += control.VerticalAlignment switch
        {
            VerticalAlignment.Top => 0,
            VerticalAlignment.Bottom => available.Height - size.Height,
            _ => (available.Height - size.Height) / 2
        };
        var position = new Point(x, y);
        if (control.UseLayoutRounding)
        {
            // Avalonia rounds each child's local placement before accumulating ancestor
            // offsets. Rounding a root-space coordinate would be wrong below an unrounded parent.
            var local = position - parentOrigin;
            var rounded = LayoutHelper.RoundLayoutPoint(new Point(local.X, local.Y), LayoutHelper.GetLayoutScale(control));
            position = parentOrigin + new Vector(rounded.X, rounded.Y);
        }
        return new Rect(position, size);
    }

    private static bool TryState(Control control, LookaheadContext? root, out State state)
    {
        if (!States.TryGetValue(control, out state!))
        {
            return false;
        }
        if (state.Parent == control.GetVisualParent() && state.Context == root &&
            state.MembershipEpoch == (root?.MembershipEpoch ?? 0))
        {
            return true;
        }
        Forget(control);
        return false;
    }
}
