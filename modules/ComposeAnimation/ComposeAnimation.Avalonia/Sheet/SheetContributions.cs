using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Media;

namespace ComposeAnimation;

// The application can retire this phase from a property notification before
// SetValue or Bind has returned its handle.
internal sealed class SheetContributions : IDisposable
{
    private List<IDisposable>? values = [];
    internal bool IsDisposed => values == null;

    private void Add(IDisposable handle)
    {
        if (values == null)
        {
            handle.Dispose();
        }
        else
        {
            values.Add(handle);
        }
    }

    internal void Set<T>(Control view, StyledProperty<T> property, T value)
    {
        if (!IsDisposed)
        {
            Add(view.SetValue(property, value, BindingPriority.Animation)!);
        }
    }

    internal MatrixTransform Transform(Control view)
    {
        var transform = new MatrixTransform();
        Set(view, Visual.RenderTransformOriginProperty, RelativePoint.TopLeft);
        Set(view, Visual.RenderTransformProperty, transform);
        return transform;
    }

    internal Action<double> Fade(Control view)
    {
        var sample = new AnimationSampleObservable<double>(view.Opacity);
        if (!IsDisposed)
        {
            Add(view.Bind(Visual.OpacityProperty, sample, BindingPriority.Animation));
        }
        return level => sample.Publish(level * view.GetBaseValue(Visual.OpacityProperty).GetValueOrDefault(1d));
    }

    public void Dispose()
    {
        if (values is not { } current)
        {
            return;
        }
        values = null;
        for (var i = current.Count - 1; i >= 0; --i)
        {
            current[i].Dispose();
        }
    }
}
