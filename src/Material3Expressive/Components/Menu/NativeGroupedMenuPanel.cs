// GroupedMenuSample and Menu.kt at the pinned Material3 revision.
using System.Collections.Specialized;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

// The native presenter uses StackPanel.Children for selection, keyboard navigation
// and container lookup. Only the visual tree gets an extra level for group surfaces.
internal sealed class NativeGroupedMenuPanel : StackPanel
{
    private readonly StackPanel _groups = new() { Spacing = MenuDefaults.GroupSpacing };
    private bool _changed;

    public NativeGroupedMenuPanel()
    {
        LogicalChildren.Add(_groups);
        VisualChildren.Add(_groups);
    }

    protected override void ChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        // Controls uses Remove for a reset. Do not let Panel also add these
        // visuals directly, or change the logical owner supplied by MenuBase.
        _changed = true;
        InvalidateMeasure();
        if (e.Action == NotifyCollectionChangedAction.Move) return;
        if (e.OldItems is not null)
            foreach (Control child in e.OldItems)
            {
                child.PropertyChanged -= ChildChanged;
                if (child.GetVisualParent() is Slot slot) slot.Release();
            }
        if (e.NewItems is not null)
            foreach (Control child in e.NewItems)
                child.PropertyChanged += ChildChanged;
    }

    private void ChildChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != IsVisibleProperty && e.Property != MenuItem.HeaderProperty) return;
        _changed = true;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        if (_changed) UpdateGroups();
        _groups.Measure(availableSize);
        return _groups.DesiredSize;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        _groups.Arrange(new Rect(finalSize));
        return finalSize;
    }

    private void UpdateGroups()
    {
        _changed = false;
        List<List<Control>> sections = [];
        List<Control>? section = null;
        foreach (var child in Children)
        {
            var separator = child is Separator or MenuItem { Header: "-" };
            if (separator || !child.IsVisible)
            {
                if (child.GetVisualParent() is Slot old) old.Release();
                if (separator && child.IsVisible) section = null;
                continue;
            }
            if (section is null) sections.Add(section = []);
            section.Add(child);
        }

        for (var i = 0; i < sections.Count; ++i)
        {
            if (i == _groups.Children.Count)
                _groups.Children.Add(new DropdownMenuGroup { ShadowElevation = 0 });
            var group = (DropdownMenuGroup)_groups.Children[i];
            group.Shapes = MenuDefaults.GroupShape(i, sections.Count);
            var rows = sections[i];
            for (var j = 0; j < rows.Count; ++j)
            {
                var item = rows[j];
                var slot = item.GetVisualParent() as Slot ?? new Slot(item);
                if (j >= group.Items.Count || !ReferenceEquals(group.Items[j], slot))
                {
                    slot.RemoveFromGroup();
                    group.Items.Insert(j, slot);
                }
                slot.ApplyCorners(MenuDefaults.ItemShape(j, rows.Count).Shape);
            }
        }
        while (_groups.Children.Count > sections.Count)
            _groups.Children.RemoveAt(_groups.Children.Count - 1);
    }

    private sealed class Slot : Control
    {
        private readonly Control _item;
        private IDisposable? _corners;
        private CornerRadius? _radius;

        public Slot(Control item)
        {
            _item = item;
            VisualChildren.Add(item);
        }

        public void ApplyCorners(CornerRadius? radius)
        {
            if (_radius == radius || _item is not MenuItem menuItem) return;
            _radius = radius;
            _corners?.Dispose();
            _corners = radius.HasValue
                ? menuItem.SetValue(TemplatedControl.CornerRadiusProperty, radius.Value, BindingPriority.StyleTrigger)
                : null;
        }

        public void RemoveFromGroup() => (Parent as DropdownMenuGroup)?.Items.Remove(this);

        public void Release()
        {
            RemoveFromGroup();
            VisualChildren.Remove(_item);
            _corners?.Dispose();
        }
    }
}
