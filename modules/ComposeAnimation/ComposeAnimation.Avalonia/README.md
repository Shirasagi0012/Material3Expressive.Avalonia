# ComposeAnimation.Avalonia

Add the Avalonia package and declare `xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"` in the view. Initialize one [animation environment](../docs/usage/animation-scope.md) per window before loading the view.

```csharp
public MainWindow()
{
    AnimationScope.Initialize(this);
    InitializeComponent();
}
```

Use [the component guide](../docs/usage/README.md) to choose an animation. A few starting points are especially useful when adding motion to existing UI.

- [MotionSlot and MotionItemsControl](../docs/usage/components/native-layout.md) work with native panels and data templates. For C# layout use `BoundsMotion` or `BoundsTracker`.
- [Sheet](../docs/usage/components/sheet.md) connects existing compact and expanded views to a Boolean property. [SharedTransition](../docs/usage/components/shared-transition.md) handles separate content states and overlay rendering.
- [AnimatedContentSize](../docs/usage/components/animated-content-size.md) changes the space a parent reserves for content.
- [LookaheadRoot](../docs/usage/components/animated-bounds.md) opts a finite subtree into predictive layout. [Custom policies](../docs/usage/advanced/custom-lookahead-containers.md) can use the shared destination during live layout.

See the [Catalog](../Catalog/README.md) for runnable examples and [troubleshooting](../docs/usage/advanced/troubleshooting.md) for interactions with Avalonia layout, transitions and animation lifetime.
