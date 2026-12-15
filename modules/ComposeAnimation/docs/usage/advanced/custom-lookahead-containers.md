# Custom predictive layouts

Use a custom policy when a live layout decision depends on where a child **will** be after its ancestors finish changing size or position. For example, a panel can draw a destination outline while a card is still moving towards it. This experimental API lives in `ComposeAnimation.Avalonia`, in the `ComposeAnimation` namespace.

## Choose the prediction boundary

Place one `LookaheadRoot` around the smallest subtree that needs a common destination. It fills a finite viewport. Give it an explicit width or height on any axis that its parent measures with infinity. Put padding inside the root. If the final arranged viewport differs from the offered size, the root updates both prediction and live layout for that viewport.

The root measures and places the declared target tree before it runs live child layout. Each parent on a predictive path must know how to lay out its participating children. Use `LookaheadBoundary` to end the path at an existing native subtree. Only the boundary belongs to the outer snapshot. An explicit root inside its content can own an independent prediction.

Choose how that boundary treats its native content.

- By default the boundary measures the native child under destination constraints and keeps its destination slot during approach. Use this when the child contributes its natural size. `ContentAlignment` positions the destination slot within the current allocation.
- Set `Reflow="True"` when the **target width and height are both fixed**, for example by `AnimatedBounds.TargetSize` or `context.Measure(child, LayoutConstraints.Fixed(size))`. Prediction uses the allocation directly without probing the native subtree. During live layout the child receives the current space inside the boundary's padding and can rewrap as the animation runs. `ContentAlignment` has no effect in this mode. A finite maximum alone leaves the size undecided and cannot support reflow.

A native non-panel leaf with finite `Width` and `Height` can be treated as opaque under zero minimum constraints. Wrap content-dependent controls, panels and ordinary children that need positive minimum constraints in a boundary. Ordinary native hard sizes may overflow a small viewport.

| Base | Children | Customization |
| --- | --- | --- |
| `LookaheadDecorator` | `Child` | Implement the single-child policy, including any padding. |
| `LookaheadPanel` | `Children` | The base observes collection changes. |
| `LookaheadControl` | None by default | Maintain `LogicalChildren` and `VisualChildren`, then override `LookaheadChildren` with the participating children. |

All three bases handle measure and arrange forwarding and protocol cleanup. A standalone instance outside a root runs ordinary native layout. It creates no prediction.

## A one-method policy

This decorator passes the available space inside its padding to a single child. The child can be smaller than that space. The decorator still honors the minimum size its parent requested.

```csharp
using Avalonia;
using ComposeAnimation;

namespace Example;

public sealed class InsetBox : LookaheadDecorator
{
    protected override LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        var padding = Padding;
        if (Child is not { } child)
        {
            return context.Layout(constraints.Constrain(default(Size).Inflate(padding)));
        }

        var content = context.Measure(child, constraints.Deflate(padding).Loosen());
        var size = constraints.Constrain(content.DesiredSize.Inflate(padding));
        return context.Layout(size, placement =>
        {
            var slot = new Rect(placement.FinalSize).Deflate(padding);
            placement.Arrange(content, slot);
        });
    }
}
```

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
             xmlns:local="using:Example">
    <ca:LookaheadRoot Width="320" Height="72">
        <local:InsetBox Padding="16,8">
            <ca:LookaheadBoundary>
                <TextBlock Text="An existing Avalonia view" />
            </ca:LookaheadBoundary>
        </local:InsetBox>
    </ca:LookaheadRoot>
</UserControl>
```

`MeasureLayout` runs in three situations. The optional `MeasureApproach` override separates the live policy when the two layouts differ.

| `context.Phase` | Callback | Inputs |
| --- | --- | --- |
| `Native` | `MeasureLayout` | Ordinary layout outside prediction. |
| `Target` | `MeasureLayout` | Destination constraints, declared properties and child measurements from this prediction. |
| `Approach` | `MeasureApproach`, which defaults to `MeasureLayout` | Current constraints and the committed destination. |

Keep the target callback and its placement function independent of live `Bounds`, `DesiredSize` and animation samples. Obtain child sizes through `context.Measure`. Never run child `Measure`, `Arrange` or template realization in the target policy. The default `LookaheadBoundary` makes a deliberate exception for native measurement under root supervision.

## A live layout that uses the future position

`DockPreview` has exactly two children. The first draws a destination outline. The second is a card moving from the left edge towards the destination. The card's `EndInset` is an attached property that its parent reads during target measurement. Changing it recomputes the destination. The slider controls `Progress`, which affects live placement only.

```csharp
using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using ComposeAnimation;

