using System;
using Avalonia;
using Avalonia.Layout;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

// TabSamples.kt / FancyAnimatedIndicatorWithModifier: the leading edge moves first.
public sealed class ElasticTabIndicator : TabIndicatorLayout
{
    private AnimationChildScope? _scope;
    private Animatable<float>? _start, _end;
    private float _startTarget, _endTarget;
    private int _selection;
    private IDisposable? _pendingResize;
    private double _left, _width;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _scope = AnimationScope.Get(this).CreateChild("Custom elastic tab indicator");
    }
    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _scope?.Dispose(); _scope = null; _start = _end = null;
        _pendingResize = null;
        base.OnDetachedFromVisualTree(e);
    }
    protected override Size MeasureIndicator(Size availableSize)
    {
        if (SelectedIndex < 0 || SelectedIndex >= TabPositions.Count) return default;
        var position = TabPositions[SelectedIndex];
        if (_start is null && _scope is { } scope)
        {
            _selection = SelectedIndex;
            _start = new Animatable<float>(new FloatConverter(), _startTarget = (float)position.Left, .01f);
            _end = new Animatable<float>(new FloatConverter(), _endTarget = (float)position.Right, .01f);
            scope.SubscribeValue(_start, _ => InvalidateMeasure());
            scope.SubscribeValue(_end, _ => InvalidateMeasure());
        }
        if (_scope is { } motion && _start is { } start && _end is { } end &&
            (_selection != SelectedIndex || _startTarget != (float)position.Left || _endTarget != (float)position.Right))
        {
            _startTarget = (float)position.Left;
            _endTarget = (float)position.Right;
            // Selection is read by the layout lambda directly. Resizing a tab's
            // content first recomposes that tab, after this frame's spring sample.
            if (_selection == SelectedIndex)
                _pendingResize ??= motion.ScheduleFrameCommit(Retarget);
            else
            {
                _selection = SelectedIndex;
                _pendingResize?.Dispose();
                Retarget();
            }

            void Retarget()
            {
                _pendingResize = null;
                Animate(end, _endTarget, trailing: true);
                Animate(start, _startTarget, trailing: false);
            }

            void Animate(Animatable<float> value, float target, bool trailing)
            {
                if (value.TargetValue == target) return;
                _ = motion.Launch(async ct =>
                {
                    if (target != (trailing ? _endTarget : _startTarget)) return;
                    var stiffness = (value.TargetValue < target) == trailing ? 1000f : 50f;
                    await value.AnimateToAsync(motion, target, new SpringSpec<float>(1, stiffness, .01f), cancellationToken: ct);
                }, "Elastic indicator edge");
            }
        }
        var density = (float)LayoutHelper.GetLayoutScale(this);
        int Px(double value) => (int)MathF.Floor((float)value * density + .5f);
        var startPx = Px(_start?.Value ?? position.Left);
        var endPx = Px(_end?.Value ?? position.Right);
        _left = (startPx - (IsScrollable ? (Px(position.Width) - Px(position.ContentWidth)) / 2 : 0)) / (double)density;
        _width = (endPx - startPx) / (double)density;
        Child?.Measure(new Size(_width, availableSize.Height));
        return availableSize;
    }
    protected override Size ArrangeIndicator(Size finalSize)
    {
        Child?.Arrange(new Rect(_left, 0, _width, finalSize.Height));
        return finalSize;
    }
}
