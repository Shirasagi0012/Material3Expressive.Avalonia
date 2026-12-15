// Fixed Pane.kt, AnimateBoundsModifier.kt and PaneMotion.kt. Apache-2.0.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Metadata;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;
using Material3Expressive.Foundation.Motion;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Components;

public sealed class AnimatedPane : Control
{
    public static readonly StyledProperty<Control?> ChildProperty = AvaloniaProperty.Register<AnimatedPane, Control?>(nameof(Child));
    [Content] public Control? Child { get => GetValue(ChildProperty); set => SetValue(ChildProperty, value); }
    public static readonly StyledProperty<Control?> DragToResizeHandleProperty =
        AvaloniaProperty.Register<AnimatedPane, Control?>(nameof(DragToResizeHandle));
    public Control? DragToResizeHandle { get => GetValue(DragToResizeHandleProperty); set => SetValue(DragToResizeHandleProperty, value); }
    private DragToResizeState? _resize;
    private PaneResizeInput? _resizeInput;
    private Grid? _resizeColumn;

    public static readonly StyledProperty<MaterialShape?> ShapeProperty = MaterialSurface.ShapeProperty.AddOwner<AnimatedPane>();
    public MaterialShape? Shape { get => GetValue(ShapeProperty); set => SetValue(ShapeProperty, value); }

    public static readonly StyledProperty<EnterTransition?> EnterTransitionProperty = AvaloniaProperty.Register<AnimatedPane, EnterTransition?>(nameof(EnterTransition));
    public static readonly StyledProperty<ExitTransition?> ExitTransitionProperty = AvaloniaProperty.Register<AnimatedPane, ExitTransition?>(nameof(ExitTransition));
    public EnterTransition? EnterTransition { get => GetValue(EnterTransitionProperty); set => SetValue(EnterTransitionProperty, value); }
    public ExitTransition? ExitTransition { get => GetValue(ExitTransitionProperty); set => SetValue(ExitTransitionProperty, value); }
    public static readonly StyledProperty<IFiniteAnimationSpec<Rect>> BoundsAnimationSpecProperty =
        AvaloniaProperty.Register<AnimatedPane, IFiniteAnimationSpec<Rect>>(nameof(BoundsAnimationSpec),
            new PixelSpring<Rect>(1, false));
    public IFiniteAnimationSpec<Rect> BoundsAnimationSpec { get => GetValue(BoundsAnimationSpecProperty); set => SetValue(BoundsAnimationSpecProperty, value); }

    internal AnimatedVisibility Visibility { get; } = new() { Enter = ComposeAnimation.EnterTransition.None, Exit = ComposeAnimation.ExitTransition.None };
    // Pane.kt clips at both the levitated shadow and the inner content.
    // Keep both clips inside the shadow. Visibility is the pane's own child.
    private readonly MaterialSurface _surface = new()
    {
        Background = Avalonia.Media.Brushes.Transparent, ApplyTonalElevation = false, ClipChildToShadow = true
    };
    private static readonly SpringSpec VisibilitySpec = new(.8f, 380f);
    private readonly Decorator _content = new();
    private AnimatedVisibility? _scrim;
    private readonly Decorator _scrimContent = new();
    private MutableThreePaneScaffoldState? _state;
    private ThreePaneScaffoldRole _role;
    private EnterTransition _enter = ComposeAnimation.EnterTransition.None;
    private ExitTransition _exit = ComposeAnimation.ExitTransition.None;
    private TargetBasedAnimation<Rect>? _boundsAnimation;
    private PixelRect? _origin, _target, _current;
    private IFiniteAnimationSpec<Rect>? _boundsSpec;
    internal bool Interactable
    {
        get;
        set
        {
            if (field == value) return;
            field = value;
            // Exclude the covered subtree when finding the next Tab target. Cancelling
            // GettingFocus alone leaves focus on the control that initiated traversal.
            if (value) _surface.ClearValue(KeyboardNavigation.TabNavigationProperty);
            else KeyboardNavigation.SetTabNavigation(_surface, KeyboardNavigationMode.None);
        }
    } = true;
    protected override void OnGettingFocus(FocusChangingEventArgs e)
    {
        if (!Interactable) e.TryCancel();
        base.OnGettingFocus(e);
    }
    protected override AutomationPeer OnCreateAutomationPeer() => new PanePeer(this);
    private sealed class PanePeer(AnimatedPane owner) : ControlAutomationPeer(owner)
    {
        protected override string? GetNameCore() => AutomationProperties.GetName(owner) ?? ThreePaneScaffold.Strings.Get("PaneTitle" + owner._role);
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override bool IsControlElementCore() => owner.Interactable;
        protected override bool IsContentElementCore() => owner.Interactable;
        protected override IReadOnlyList<AutomationPeer>? GetChildrenCore() => owner.Interactable ? base.GetChildrenCore() : [];
    }
    public PaneMotion Motion { get; private set; }

