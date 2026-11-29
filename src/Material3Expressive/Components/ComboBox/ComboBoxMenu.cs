using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal sealed class ComboBoxPopupChrome : Panel
{
    private ComboBox? _owner;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _owner = TemplatedParent as ComboBox;
        if (_owner == null) return;
        var popup = _owner.GetTemplateDescendants().OfType<Popup>().FirstOrDefault(p => p.Name == "PART_Popup");
        if (popup != null && !popup.Styles.OfType<Style>().Any(style => style.Setters.OfType<Setter>().Any(setter => setter.Property == Visual.ClipToBoundsProperty)))
        {
            popup.Styles.Add(new Style(s => s.OfType<OverlayPopupHost>()) { Setters = { new Setter(Visual.ClipToBoundsProperty, false) } });
            popup.Styles.Add(new Style(s => s.OfType<OverlayPopupHost>().Template().OfType<LayoutTransformControl>())
                { Setters = { new Setter(Visual.ClipToBoundsProperty, false) } });
        }
        _owner.LayoutUpdated += UpdateAvailableHeight;
        UpdateAvailableHeight(null, EventArgs.Empty);
        _owner.ContainerPrepared += OnPrepared;
        _owner.ContainerIndexChanged += OnIndex;
        _owner.PropertyChanged += OwnerChanged;
        AssignAll();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_owner != null)
        {
            _owner.LayoutUpdated -= UpdateAvailableHeight;
            _owner.ContainerPrepared -= OnPrepared;
            _owner.ContainerIndexChanged -= OnIndex;
            _owner.PropertyChanged -= OwnerChanged;
        }
        _owner = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void UpdateAvailableHeight(object? sender, EventArgs e)
    {
        if (_owner is not { } anchor || TopLevel.GetTopLevel(anchor) is not { } window ||
            anchor.TranslatePoint(default, window) is not { } origin) return;

        MaxHeight = ExposedDropdownMenu.CalculateMaxHeight(new Rect(origin, anchor.Bounds.Size),
            window.ClientSize.Height, window.RenderScaling);
    }

    private void OnPrepared(object? sender, ContainerPreparedEventArgs e)
    {
        // The panel raises this before the container is visible to ContainerFromIndex.
        Assign(e.Container, e.Index);
        AssignAll();
    }

    private void OnIndex(object? sender, ContainerIndexChangedEventArgs e)
    {
        Assign(e.Container, e.NewIndex);
        AssignAll();
    }

    private void OwnerChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ItemsControl.ItemCountProperty || e.Property == ComboBox.IsDropDownOpenProperty) AssignAll();
    }

    private void Assign(Control? container, int index)
    {
        if (_owner != null && index >= 0 && container is ComboBoxItem item)
            MaterialComboBox.SetItemShapes(item, MenuDefaults.ItemShape(index, _owner.ItemCount));
    }

    private void AssignAll()
    {
        if (_owner == null) return;
        var count = _owner.ItemCount;
        for (var i = 0; i < count; i++)
            Assign(_owner.ContainerFromIndex(i), i);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = new Size();
        foreach (var child in Children)
        {
            child.Measure(availableSize);
            size = new Size(Math.Max(size.Width, child.DesiredSize.Width), Math.Max(size.Height, child.DesiredSize.Height));
        }
        return size;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (var child in Children) child.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
