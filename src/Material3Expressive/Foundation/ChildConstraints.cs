using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.VisualTree;

namespace Material3Expressive.Foundation;

/// <summary>
/// Adapts Compose parent constraints at an explicit content boundary. Avalonia clips
/// DesiredSize, but uses a child's own Width/Height again during ArrangeCore.
/// Leave those values and their bindings live and constrain only conflicting limits.
/// </summary>
internal sealed class ChildConstraints
{
    private static readonly ConditionalWeakTable<Control, ChildConstraints> Attached = new();
    private Size _minimum;
    private Size _maximum;
    private Limit _minWidth, _minHeight, _maxWidth, _maxHeight;
    private bool _updating;

    // Bind the entire range. Repeating just Width, Height and minima in each template
    // would let an explicit size escape the owner's MaxWidth/MaxHeight during arrange.
    public static void BindToOwner(Layoutable part)
    {
        part[~Layoutable.WidthProperty] = new TemplateBinding(Layoutable.WidthProperty);
        part[~Layoutable.HeightProperty] = new TemplateBinding(Layoutable.HeightProperty);
        part[~Layoutable.MinWidthProperty] = new TemplateBinding(Layoutable.MinWidthProperty);
        part[~Layoutable.MinHeightProperty] = new TemplateBinding(Layoutable.MinHeightProperty);
        part[~Layoutable.MaxWidthProperty] = new TemplateBinding(Layoutable.MaxWidthProperty);
        part[~Layoutable.MaxHeightProperty] = new TemplateBinding(Layoutable.MaxHeightProperty);
    }

    public static void Apply(Control? child, Size available, Size minimum = default, Thickness padding = default)
    {
        if (child is null) return;
        if (padding != default && child.GetVisualParent() is Layoutable { UseLayoutRounding: true } parent)
            padding = LayoutHelper.RoundLayoutThickness(padding, LayoutHelper.GetLayoutScale(parent));
        var bounds = Attached.GetValue(child, static c =>
        {
            var value = new ChildConstraints();
            c.PropertyChanged += value.OnChanged;
            return value;
        });
        bounds._maximum = available.Deflate(padding);
        bounds._minimum = minimum.Deflate(padding).Constrain(bounds._maximum);
        bounds.Update(child);
    }

    private void OnChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        var child = (Control)sender!;
        if (e.Property == Visual.VisualParentProperty)
        {
            child.PropertyChanged -= OnChanged;
            Attached.Remove(child);
            _minWidth.Clear();
            _minHeight.Clear();
            _maxWidth.Clear();
            _maxHeight.Clear();
        }
        // A width change can leave DesiredSize unchanged at the cap, so a new parent
        // measurement is not guaranteed. Keep live bindings constrained in that case too.
        else if (!_updating && (e.Property == Layoutable.WidthProperty || e.Property == Layoutable.HeightProperty ||
                 e.Property == Layoutable.MarginProperty || e.Property == Layoutable.MinWidthProperty ||
                 e.Property == Layoutable.MinHeightProperty || e.Property == Layoutable.MaxWidthProperty ||
                 e.Property == Layoutable.MaxHeightProperty))
            Update(child);
    }

    private void Update(Control child)
    {
        _updating = true;
        try
        {
            var margin = child.UseLayoutRounding
                ? LayoutHelper.RoundLayoutThickness(child.Margin, LayoutHelper.GetLayoutScale(child))
                : child.Margin;
            var min = _minimum.Deflate(margin);
            var max = _maximum.Deflate(margin);
            _minWidth.SetMinimum(child, Layoutable.MinWidthProperty, min.Width, max.Width);
            _minHeight.SetMinimum(child, Layoutable.MinHeightProperty, min.Height, max.Height);
            _maxWidth.SetMaximum(child, Layoutable.MaxWidthProperty, child.Width, max.Width);
            _maxHeight.SetMaximum(child, Layoutable.MaxHeightProperty, child.Height, max.Height);
        }
        finally { _updating = false; }
    }

    private struct Limit
    {
        private IDisposable? _contribution;
        private double _value;

        public void SetMinimum(Control child, StyledProperty<double> property, double min, double max)
        {
            var own = child.GetBaseValue(property) is { HasValue: true } value ? value.Value : 0;
            Set(child, property, own < min ? min : own > max ? max : null);
        }

        public void SetMaximum(Control child, StyledProperty<double> property, double size, double max)
        {
            var own = child.GetBaseValue(property);
            Set(child, property, size > max && (!own.HasValue || own.Value > max) ? max : null);
        }

        public void Clear()
        {
            _contribution?.Dispose();
            _contribution = null;
        }

        private void Set(Control child, StyledProperty<double> property, double? limit)
        {
            if (_contribution is not null && _value == limit) return;
            Clear();
            if (limit is { } value)
                _contribution = child.SetValue(property, _value = value, BindingPriority.Animation);
        }
    }
}
