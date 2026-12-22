# ComposeAnimation

Start with the control or helper that already owns the change. Use ordinary Avalonia panels, `AnimatedVisibility`, `AnimatedContent`, `AnimatedContentSize`, `BoundsMotion`, and `Animated.Properties` directly.

## Set up the window

Reference `ComposeAnimation.Avalonia` from the project in this repository or use the `Shirasagi0012.ComposeAnimation.Avalonia` package. It includes a dependency on `Shirasagi0012.ComposeAnimation.Runtime`. Use the Runtime package alone for a timeline without a visual host. The projects target .NET 10. The [repository README](../../../../README.md) describes packaging.

A window creates its default clock on first use. Supply a custom source with `AnimationScope.Initialize(this, source)` before loading the contents. See [window setup](animation-scope.md#建立根环境). When updating custom layouts, see [the 0.5.0 migration guide](../../../../docs/GETTING_STARTED.md#composeanimation-050-迁移本轮授权).

Declare the XAML namespace once on the view.

```xml
xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
```

## Choose the smallest tool

| What should change? | Start here |
| --- | --- |
| A styled property such as opacity or width | [Animated.Properties](components/animated-properties.md) |
| Visibility, or the content selected by a state | [AnimatedVisibility](components/animated-visibility.md) or [AnimatedContent and Crossfade](components/animated-content.md) |
| The size a parent reserves as a child grows or shrinks | [AnimatedContentSize](components/animated-content-size.md) |
| A rectangle computed in C# by a custom panel or indicator | [BoundsMotion or BoundsTracker](components/native-layout.md#animate-a-computed-rectangle) |
| Four-bound minimum and maximum constraints in native layout | [ConstraintBox and ConstrainedMeasure](components/native-layout.md#pass-minimum-constraints) |
| A-to-B transitions with Live or Snapshot endpoints, custom shuttles and accompanying animations | [Flight](components/flight.md) |

Start the [Catalog](../../Catalog/README.md) with `dotnet run --project Catalog/Catalog.csproj` from the module directory.

## State, clocks and animation specs

Use [AnimationScope](animation-scope.md) for lifetime, frame delivery, cancellation and failures. Obtain a control's scope with `AnimationScope.Get(control)` on the UI thread. The control owns that scope. Use [AnimatedState](animated-state.md) for a persistent target connected to a property or template.

[Animatable](runtime/animatable.md) carries the current value and velocity. When sequencing operations, inspect `AnimationResult.EndReason` before starting work that depends on natural completion. A replacement, scope end or cancellation can stop a run without faulting its task.

- [Runtime and frame clock](runtime/overview.md)
- [Animation specs](runtime/animation-specs.md) and [custom specs](advanced/custom-specs.md)
- [Converters and easing](runtime/converters-and-easing.md)
- [Transition and InfiniteTransition](runtime/transitions.md)
- [Troubleshooting](advanced/troubleshooting.md)
- [Scope API migration guide](migration-from-visual-animation-scope.md)