namespace Example;

public sealed class DockPreview : LookaheadPanel
{
    public static readonly AttachedProperty<double> EndInsetProperty =
        AvaloniaProperty.RegisterAttached<DockPreview, Control, double>(
            "EndInset", defaultValue: 0, validate: value => double.IsFinite(value) && value >= 0);

    public static double GetEndInset(Control child) => child.GetValue(EndInsetProperty);
    public static void SetEndInset(Control child, double value) => child.SetValue(EndInsetProperty, value);

    public static readonly StyledProperty<double> ProgressProperty =
        AvaloniaProperty.Register<DockPreview, double>(
            nameof(Progress), defaultValue: 1, validate: value => value is >= 0 and <= 1);

    public double Progress
    {
        get => GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    static DockPreview()
    {
        AffectsParentMeasure<DockPreview>(EndInsetProperty);
        AffectsArrange<DockPreview>(ProgressProperty);
    }

    protected override IEnumerable<AvaloniaProperty> LookaheadChildProperties => [EndInsetProperty];

    protected override LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        var inset = GetEndInset(Children[1]);
        var cardSize = new Size(80, 40);
        var outline = context.Measure(Children[0], LayoutConstraints.Fixed(cardSize));
        var card = context.Measure(Children[1], LayoutConstraints.Fixed(cardSize));
        return context.Layout(constraints.Constrain(new Size(320, 40)), placement =>
        {
            var x = Math.Max(0, placement.FinalSize.Width - cardSize.Width - inset);
            var slot = new Rect(new Point(x, 0), cardSize);
            placement.Arrange(outline, slot);
            placement.Arrange(card, slot);
        });
    }

    protected override LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        if (context.Target is not { } target ||
            context.TargetSlot(Children[1]) is not { } slot ||
            context.TargetBounds(Children[1]) is not { } bounds)
        {
            return MeasureLayout(context, constraints);
        }

        var outline = context.Measure(Children[0], LayoutConstraints.Fixed(bounds.Size));
        var card = context.Measure(Children[1], LayoutConstraints.Fixed(slot.Size));
        return context.Layout(constraints.Constrain(target.MeasuredSize), placement =>
        {
            placement.Arrange(outline, bounds);
            var origin = new Point(slot.X * Progress, slot.Y);
            placement.Arrange(card, new Rect(origin, slot.Size));
        });
    }
}
```

```xml
<UserControl xmlns="https://github.com/avaloniaui"
             xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
             xmlns:local="using:Example">
    <StackPanel Spacing="8">
        <ca:LookaheadRoot Width="320" Height="40">
            <local:DockPreview Progress="{Binding #progress.Value}">
                <ca:LookaheadBoundary>
                    <Border BorderThickness="2" BorderBrush="SlateBlue" CornerRadius="8" />
                </ca:LookaheadBoundary>
                <ca:LookaheadBoundary local:DockPreview.EndInset="16" Margin="4" Reflow="True">
                    <Border Background="SlateBlue" CornerRadius="8" />
                </ca:LookaheadBoundary>
            </local:DockPreview>
        </ca:LookaheadRoot>
        <Slider Name="progress" Width="320" Minimum="0" Maximum="1" Value="0.5" />
    </StackPanel>
