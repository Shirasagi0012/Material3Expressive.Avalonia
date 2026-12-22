# ComposeAnimation.Avalonia

Add the Avalonia package and declare `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"` in the view. The [animation environment](../docs/usage/animation-scope.md) is created once per window on first use. Call `AnimationScope.Initialize(this, source)` before loading the view to provide a custom frame source.

Use [the component guide](../docs/usage/README.md) to choose an animation. A few starting points are especially useful when adding motion to existing UI.

- [Flight](../docs/usage/components/flight.md) coordinates A-to-B cross-element transitions with Live or Snapshot endpoints, custom shuttles, and optional temporary overlays without Lookahead layout.
- [BoundsMotion and BoundsTracker](../docs/usage/components/native-layout.md) animate computed rectangles in C# layout, and `ConstraintBox` / `ConstrainedMeasure` pass four-bound layout constraints.
- [AnimatedVisibility](../docs/usage/components/animated-visibility.md) and [AnimatedContent](../docs/usage/components/animated-content.md) handle enter/exit transitions and overlapping content changes.
- [AnimatedContentSize](../docs/usage/components/animated-content-size.md) changes the space a parent reserves for content.

See the [Catalog](../Catalog/README.md) for runnable examples and [troubleshooting](../docs/usage/advanced/troubleshooting.md) for interactions with Avalonia layout, transitions and animation lifetime.
