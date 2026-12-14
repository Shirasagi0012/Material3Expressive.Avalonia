# Animate native layout

Use a slot when the same child stays under the same parent. The parent chooses the destination with ordinary Avalonia layout. Only the child inside the slot moves and remeasures. The parent can be a `Grid`, `StackPanel`, `WrapPanel` or a custom panel.

[Initialize the window](../README.md#set-up-the-window) once. The examples use `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"`.

## Move a card between columns

Wrap the moving control in `MotionSlot`. Put the parent's placement properties on the wrapper. Bind `LayoutState` to the same state that selects the layout.

```xml
<Grid ColumnDefinitions="144,*" Height="120">
    <ca:MotionSlot Grid.Column="{Binding Column}" LayoutState="{Binding Column}">
        <Border Background="#364963" CornerRadius="12" Padding="12">
            <TextBlock Text="{Binding Description}" TextWrapping="Wrap" />
        </Border>
    </ca:MotionSlot>
</Grid>
```

Change `Column` from 0 to 1 and back. The parent reserves the new column immediately. The border travels from its displayed position and the text wraps at the displayed width. A new destination retains the current position and velocity.

For several slots, put `ca:MotionSlot.LayoutState="{Binding Expanded}"` on a common ancestor. Change the state in the same UI turn as the layout inputs. A Boolean, enum or immutable ID works well. Each slot compares it with the value at its previous placement. The first placement and ordinary changes with equal state take effect immediately. A resize or scroll alone does not start a run.

Set `Spec` on the slot to choose the next run's curve. For example, use `<ca:MotionSlot.Spec><ca:RectTweenSpec Duration="0:0:0.3" /></ca:MotionSlot.Spec>`. The default is a spring. Replacing the child or detaching the slot discards its previous origin.

[Open the card example](../../../Catalog/Demos/Motion/SlotDemo.axaml).

### What is measured

The slot stores the parent's offer and the child's destination request. A natural-size transition can measure once for the destination and again at the first displayed size. While the offer is stable, subsequent frames reuse the destination request and measure live content at the displayed size. Changes to the child's natural size during a run are reconciled at rest. Change `LayoutState` as well to retarget immediately.

A child with explicit `Width` or `Height` can keep that size even when its slot is smaller. Use stretch alignment and let the panel assign the dimension that should reflow. For a cell with both dimensions determined by the parent, `Container.Sizing="WidthAndHeight"` on the slot lets the body follow the sample without probing a second container-query width. This setting changes the sizing contract. Leave it unset for natural content.

Native clipping, z-order and coordinates still apply. The child can extend beyond its destination slot while moving. Clipping the slot can hide the trajectory. Put a clip on the moving child to crop its own contents. Moving an ancestor also moves the local coordinate system. Independent slots do not predict each other's final positions.

- For siblings that should move with the changing size of one child, use [AnimatedContentSize](animated-content-size.md).
- For different views, use [Sheet](sheet.md) or [SharedTransition](shared-transition.md).
- For synchronized nested destinations or a move between predictive parents, see [AnimatedBounds](animated-bounds.md).

## Reorder items

Use `MotionItemsControl` for a non-virtualized collection of data items. Keep the existing data template. Each generated container owns a slot, so it sees the change of position assigned by the items panel.

```xml
<ca:MotionItemsControl ItemsSource="{Binding Songs}">
    <ItemsControl.ItemTemplate>
        <DataTemplate>
            <TextBlock Text="{ReflectionBinding Title}" Margin="12,6" />
        </DataTemplate>
    </ItemsControl.ItemTemplate>
</ca:MotionItemsControl>
```

A surviving container animates when its index changes. A newly constructed container starts at its destination. Avalonia can recreate the item passed to a collection move while retaining the neighbors that shift to fill its place. There is no match by data equality, item key or recycled visual. An item supplied as a `Control` keeps its own container behavior.

Use a `ControlTheme` targeting `ca:MotionSlot` as the `ItemContainerTheme` to set the animation spec. A slot inside the data template alone cannot observe an ancestor container moving. For a list whose panel handles virtualization, keep that panel's own placement logic.

[Open the wrap panel example](../../../Catalog/Demos/Motion/ItemsDemo.axaml).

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

Use `ConstraintBox` to stack children in a shared slot. Its default behavior consumes the box's minima and offers maximum sizes to children. Set `PropagateMinConstraints` to pass a positive minimum through controls that implement `IConstrainedLayout`. This works in native layout without a predictive root.

In a custom parent, `ConstrainedMeasure.MeasureChild(child, constraints)` preserves all four bounds. Use `ConstrainedMeasure.Measure(child, availableSize)` to return to ordinary maximum-size measurement, including when the maximum is unchanged. A native control that cannot accept a minimum requires an explicit decision to loosen it. See the [custom layout guide](../advanced/custom-lookahead-containers.md) for the full protocol.
