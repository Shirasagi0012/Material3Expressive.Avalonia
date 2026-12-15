# AnimatedBounds and predictive layout

Use `AnimatedBounds` when several controls need a common prediction of their final layout while real content follows different paths. A resizing card can rewrap text every frame while its siblings already know their final positions. Moving the same live card to another parent can preserve its trajectory.

For an ordinary `Grid` or `StackPanel`, start with [MotionSlot](native-layout.md). Change its `LayoutState` along with the layout inputs. The existing parent and child can keep their native Avalonia implementations. Use [AnimatedContentSize](animated-content-size.md) to move siblings as the natural size of one child changes. Both work without prediction.

Predictive layout is experimental. A finite `LookaheadRoot` encloses the part of the UI that needs the prediction. Measure and placement must cooperate all the way from that root to every animated rectangle. Keep the root small.

## Resize a card and reflow its text

Declare `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"` on the view. The root itself can host an `AnimatedBounds` directly.

```xml
<ca:LookaheadRoot Width="400" Height="320">
    <ca:AnimatedBounds x:Name="Card" TargetSize="150,230" Padding="8"
                       HorizontalAlignment="Left" VerticalAlignment="Top">
        <ca:LookaheadTextBlock FontSize="16" TextWrapping="Wrap"
                               Text="The text wraps again as the available width changes." />
    </ca:AnimatedBounds>
</ca:LookaheadRoot>
```

In a click handler, or through equivalent property bindings, change the desired rectangle.

```csharp
Card.TargetSize = new Size(270, 150);
Card.HorizontalAlignment = HorizontalAlignment.Right;
Card.VerticalAlignment = VerticalAlignment.Bottom;
```

The first layout initializes the card at its destination. A later change redirects the animation from its current sample and velocity. `TargetSize` includes padding. Leave it unset to derive the destination from the content and intermediate layout. Avalonia's `Width`, `Height`, minima and maxima still apply to each pass within the incoming constraints.

The root needs finite width and height during measurement. For example, set its height in a vertical stack. Root padding insets the content within the viewport.

## Choose how the parent responds

| `ParentLayoutMode` | What the parent lays out | Where the animation appears |
| --- | --- | --- |
| `TargetSize` (default) | The destination size | A private presenter positions and sizes the live child. The host's `Bounds` can already be at the destination. |
| `AnimatedSize` | The current animated size | Real layout moves the host and can reflow its siblings on every size sample. |

`CurrentBounds` and `TargetBounds` describe the displayed and destination rectangles relative to `ReferenceElement`, which defaults to the root. They are nullable. A dirty or unavailable target returns `null`. `IsRunning` covers both outer and inner motion. `AnimatedBounds` adds no clipping.

## Choose which content participates

The direct parent must be a placement host that calls `LookaheadPlacement.ArrangeChild`. The direct child must implement `ILookaheadLayoutNode` because it receives fixed intermediate constraints during a resize. An ordinary panel on either side breaks that contract. Measuring an `AnimatedBounds` outside a participating root throws `NotSupportedException`.

| Control | Use |
| --- | --- |
| `ConstraintBox` | Stack children in a shared slot. Desired size is the per-axis maximum. By default it consumes minima. Use `PropagateMinConstraints="True"` to pass them to capable children. It also works outside prediction. |
| `LookaheadStackPanel` | Lay out a non-virtualized row or column with `Orientation` and `Spacing`. The stacking axis is unbounded during measure. |
| `LookaheadTextBlock` | Predict wrapping of text, styled runs and inline controls with explicit dimensions. Call `InvalidateTargetMeasure()` after changes to external inputs such as a font collection. |
| `LookaheadPosition` | Animate placement alone with `AnimationSpec` for `Point` while reserving the destination slot. |
| `LookaheadSize` | Remeasure content at the animated size with `AnimationSpec` for `Size`. Set `TargetSize` or let the child determine it. |
| `LookaheadScrollViewport` | Provide a bounded viewport and a continuous offset for wheel or programmatic scrolling. |

`LookaheadPosition` and `LookaheadSize` can be nested to give each channel a different duration. Both apply layout immediately outside a root. Both support padding. A fixed size includes those insets.

