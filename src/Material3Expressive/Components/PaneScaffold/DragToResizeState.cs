// DragToResizeState.kt at the fixed AndroidX baseline. Apache-2.0.
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

public enum DockedEdge { Top, Bottom, Start, End }
public enum PaneResizeMode { Expanded, Collapsed, Dragged, Default }

/// <summary>Drag deltas and measured size are physical pixels. Limits are in DIP.</summary>
public sealed class DragToResizeState(DockedEdge dockedEdge, double? minSize = null, double? maxSize = null)
{
    public DockedEdge DockedEdge { get; } = dockedEdge;
    public double? MinSize { get; } = minSize;
    public double? MaxSize { get; } = maxSize;
    public PaneResizeMode CurrentMode { get; private set; } = PaneResizeMode.Default;
    public float Size { get; private set; } = float.NaN;
    internal bool Horizontal => DockedEdge is DockedEdge.Start or DockedEdge.End;
    private bool? _reverse;
    private float _minimum, _maximum;
    private float _measured = float.NaN, _dragged = float.NaN;
    private WeakReference<ThreePaneScaffold>? _owner;

    internal int Measure(ThreePaneScaffold owner, int preferred, int available, float scale, bool rtl)
    {
        if (_owner is null || !_owner.TryGetTarget(out var prior) || prior != owner) _owner = new(owner);
        _reverse ??= DockedEdge == DockedEdge.Bottom || Horizontal && (DockedEdge == DockedEdge.End) != rtl;
        _minimum = MathUtils.DipToPx((float)(MinSize ?? 48), scale);
        _maximum = MaxSize is { } limit ? Math.Min(available, MathUtils.DipToPx((float)limit, scale)) : available;
        _measured = preferred;
        SetSize(float.IsNaN(Size) ? Target(CurrentMode) : Size);
        return (int)Size;
    }

    private void SetSize(float value)
    {
        if (_minimum <= _maximum)
        {
            if (value <= _minimum) { value = _minimum; CurrentMode = PaneResizeMode.Collapsed; }
            else if (value >= _maximum) { value = _maximum; CurrentMode = PaneResizeMode.Expanded; }
        }
        Size = value;
    }

    private float Target(PaneResizeMode mode) => mode switch
    {
        PaneResizeMode.Expanded => _maximum,
        PaneResizeMode.Collapsed => _minimum,
        PaneResizeMode.Default => float.IsNaN(_dragged) ? _measured : _dragged,
        _ => Size
    };

    public void DispatchRawDelta(float delta)
    {
        if (float.IsNaN(Size)) return;
        CurrentMode = PaneResizeMode.Dragged;
        SetSize(Size + (_reverse == true ? -delta : delta));
        _dragged = Size;
        if (_owner?.TryGetTarget(out var owner) == true) owner.InvalidateArrange();
    }

    internal PaneResizeMode NextMode => CurrentMode switch
    {
        PaneResizeMode.Expanded => PaneResizeMode.Collapsed,
        PaneResizeMode.Collapsed => PaneResizeMode.Default,
        _ => PaneResizeMode.Expanded
    };

    public Task CycleAsync()
    {
        if (float.IsNaN(Size) || _owner is null || !_owner.TryGetTarget(out var owner) || !owner.IsAttachedToVisualTree())
            return Task.CompletedTask;
        var next = NextMode;
        var target = Target(next);
        var snap = CurrentMode == PaneResizeMode.Default;
        CurrentMode = next;
        if (snap)
        {
            SetSize(target);
            owner.InvalidateArrange();
            return Task.CompletedTask;
        }
        return Animate(owner, target);
    }

    private async Task Animate(ThreePaneScaffold owner, float target)
    {
        using var scope = AnimationScope.CreateAttachment(owner, "Levitated pane size");
        await SuspendAnimation.AnimateAsync(scope, new FloatConverter(), Size, target, 0f, new SpringSpec<float>(),
            (value, _) => { SetSize(value); owner.InvalidateArrange(); }, scope.Lifetime);
    }
}
