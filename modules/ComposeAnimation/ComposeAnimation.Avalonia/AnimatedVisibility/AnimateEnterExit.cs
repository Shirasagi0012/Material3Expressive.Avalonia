using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>A child effect that participates in the nearest AnimatedVisibility's completion.</summary>
public class AnimateEnterExit : Decorator
{
    public static readonly StyledProperty<EnterTransition> EnterProperty =
        AvaloniaProperty.Register<AnimateEnterExit, EnterTransition>(nameof(Enter), new FadeIn(),
            validate: value => value is { });

    public static readonly StyledProperty<ExitTransition> ExitProperty =
        AvaloniaProperty.Register<AnimateEnterExit, ExitTransition>(nameof(Exit), new FadeOut(), validate: value => value is { });

    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<AnimateEnterExit, string?>(nameof(Label));

    private readonly EnterExitLayout _layout;
    private EnterExitMotion? _motion;

    static AnimateEnterExit()
    {
        ChildProperty.Changed.AddClassHandler<AnimateEnterExit>((host, _) => host.MoveVisualChild());
    }

    public AnimateEnterExit()
    {
        _layout = new EnterExitLayout();
        _layout.Surface.OwnsLogicalChild = false;
        VisualChildren.Add(_layout);
    }

    public EnterTransition Enter
    {
        get => GetValue(EnterProperty);
        set => SetValue(EnterProperty, value);
    }

    public ExitTransition Exit
    {
        get => GetValue(ExitProperty);
        set => SetValue(ExitProperty, value);
    }

    public string? Label
    {
        get => GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    private void MoveVisualChild()
    {
        _layout.SetMotion(null);
        _motion?.Dispose();
        _motion = null;
        _layout.Surface.Child = null;
        if (Child is { }) VisualChildren.Remove(Child);
        _layout.Surface.Child = Child;
        InvalidateMeasure();
    }

    private void SynchronizeMotion()
    {
        AnimatedVisibilityScope? scope = IEnterExitScopeHost.FindAncestor(this)?.Scope;
        if (scope?.IsDisposed == true) scope = null;
        if (_motion?.Scope != scope)
        {
            _layout.SetMotion(null);
            _motion?.Dispose();
            _motion = scope is null ? null : new EnterExitMotion(scope, Label);
            _layout.SetMotion(_motion);
        }

        _motion?.UpdateTransitions(Enter, Exit);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        SynchronizeMotion();
        _layout.Measure(availableSize.Deflate(Padding));
        return _layout.DesiredSize.Inflate(Padding);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _layout.Arrange(new Rect(finalSize).Deflate(Padding));
        return finalSize;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == EnterProperty || change.Property == ExitProperty)
            _motion?.UpdateTransitions(Enter, Exit);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _layout.SetMotion(null);
        _motion?.Dispose();
        _motion = null;
        base.OnDetachedFromVisualTree(e);
    }
}