A parent that permits opaque leaves can measure a fixed-width, fixed-height native non-panel under loose constraints. A child that needs a positive minimum has to participate. For a content-dependent native subtree, put a `LookaheadBoundary` at its outer edge.

```xml
<ca:LookaheadRoot Width="420" Height="260">
    <ca:AnimatedBounds TargetSize="220,120" HorizontalAlignment="Left">
        <ca:LookaheadBoundary Padding="12" ContentAlignment="TopStart">
            <Grid RowDefinitions="Auto,*">
                <TextBlock Text="Notes" />
                <TextBox Grid.Row="1" TextWrapping="Wrap" AcceptsReturn="True" />
            </Grid>
        </ca:LookaheadBoundary>
    </ca:AnimatedBounds>
</ca:LookaheadRoot>
```

The boundary measures native content with destination constraints and aligns its final slot inside the current animated area. This keeps the editor live and its wrapping stable. `ClipToBounds` defaults to `true`. Ordinary measurement changes are observed. Call `InvalidateTargetMeasure()` for external changes the tree cannot observe. Descendants have no entries in the outer snapshot. A nested `LookaheadRoot` below the boundary may own a separate prediction.

When the parent already fixes both target dimensions, set `Reflow="True"` on the boundary to wrap the editor at each displayed width instead. Prediction then uses the allocation without measuring the native subtree. The example's `TargetSize` supplies both dimensions. A custom parent can also pass `LayoutConstraints.Fixed(size)`. With either dimension left open, the boundary needs its default destination measurement. `ContentAlignment` applies only to the destination mode.

### 富文本目标测量（本轮授权）

`LookaheadTextBlock` 现在可以直接包含 `Run`、`LineBreak`、`Span` 及其派生元素。
原来为了避免重用屏幕上旧的文字布局，加入 `Run` 就会抛出异常。现在使用临时的独立字形输入与布局，
在窗口显示期间更换文字、字号、集合或嵌套内容会重新预测。外部字体集合或原地修改字形特性后仍需调用 `InvalidateTargetMeasure()`。

内嵌控件可用 `InlineUIContainer` 和显式 `Width`、`Height`。目标测量读取外边距、尺寸限制、可见性和
`TextBlock.BaselineOffset`，沿用原生文字的可用行宽和不限高规则。整个文字块只占一个预测节点。
内嵌控件本身不单独参与位置动画。需要按内容决定嵌入尺寸时，用 `LookaheadBoundary` 包住整个文字块，
让原生布局先量出实际控件。兼容旧版本也可沿用这条路径。

[AvaloniaTextLayoutInterop](../../../ComposeAnimation.Avalonia/Lookahead/AvaloniaTextLayoutInterop.cs) 依赖 Avalonia 12.1.5 的
`Inline.BuildTextRun` 和行间距设置器。升级 Avalonia 时运行 `LookaheadTextTest`，核对与原生文字的结果和实时缓存隔离。
如需兼容旧版，改为纯文本或把整个原生文字控件放进 `LookaheadBoundary`。后者默认在目标宽度下排版。固定双轴尺寸下设置 `Reflow="True"` 可逐帧重新换行。

### 预布局内边距（本轮授权）

原先预测和真实测量使用不同的约束入口，为避免位置不一致，这四种容器拒绝非零 `Padding`。
现在按固定 `Padding.kt` 和 Avalonia `Decorator` 的布局次序，先扣除内边距，再测量子项，最后将留白计入外框。
使用非负有限的物理四边，按容器的 `UseLayoutRounding` 决定是否逐边取整。

