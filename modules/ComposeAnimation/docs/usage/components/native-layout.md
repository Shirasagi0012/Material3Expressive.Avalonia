# Animate native layout

Use `BoundsMotion` or `BoundsTracker` to animate rectangles computed in a custom panel, and `ConstraintBox` / `ConstrainedMeasure` to pass four-bound minimum and maximum constraints in native Avalonia layout.

[Initialize the window](../README.md#set-up-the-window) once.

## Animate a computed rectangle

A custom panel already knows its destination. Keep one `BoundsMotion` per moving rectangle and call `Approach` from layout. The owner supplies the frame clock. By default each sample requests another arrange.

```csharp
public sealed class IndicatorPanel : Panel
{
    private readonly BoundsMotion _indicator;

    public IndicatorPanel()
    {
        _indicator = new BoundsMotion(this);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var width = finalSize.Width / 3;
        var target = new Rect(finalSize.Width - width, 0, width, finalSize.Height);
        Children[0].Arrange(_indicator.Approach(target));
        return finalSize;
    }
}
```

The first call returns the destination. Passing the same destination on later frames reads the current sample. `Value` exposes the displayed rectangle and `Target` the requested destination. Both are null before placement. Pass a finite spec as the second argument to change the curve on the next destination change. Use `SnapTo(target)` to settle immediately, even if the same target is already in flight. `Reset()` forgets the origin. Visual detachment resets the motion. A scope rebuild with the owner still mounted redirects from its current value and velocity, so a fixed-duration spec can take its full duration again. Dispose a motion when its lifetime is shorter than the owner's.

For a renderer or a control that must also remeasure, supply the appropriate callback, for example `new BoundsMotion(this, InvalidateMeasure)`. The callback can run synchronously. Use it to request work and avoid forcing layout inside it.

- For siblings that should move with the changing size of one child, use [AnimatedContentSize](animated-content-size.md).
- For enter/exit visibility or replacing content, use [AnimatedVisibility](animated-visibility.md) or [AnimatedContent](animated-content.md).

### Drive the timeline yourself

`ComposeAnimation.Runtime.BoundsTracker` requests no frames. Supply a fraction in the closed interval from 0 to 1. This suits playback, a navigation gesture or several panes sharing one clock.

```csharp
var tracker = new BoundsTracker();
tracker.Approach(start, 1);
var halfway = tracker.Approach(end, .5, spec);
var reversed = tracker.Approach(end, .25, spec);
```

The fraction samples the chosen animation's duration. Use a linear tween for a linear mapping. Pass a stable spec instance between samples. On a changed destination, position and size take new origins independently from their last displayed values. Start a new timeline at zero when redirecting. `Reset()` clears both origins. The `PixelRect` overload samples time at float precision and rounds all four edges for pixel-based layout. Keep one unit system per tracker.

[Compare a clock and a slider in one panel](../../../Catalog/Demos/Motion/TrackPanel.cs).

## Pass minimum constraints

Use `ConstraintBox` to stack children in a shared slot. Its default behavior consumes the box's minima and offers maximum sizes to children. Set `PropagateMinConstraints` to pass a positive minimum through controls that implement `IConstrainedLayout`.

In a custom parent, `ConstrainedMeasure.MeasureChild(child, constraints)` preserves all four bounds. Use `ConstrainedMeasure.Measure(child, availableSize)` to return to ordinary maximum-size measurement, including when the maximum is unchanged. A native control that cannot accept a minimum requires an explicit decision to loosen it. Controls implementing `IConstrainedLayout` forward `MeasureCore`, `ArrangeCore`, and `OnDetachedFromVisualTree` to `ConstrainedMeasure.TryMeasureCore`, `TryArrangeCore`, and `Forget`.
