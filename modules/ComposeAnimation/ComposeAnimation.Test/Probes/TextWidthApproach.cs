using System.ComponentModel;
using Avalonia;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test.Probes;

// Test fixture for width-only lookahead animation; not a public animation control.
// Only width animates; height follows the actual wrapped text (line counts change discretely).
internal sealed class TextWidthApproach : LookaheadDecorator
{
    public static readonly StyledProperty<double> TargetWidthProperty =
        AvaloniaProperty.Register<TextWidthApproach, double>(nameof(TargetWidth), 160,
            validate: value => double.IsFinite(value) && value > 0);

    public double TargetWidth { get => GetValue(TargetWidthProperty); set => SetValue(TargetWidthProperty, value); }
    public IFiniteAnimationSpec<double> AnimationSpec { get; set; } =
        new SpringSpec<double>(stiffness: Spring.StiffnessMediumLow, visibilityThreshold: 0.5);

    private FrameScope? _scope;
    private Animatable<double>? _width;
    private double _target;

    static TextWidthApproach()
    {
        AffectsMeasure<TextWidthApproach>(TargetWidthProperty);
    }

    protected override IEnumerable<AvaloniaProperty> LookaheadProperties => [TargetWidthProperty];

    private LookaheadTextBlock TextChild()
    {
        if (Child is not LookaheadTextBlock text || !double.IsNaN(text.Width) ||
            !double.IsNaN(text.Height) || Padding != default)
        {
            throw new NotSupportedException("TextWidthApproach requires an Auto-sized LookaheadTextBlock and no wrapper Padding.");
        }

        return text;
    }

    protected override LookaheadMeasureResult MeasureLayout(
        LookaheadMeasureContext context, LayoutConstraints constraints) =>
        MeasureText(context, constraints, TargetWidth);

    protected override LookaheadMeasureResult MeasureApproach(
        LookaheadMeasureContext context, LayoutConstraints constraints)
    {
        var target = context.Target!.MeasuredSize.Width;
        if (_width is null)
        {
            _scope = AnimationScope.Get(this);
            _target = target;
            _width = Animatable.Create(target);
            _width.PropertyChanged += WidthChanged;
        }
        if (_target != target)
        {
            _target = target;
            _ = AnimateWidth(_width, target);
        }
        return MeasureText(context, constraints, _width.Value);
    }

    private LookaheadMeasureResult MeasureText(
        LookaheadMeasureContext context, LayoutConstraints constraints, double desiredWidth)
    {
        var width = Math.Clamp(desiredWidth, constraints.MinWidth, constraints.MaxWidth);
        var text = context.Measure(TextChild(), new LayoutConstraints(width, width, 0, constraints.MaxHeight));
        return context.Layout(constraints.Constrain(text.DesiredSize), placement =>
            placement.Arrange(text, new Rect(placement.FinalSize)));
    }

    private void WidthChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(Animatable<double>.Value) or nameof(Animatable<double>.IsRunning))
        {
            Lookahead.InvalidateApproachMeasure(this);
        }
    }

    private async Task AnimateWidth(Animatable<double> width, double target)
    {
        try
        {
            await width.AnimateToAsync(_scope!, target, AnimationSpec);
        }
        catch (OperationCanceledException)
        {
            // A newer width or a detach ended this run.
        }
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_width is { } width)
        {
            width.PropertyChanged -= WidthChanged;
            width.Stop();
            _width = null;
            _scope = null;
        }
        base.OnDetachedFromVisualTree(e);
    }
}