</UserControl>
```

The card's destination **slot** starts at `320 - 80 - 16 = 224` DIP. With its 4 DIP margin, its destination **bounds** start at 228. At halfway the card's slot starts at 112, so the visible card starts at 116. The marginless outline stays at 228. Moving the panel within the root leaves these local coordinates unchanged.

Read `context.Target`, `context.TargetSlot(child)`, `context.TargetBounds(child)` and `context.TryGetTarget(child, out result)` during approach measurement. Capture the values needed for placement. The placement callback can run repeatedly for the same measurement and reads the latest `Progress` each time. For extra destination data such as a row assignment or a chosen breakpoint, pass an immutable value through `context.Layout(size, placement, layoutData: plan)` and retrieve it from `context.Target?.LayoutData`.

## Slots, target bounds and current coordinates

All policy geometry is in layout DIP. A child slot passed to `placement.Arrange` is local to the current parent and includes room for the child's margin. The child resolves alignment, margin, constraints and layout rounding inside that slot. Its resulting bounds can be smaller, offset or even extend beyond the slot.

| Query | Origin | Motion-frame offsets |
| --- | --- | --- |
| `context.TargetSlot(child)` and `context.TargetBounds(child)` | Owner's **target** top left | Excluded |
| `context.Target` and `context.TryGetTarget(child, out result)` | Root | Excluded |
| `Lookahead.TargetFor(control)` and `snapshot.Results[control]` | Root | Excluded |
| `LookaheadCoordinates.TryGetTargetBounds` and `TargetPosition` | Root or a participating ancestor | Included by default |
| `LookaheadCoordinates.TryGetActualBounds` and `ActualPosition` | Root or a participating ancestor | Included by default |

Use `TargetSlot` to place the same child, and `TargetBounds` to draw or position a marginless overlay matching its resolved geometry. Applying a child's bounds as its slot would apply its margin and alignment twice. If you need a cross-parent comparison, compare both positions in the same root or ancestor space. A local target rectangle follows the moving parent.

For a scrolling host, pass `includeMotionFrameOfReference: false` to compare only structural layout. These queries cover translations within one predictive tree. They exclude render transforms, RTL mirroring and scrolling that the host does not declare. A custom reference must be an ancestor implementing the placement contract. The `TryGet` methods return false when the reference or destination is unavailable.

## Keep the destination current

Each target snapshot identifies its owning `LookaheadRoot` through `snapshot.Root`. The `Viewport` and the result table use that root's coordinate space. Compare `Version` values within the same root. Each participant's `LookaheadLayoutResult` contains effective `Constraints`, the policy's `MeasuredSize`, parent-facing `DesiredSize`, parent allocation `Slot`, final `Bounds` and optional `LayoutData`. The root itself has no result. `Lookahead.GetSnapshot` and `Lookahead.TargetFor` never trigger layout. They return null when there is no clean committed result for the query.

A snapshot publishes only visible participants **placed in that generation**. Both the policy and low-level builder APIs keep measurements for omitted alternatives private. If a child has `IsVisible="False"` or its parent skipped placement, `TargetSlot` and `TargetBounds` return null and `TryGetTarget` returns false. A visible child placed into a zero-size slot still has a target, even at the origin. This lets `AnimatedVisibility` retain a destination for exit content after its layout footprint shrinks to zero.

After publication and before live layout, `LookaheadRoot.TargetLayoutUpdated` fires first. The root then raises the same direct event on each visible predictive node from the result table that still belongs to that root. Hiding or detaching the root during publication stops delivery to its descendants. Register there with `Lookahead.AddTargetLayoutUpdatedHandler`, and pair it with `RemoveTargetLayoutUpdatedHandler`. Read `args.Snapshot` for the reported generation. Even if an earlier handler invalidates the root and public queries start returning null, later handlers still receive the same immutable snapshot.

Declare dependencies where the input is read. The attached root collects these declarations when it observes the prediction tree. For a root measured manually outside the visual tree, explicitly call `root.InvalidateTargetLayout()` after changing inputs.

- The root tracks standard geometry inputs such as size, margin, alignment, visibility and layout rounding. List extra owner properties, such as a custom `GapProperty`, in `LookaheadProperties`. List attached properties read from declared direct children in `LookaheadChildProperties`. Keep `AffectsMeasure`, `AffectsArrange` or `AffectsParentMeasure` for ordinary native layout.
- If `LookaheadChildren` is a projection, supply a stable `LookaheadChildrenChanged` notification source. A child may appear only once in a prediction tree. For external inputs or collection replacement, implement `ILookaheadTargetInvalidationSource` and raise `TargetMeasureInvalidated` even if native measurement is already dirty. A participant can also call `Lookahead.InvalidateTargetLayout(this)`.
- Keep animation samples out of destination dependencies. For a sample that changes measurement, use `Lookahead.InvalidateApproachMeasure(this)`. Use `Lookahead.InvalidateApproachArrange(this)` when a changed origin requires descendants to revisit placement even if their local slots stay the same. Both require participation in a root. The owner can also call `root.InvalidateApproachArrange()` directly. A local placement property such as `Progress` can use normal `AffectsArrange`.
- `LookaheadBoundary.InvalidateTargetMeasure()` covers external changes to native content that ordinary layout invalidation cannot observe.

A policy can measure alternatives before choosing one. Measure only declared direct children and return the current context's `Layout` result. A second measurement supersedes the previous placeable. Use the latest handle for each visible child at most once per placement callback. Give the approach a fallback if it can encounter a child without a target. Avoid changing the child tree during either callback, retaining handles across passes or storing mutable state in `LayoutData`.

## Motion owned by a custom policy

A policy that starts its own motion during approach can implement `ILookaheadApproach`. In `ResetApproach()` stop that motion, release its subscriptions and forget any stale destination. For example, a policy owning a `BoundsMotion` named `motion` can implement `public void ResetApproach() => motion.Reset();`.

The root reconciles motion with the completed prediction. Hidden and unplaced participants, plus controls removed from `LookaheadChildren` but still mounted, lose their destination. A move that finishes inside the same root before the next prediction can retain motion. When a new root has taken ownership, cleanup in the old root leaves the new motion alone. Hiding or detaching the root also releases owned motion. If target construction, publication, live approach measurement or placement fails, the root discards the generation and cancels its motion before retrying layout. See the custom [motion policy](../../../ComposeAnimation.Test/LookaheadCustomMotionTest.cs) for a complete example.

Make reset idempotent and independent of a current snapshot. A participant can be selected again later. Cleanup continues across participants if a reset throws. A failure during cleanup invalidates the generation. An earlier build or notification error remains the primary exception.

## Constraints and lower-level integrations

`LayoutConstraints` carries minimum and maximum width and height. Minima are finite and non-negative. Maxima can be positive infinity. Return a finite, non-negative size even under unbounded constraints. Slot origins may be negative, but slot dimensions must be finite and non-negative.

- `AtMost(size)` sets zero minima. `Fixed(size)` sets both bounds. `Loosen()` drops minima, `Deflate(padding)` reserves space, and `Offset(width, height)` shifts a range. `Constrain` fits a size or another range inside the receiver. `new LayoutConstraints()` is unbounded. `default(LayoutConstraints)` is fixed zero.
- For real measurement independent of prediction, implement `IConstrainedLayout.MeasureConstrained`. Forward `MeasureCore` and `ArrangeCore` to `ConstrainedMeasure.TryMeasureCore` and `TryArrangeCore`. Assign the returned bounds when arrangement succeeds and fall back to the base implementation when the bridge declines. Call `ConstrainedMeasure.Forget` on detach.
- `ConstrainedMeasure.Measure(control, constraints)` requires full support. `MeasureChild` also accepts ordinary children under zero minima. Use `ConstrainedMeasure.Measure(control, size)` to clear a previous full request when switching back to native maximum-only measurement, even when the maximum is unchanged.
- When an existing base class prevents using a helper, implement `ILookaheadLayoutPolicy`. Forward the same hooks to `LookaheadLayout.TryMeasureCore`, `TryArrangeCore` and `Forget`. Preserve native fallback behavior and release any external subscriptions on detach. See `ManualPolicyControl` in [LookaheadPolicyApiTest](../../../ComposeAnimation.Test/LookaheadPolicyApiTest.cs).
- A custom `ILookaheadLayoutNode` also implements `IConstrainedLayout`. In `MeasureLookahead(builder, constraints)`, `builder.Measure` requires a predictive node and `builder.MeasureChild` also accepts opaque leaves. In `ArrangeLookahead(builder, bounds)`, `builder.Place` takes a **root-space** slot. Add the owner's origin to local offsets. A live `ILookaheadPlacementHost` calls `LookaheadPlacement.ArrangeChild` with a **parent-local** slot for each direct visual child and returns the supplied final size. This propagates the current placement origin before Avalonia commits parent bounds.
- An `ILookaheadMotionFrameProvider` returns a finite offset for each direct child from current input state. Raise `MotionFrameChanged` whenever that input changes. Omit this offset from target placement. `LookaheadPlacement.ArrangeChild` applies it during live layout.

For an application example, see the catalog's [ForecastPanel](../../../Catalog/Demos/Lookahead/ForecastPanel.cs) and [prediction view](../../../Catalog/Demos/Lookahead/PredictionDemo.axaml). For controls that own text and decoration, derive from `LookaheadControl`, declare the text children and share a geometry function between placement using `FinalSize` and drawing using `Bounds.Size`. This also works for [shared bounds](../components/shared-transition.md) whose content needs to reflow during a transition. See [AnimatedBounds](../components/animated-bounds.md) for built-in approaches.

### 重测与切回原生布局（本轮授权）

旧的自动入口和 `AnimatedBounds` 过去只在第一次测量中读取最小值。外层约束不变，内部目标尺寸或留白改变时，
第二次测量会意外切回只含上限的布局。例如最小 100×80 的卡片可能缩成内容的 30×20。
现在相同上限的重测保留完整请求。重新测量时必须继续转发 `TryMeasureCore`，上一轮的成功结果只用于缓存命中。

自定义容器如需在同一上限下主动切换，调用 `ConstrainedMeasure.Measure(child, constraints.MaxSize)`。
原生上限改变、显式 `Forget` 和卸载会结束旧请求。需要兼容旧版时可先 `Forget`，
再用完整约束请求测量，代价是失去可复用的测量结果。