    public AnimatedPane()
    {
        AutomationProperties.SetAccessibilityView(_surface, AccessibilityView.Raw);
        _surface.Child = Visibility;
        Visibility.Content = _content;
        LogicalChildren.Add(_surface);
        VisualChildren.Add(_surface);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.Property == ChildProperty || e.Property == DragToResizeHandleProperty) RefreshContent();
        if (e.Property == ShapeProperty) _surface.Shape = Shape;
        if (e.Property == EnterTransitionProperty) Visibility.Enter = EnterTransition ?? _enter;
        if (e.Property == ExitTransitionProperty) Visibility.Exit = ExitTransition ?? _exit;
    }

    internal void Connect(MutableThreePaneScaffoldState? state, ThreePaneScaffoldRole role)
    {
        if (_state == state && _role == role) return;
        (_state, _role) = (state, role);
        Visibility.Source = state is null ? null : VisibilitySource.From(state.Transition, value => value[role] != PaneAdaptedValue.Hidden);
        if (_scrim is not null) _scrim.Source = state is null ? null : VisibilitySource.From(state.Transition, value => value[role] != PaneAdaptedValue.Hidden);
        _origin = _target = _current = null;
        _boundsAnimation = null;
    }

    internal void ConfigureMotion(PaneMotion motion, double dx, double density)
    {
        // Reversing a slide can exchange the slots' ZIndex without moving either
        // one this frame. The slot is a drawless Decorator, so invalidate the
        // painted bounds too or Avalonia 12.1.5 can leave the old overlap visible.
        if (Motion != motion) _surface.InvalidateVisual();
        Motion = motion;
        var delayed = motion is PaneMotion.EnterFromLeftDelayed or PaneMotion.EnterFromRightDelayed;
        var offset = new PixelSpring<Vector>(density, delayed);
        var size = new PixelSpring<Size>(density, false);
        var slideIn = new SlideIn { InitialOffset = new Vector(dx, 0), Spec = offset };
        var slideOut = new SlideOut { TargetOffset = new Vector(dx, 0), Spec = offset };
        _enter = motion switch
        {
            PaneMotion.EnterFromLeft or PaneMotion.EnterFromRight or PaneMotion.EnterFromLeftDelayed or PaneMotion.EnterFromRightDelayed => slideIn,
            PaneMotion.EnterWithExpand => new ExpandHorizontally { ExpandFrom = VisibilityHorizontalAlignment.Center, Spec = size } + slideIn,
            PaneMotion.EnterAsModal => new FadeIn { Spec = VisibilitySpec.ToAnimationSpec(useFloatPrecision: true) },
            _ => ComposeAnimation.EnterTransition.None
        };
        _exit = motion switch
        {
            PaneMotion.ExitToLeft or PaneMotion.ExitToRight => slideOut,
            PaneMotion.ExitWithShrink => new ShrinkHorizontally { ShrinkTowards = VisibilityHorizontalAlignment.Center, Spec = size } + slideOut,
            PaneMotion.ExitAsModal => new FadeOut { Spec = VisibilitySpec.ToAnimationSpec(useFloatPrecision: true) },
            _ => ComposeAnimation.ExitTransition.None
        };
        Visibility.Enter = EnterTransition ?? _enter;
        Visibility.Exit = ExitTransition ?? _exit;
        if (_scrim is not null)
        {
            _scrim.Enter = Visibility.Enter;
            _scrim.Exit = Visibility.Exit;
        }
    }

    internal PixelRect Approach(PixelRect target, float fraction)
    {
        if (_target != target)
        {
            var current = _current ?? target;
            var prior = _target;
            var origin = _origin ?? current;
            var x = prior?.Position != target.Position ? current.X : origin.X;
            var y = prior?.Position != target.Position ? current.Y : origin.Y;
            var size = prior?.Size != target.Size ? current.Size : origin.Size;
            _origin = new PixelRect(x, y, size.Width, size.Height);
            _target = target;
            _boundsAnimation = null;
        }
        PixelRect result;
        if (Motion != PaneMotion.AnimateBounds || fraction == 1) result = target;
        else if (fraction == 0) result = _origin!.Value;
        else
        {
            static Rect Edges(PixelRect r) => new(r.X, r.Y, r.Width, r.Height);
            if (_boundsAnimation is null || _boundsSpec != BoundsAnimationSpec)
            {
                _boundsSpec = BoundsAnimationSpec;
                _boundsAnimation = new(_boundsSpec, new RectConverter(), Edges(_origin!.Value), Edges(target));
            }
            // BoundsTracker multiplies the nanosecond duration by a Float before truncating.
            var nanos = (long)((float)(_boundsAnimation.Duration.Ticks * 100d) * fraction);
            var rect = _boundsAnimation.GetValue(TimeSpan.FromTicks(nanos / 100));
            var left = MathUtils.RoundToInt((float)rect.Left);
            var top = MathUtils.RoundToInt((float)rect.Top);
            result = new(left, top, Math.Max(0, MathUtils.RoundToInt((float)rect.Right) - left), Math.Max(0, MathUtils.RoundToInt((float)rect.Bottom) - top));
        }
        _current = result;
        return result;
    }

    internal void SizeContent(Size size, PaneAdaptedValue.Levitated? levitated)
    {
        _content.Width = size.Width;
        _content.Height = size.Height;
        _surface.ShadowElevation = levitated is null ? 0 : 15;
        if (_resize != levitated?.DragToResizeState)
        {
            _resize = levitated?.DragToResizeState;
            RefreshContent();
        }
    }
    private void RefreshContent()
    {
        if (_resizeColumn?.Children.LastOrDefault() is Decorator contentSlot && contentSlot != _resizeInput)
            contentSlot.Child = null;
        _resizeColumn?.Children.Clear();
        _resizeInput?.ClearContent();
        _content.Child = null;
        _resizeInput = null;
        _resizeColumn = null;
        if (_resize is null) { _content.Child = Child; return; }
        _resizeInput = new PaneResizeInput(_resize, DragToResizeHandle is not null);
        if (DragToResizeHandle is not { } handle)
        {
            _resizeInput.SetContent(Child);
            _content.Child = _resizeInput;
            return;
        }
        _resizeInput.SetContent(handle);
        _resizeColumn = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        _resizeColumn.Children.Add(_resizeInput);
        if (Child is { } body)
        {
            var content = new Decorator { Child = body };
            Grid.SetRow(content, 1);
            _resizeColumn.Children.Add(content);
        }
        _content.Child = _resizeColumn;
    }

    internal Control? GetScrim(PaneAdaptedValue value, Size size)
    {
        if (value is PaneAdaptedValue.Levitated floating)
        {
            _scrimContent.Child = floating.Scrim;
            if (floating.Scrim is null) return null;
            if (_scrim is null && _state is { } state)
            {
                _scrim = new AnimatedVisibility { Content = _scrimContent, Enter = Visibility.Enter, Exit = Visibility.Exit,
                    Source = VisibilitySource.From(state.Transition, v => v[_role] != PaneAdaptedValue.Hidden) };
            }
        }
        _scrimContent.Width = size.Width;
        _scrimContent.Height = size.Height;
        return _scrimContent.Child is not null ? _scrim : null;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        _surface.Measure(availableSize);
        return _surface.DesiredSize;
    }
    protected override Size ArrangeOverride(Size finalSize)
    {
        _surface.Arrange(new Rect(finalSize));
        return finalSize;
    }

    private sealed class PixelSpring<T>(double density, bool delayed) : IFiniteAnimationSpec<T>
    {
        public IVectorizedFiniteAnimationSpec Vectorize(ITwoWayConverter<T> converter)
        {
            var spring = new PixelVectorAnimation(new SpringSpec<float>(.8f, 380f, 1), density);
            return delayed ? new DelayedSpring(spring) : spring;
        }
    }

    private sealed class DelayedSpring(IVectorizedFiniteAnimationSpec spring) : IVectorizedFiniteAnimationSpec
    {
        private TimeSpan Delay(ReadOnlySpan<double> start, ReadOnlySpan<double> end, ReadOnlySpan<double> velocity) =>
            TimeSpan.FromTicks((long)(spring.GetDuration(start, end, velocity).Ticks * .1f));
        public TimeSpan GetDuration(ReadOnlySpan<double> start, ReadOnlySpan<double> end, ReadOnlySpan<double> velocity) =>
            Delay(start, end, velocity) + spring.GetDuration(start, end, velocity);
        public void GetValue(TimeSpan time, ReadOnlySpan<double> start, ReadOnlySpan<double> end, ReadOnlySpan<double> velocity, Span<double> dest)
        {
            var delay = Delay(start, end, velocity);
            if (time <= delay) start.CopyTo(dest);
            else spring.GetValue(time - delay, start, end, velocity, dest);
        }
        public void GetVelocity(TimeSpan time, ReadOnlySpan<double> start, ReadOnlySpan<double> end, ReadOnlySpan<double> velocity, Span<double> dest)
        {
            var delay = Delay(start, end, velocity);
            if (time <= delay) velocity.CopyTo(dest);
            else spring.GetVelocity(time - delay, start, end, velocity, dest);
        }
        public void GetEndVelocity(ReadOnlySpan<double> start, ReadOnlySpan<double> end, ReadOnlySpan<double> velocity, Span<double> dest) =>
            spring.GetEndVelocity(start, end, velocity, dest);
    }
}
