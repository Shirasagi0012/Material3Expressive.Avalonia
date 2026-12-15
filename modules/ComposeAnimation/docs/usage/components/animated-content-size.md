# AnimatedContentSize

Wrap content whose natural size can change. The child is laid out at the destination size while the container reports an animated size to its parent. A sibling in a stack can slide down as more text appears. The text already uses its final wrapping width.

This works with ordinary Avalonia controls, templates and panels. No prediction root, layout protocol or explicit animation state is required.

## Expand a details card

Declare `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"` on the view.

```xml
<StackPanel Spacing="12">
    <ToggleSwitch x:Name="ShowDetails" Content="Show details" />
    <ca:AnimatedContentSize x:Name="Card" HorizontalAlignment="Left">
        <Border Width="300" Padding="12" Background="#20334D" CornerRadius="8">
            <StackPanel Spacing="8">
                <TextBlock Text="Today's playlist" Foreground="White" />
                <TextBlock IsVisible="{Binding #ShowDetails.IsChecked}"
                           Text="Twelve tracks selected for a quiet evening."
                           TextWrapping="Wrap" Foreground="White" />
            </StackPanel>
        </Border>
    </ca:AnimatedContentSize>
    <TextBlock Text="Next in queue" />
</StackPanel>
```

The first attached layout initializes at the measured size. Toggling the details, changing the text or replacing the content gives the container a new destination. An interrupted run continues from the current sample. A fixed height on the animated host can prevent a visible height change. Put size preferences on the child when the container should follow them.

## Choose the presentation

| Member | Behavior |
| --- | --- |
| `AnimationSpec` | A finite size animation. The default is a medium-low spring. In XAML use `SizeSpringSpec` or `SizeTweenSpec`. Changing the spec affects the next run. |
| `ContentAlignment` | Positions the full content inside the animated bounds. Defaults to `TopStart`. Start and end follow `FlowDirection`. |
| `ClipToBounds` | Defaults to `true`. Set it to `false` to allow the content to extend outside the intermediate bounds. |
| `AnimationCompleted` | Reports `InitialSize` and `TargetSize` after a natural completion. An interrupted or cancelled run does not raise it. |
| `ResetAnimation()` | Cancels the current run and forgets its size. The next layout initializes at the new destination. |

Template padding and borders count toward the animated size. Margin sits outside it. Empty content, data templates and custom control templates use ordinary Avalonia measurement. Changing only the content alignment repositions the content without restarting a size animation.

Use the completion event for work tied to a finished resize. The reported result can differ from the final slot a parent grants.

```csharp
Card.AnimationCompleted += (_, args) =>
{
    var size = args.TargetSize;
    System.Diagnostics.Debug.WriteLine($"{size.Width:0} × {size.Height:0}");
};
```

When recycling a host for unrelated data, reset before assigning the item.

```csharp
Card.ResetAnimation();
Card.Content = nextItem;
```

Keep ordinary updates on the same instance without resetting. A scope rebuild can resume the current animation. A control left detached releases its run when the scope drains. A failing spec is reported through the animation scope and the control settles at the destination.

## Compose with predictive layout

Use an explicit [LookaheadRoot](animated-bounds.md) only when a parent or another participant needs to know the final geometry before this animation finishes. Within that tree the container measures the child against its destination constraints. It consumes its own minima and aligns the complete content in the current slot.

```xml
<ca:LookaheadRoot Width="340" Height="260">
    <ca:LookaheadStackPanel Spacing="8">
        <ca:AnimatedContentSize HorizontalAlignment="Left">
            <ca:LookaheadTextBlock Text="{Binding Description}" TextWrapping="Wrap" />
        </ca:AnimatedContentSize>
        <ca:LookaheadTextBlock Text="Next in queue" />
    </ca:LookaheadStackPanel>
</ca:LookaheadRoot>
```

Use the default template with a direct control or empty content. The host can supply its own padding, border and alignment. For a data template, put a regular `ContentControl` inside a `LookaheadBoundary` and use the boundary as the direct content.

### 在预布局中使用装饰（本轮授权）

原先预布局只预测子项几何，因而拒绝内边距、边框和非拉伸对齐。默认模板在每一帧都给呈现器完整的目标尺寸。
现在与原生 `ContentPresenter` 一样，分别取整 `Padding` 和 `BorderThickness` 再合并。
外层的 `ContentAlignment` 放置整个装饰框。内层水平和垂直内容对齐仍可设置，呈现器恰好获得请求尺寸时没有剩余空间可分配。
自然文字高度保留小数，容器按自己的 `UseLayoutRounding` 处理最终尺寸。
已有的装饰子树无需改动。切换为默认模板提供的装饰时去掉子树中的重复留白，回退可将装饰移回子项。

For a change of slot in an existing layout, see [MotionSlot](native-layout.md). For transitions between old and new content, see [AnimatedContent](animated-content.md). For coordinated reflow at intermediate widths, see [AnimatedBounds](animated-bounds.md) and [custom predictive containers](../advanced/custom-lookahead-containers.md).

The [content size catalog](../../../Catalog/Demos/ContentSize) contains runnable examples.
