# ComposeAnimation

Start with the control that already owns the change. A native panel can animate the slot it assigns. A pair of existing views can share a gesture. Only a layout that needs other controls' future geometry needs a predictive pass.

## Set up the window

Reference `ComposeAnimation.Avalonia` from the project in this repository or use the `Shirasagi0012.ComposeAnimation.Avalonia` package. It includes a dependency on `Shirasagi0012.ComposeAnimation.Runtime`. Use the Runtime package alone for a timeline without a visual host. The projects target .NET 10. The [repository README](../../../../README.md) describes packaging.

A window creates its default clock on first use. Supply a custom source with `AnimationScope.Initialize(this, source)` before loading the contents. See [window setup](animation-scope.md#建立根环境). When updating custom layouts, see [the 0.5.0 migration guide](../../../../docs/GETTING_STARTED.md#composeanimation-050-迁移本轮授权).

Declare the XAML namespace once on the view.

```xml
xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
```

For example, reveal a second line of text in an existing card. The slot's parent reserves the destination immediately. The card grows to fill that space and clips its own content.

```xml
<StackPanel Spacing="8">
    <ToggleButton x:Name="More" Content="Details" IsChecked="False" />
    <ca:MotionSlot LayoutState="{Binding #More.IsChecked}">
        <Border Background="#26364D" Padding="12" ClipToBounds="True">
            <StackPanel>
                <TextBlock Text="Now playing" Foreground="White" />
                <TextBlock Text="Evening radio" Foreground="White"
                           IsVisible="{Binding #More.IsChecked}" />
            </StackPanel>
        </Border>
    </ca:MotionSlot>
</StackPanel>
```

## Choose the smallest tool

| What should change? | Start here |
| --- | --- |
| A styled property such as opacity or width | [Animated.Properties](components/animated-properties.md) |
| Visibility, or the content selected by a state | [AnimatedVisibility](components/animated-visibility.md) or [AnimatedContent and Crossfade](components/animated-content.md) |
| The size a parent reserves as a child grows or shrinks | [AnimatedContentSize](components/animated-content-size.md) |
| A live child moving or rewrapping in an existing panel | [MotionSlot](components/native-layout.md) |
| The index of generated items in a non-virtualized collection | [MotionItemsControl](components/native-layout.md#reorder-items) |
| A rectangle computed in C# by a custom panel or indicator | [BoundsMotion or BoundsTracker](components/native-layout.md#animate-a-computed-rectangle) |
| An interruptible swipe between compact and expanded views, optionally launched from a row | [Sheet](components/sheet.md) |
| Elements in separate content states, including retained exits or an overlay above clips | [SharedTransition](components/shared-transition.md) |
| Sibling layout, measurement or movement that depends on a complete shared destination | [AnimatedBounds and LookaheadRoot](components/animated-bounds.md) |
| A custom policy with separate destination and live placement | [Predictive containers](advanced/custom-lookahead-containers.md) |

Start the [Catalog](../../Catalog/README.md) with `dotnet run --project Catalog/Catalog.csproj` from the module directory. The [music player view](../../Catalog/Demos/Player/MusicPlayerView.axaml) and its [view model](../../Catalog/Demos/Player/PlayerViewModel.cs) show the XAML and C# separately.

## State, clocks and animation specs

Use [AnimationScope](animation-scope.md) for lifetime, frame delivery, cancellation and failures. Obtain a control's scope with `AnimationScope.Get(control)` on the UI thread. The control owns that scope. Use [AnimatedState](animated-state.md) for a persistent target connected to a property or template.

[Animatable](runtime/animatable.md) carries the current value and velocity. When sequencing operations, inspect `AnimationResult.EndReason` before starting work that depends on natural completion. A replacement, scope end or cancellation can stop a run without faulting its task.

- [Runtime and frame clock](runtime/overview.md)
- [Animation specs](runtime/animation-specs.md) and [custom specs](advanced/custom-specs.md)
- [Converters and easing](runtime/converters-and-easing.md)
- [Transition and InfiniteTransition](runtime/transitions.md)
- [Troubleshooting](advanced/troubleshooting.md)
- [Scope API migration guide](migration-from-visual-animation-scope.md)

## 旧文档说明

`docs/draft/` 下是 2026-10 动画基础重构之前的设计与记录文档，每页顶部都有“历史设计稿”横幅：名称与行为可能已过时，仅作背景参考。现行行为以本目录为准。