- `LookaheadRoot` 的 `Snapshot.Viewport` 仍是整个视口。子项的目标坐标包含左、上内边距。
- `LookaheadPosition` 移动整个外框。`LookaheadSize.TargetSize` 包含内边距，每帧都按剩余尺寸重测内容。
  完整约束模式会保留内框的最小尺寸。旧版在实际测量时只传上限。只需要上限的容器可用 [Size 入口](../advanced/custom-lookahead-containers.md#重测与切回原生布局本轮授权)。
- `LookaheadScrollViewport` 的内边距随内容一起滚动，计入 `Extent`。需要固定留白时，请在视口外包一层。

例如 `<ca:LookaheadSize TargetSize="140,100" Padding="7,11,13,19">` 给内容留出 120×70。
旧应用用子项 `Margin` 实现留白时无需修改。迁移时避免重复设置，回退可恢复原来的 `Margin` 或内层布局。

## Control the path and the intermediate layout

The outer rectangle surrounds `TargetSize`, `Padding` and `IntermediateLayout`, in that order. The inner rectangle surrounds the actual child. A padding change can move the inner rectangle while the outer one stays still.

```csharp
Card.IntermediateLayout = BoundsLayout.Padding(new Thickness(12))
    .Then(BoundsLayout.Offset(new Vector(8, 0)));
Card.BoundsTransform = new BoundsTransform
{
    Spec = new TweenSpec<Rect>(TimeSpan.FromMilliseconds(260))
};
```

Use `ComposeAnimation` and `ComposeAnimation.Runtime` for the layout and animation types. `BoundsLayout.Empty` is the identity. `FixedSize` respects incoming limits. `Offset` changes placement without enlarging the footprint and uses physical DIP. In `outer.Then(inner)`, the outer policy measures around the inner one.

A custom `BoundsLayout.Measure(LayoutConstraints, Func<LayoutConstraints, Size>)` calls the child callback once, synchronously. Return a finite constrained `BoundsLayoutResult` with a finite child offset. An optional `Placement` callback receives the layer size, child size, origin and `IsLookingAhead`. It may run many times per measurement. Capture immutable data, avoid live layout reads and replace the policy when inputs change.

The default `BoundsTransform` uses a medium-low spring. Override `Create(Rect initialBounds, Rect targetBounds)` to choose a finite spec from the geometry. The two rectangles get independent calls. Derive absolute waypoints from those arguments, particularly after moving between scrolling ancestors. Replacing the transform affects subsequent target changes.

## Coordinates and scrolling

Set `ReferenceElement` to the root or a participating placement ancestor in that root. Changing it resets motion. Coordinates are translations in physical DIP. Render transforms and RTL mirroring are outside this calculation.

```csharp
if (LookaheadCoordinates.TryGetTargetBounds(Card, out var displayedTarget) &&
    LookaheadCoordinates.TryGetActualBounds(Card, out var layoutSlot))
{
    System.Diagnostics.Debug.WriteLine(
        $"Slot {layoutSlot}, displayed {Card.CurrentBounds}, destination {displayedTarget}");
}

var logicalDestination = Lookahead.TargetFor(Card)?.Bounds;
```

`LookaheadScrollViewport` contributes `-Offset` on its child edge. By default the card follows this displacement immediately. Set `AnimateMotionFrameOfReference="True"` to animate toward the changing offset. Toggling this option resets motion.

The coordinate helpers include live motion-frame offsets by default. Pass `includeMotionFrameOfReference: false` to exclude them. Snapshot bounds always exclude them and use the root as their origin. `Lookahead.GetSnapshot(control)` and `Lookahead.TargetFor(control)` only read committed state. Both may be unavailable before layout, during target invalidation or outside the target tree.

## Move the same instance

For two participating containers under one attached root, keep the reference ancestor common to both.

```csharp
Lookahead.MoveContent(Card, () =>
{
    Left.Children.Remove(Card);
    Right.Children.Add(Card);
});
```

Keep the callback synchronous. Do not force layout, advance animation frames or nest another move in that root. A failed move releases retained motion and leaves completed tree edits in place. Replacing a card with a different instance is a separate scenario covered by [shared transitions](shared-transition.md).

`ResetAnimation()` cancels both trajectories and initializes at the destination on the next layout. Removing the control releases its animation when the scope drains. Reattachment before that drain can resume a compatible trajectory. For moves that change scrolling ancestors, use the explicit move operation so the coordinate basis can be adjusted.

See the [catalog examples](../../../Catalog/Demos/Bounds) and [custom predictive containers](../advanced/custom-lookahead-containers.md) for layout policies, target invalidation and approach placement.
