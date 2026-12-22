# ComposeAnimation

Use ComposeAnimation to animate Avalonia views, drive transitions from a gesture, or sample an animation in C#.

- **Shirasagi0012.ComposeAnimation.Avalonia** provides XAML controls and a frame scope for each window. It includes Runtime as a dependency.
- **Shirasagi0012.ComposeAnimation.Runtime** provides animation specs, interruptible values, transitions and timeline sampling.
- **Shirasagi0012.ComposeAnimation.TestSupport** provides a test window and manual frame source for stepping through animations in tests.

Avalonia windows create their default clock on demand. For a custom frame source call `AnimationScope.Initialize(this, source)` before `InitializeComponent()`. The [setup guide](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/main/modules/ComposeAnimation/docs/usage/README.md) includes the XAML namespace and a first example.

## Choose a layout animation

- [Native layout motion](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/main/modules/ComposeAnimation/docs/usage/components/native-layout.md) animates computed rectangles in a custom panel (`BoundsMotion`, `BoundsTracker`) and passes four-bound layout constraints (`ConstraintBox`, `ConstrainedMeasure`).
- [AnimatedContentSize](https://github.com/Shirasagi0012/Material3Expressive.Avalonia/blob/main/modules/ComposeAnimation/docs/usage/components/animated-content-size.md) changes the space a parent reserves as content grows or shrinks.
