using Avalonia.Controls;

namespace ComposeAnimation;

/// <summary>
/// Animates index changes of surviving containers on an ordinary non-virtualizing
/// panel. A new container starts at its destination. Controls supplied as their
/// own items keep their existing layout and state.
/// </summary>
/// <remarks>
/// Keep the existing ItemTemplate. Use an ItemContainerTheme targeting
/// <see cref="MotionSlot"/> to set the curve. A collection move can recreate the
/// moved item's container while its surviving neighbors animate.
/// </remarks>
public sealed class MotionItemsControl : ItemsControl
{
    private sealed class ItemSlot : MotionSlot
    {
        protected override Type StyleKeyOverride => typeof(MotionSlot);
    }

    protected override Type StyleKeyOverride => typeof(ItemsControl);

    protected override Control CreateContainerForItemOverride(object? item, int index, object? recycleKey) =>
        new ItemSlot { Child = base.CreateContainerForItemOverride(item, index, recycleKey) };

    protected override void PrepareContainerForItemOverride(Control container, object? item, int index)
    {
        if (container is ItemSlot slot)
        {
            slot.LayoutState = index;
            base.PrepareContainerForItemOverride(slot.Child!, item, index);
        }
        else
        {
            base.PrepareContainerForItemOverride(container, item, index);
        }
    }

    protected override void ContainerIndexChangedOverride(Control container, int oldIndex, int newIndex)
    {
        if (container is ItemSlot slot)
        {
            slot.LayoutState = newIndex;
        }
    }

    protected override void ClearContainerForItemOverride(Control container)
    {
        base.ClearContainerForItemOverride(container is ItemSlot slot ? slot.Child! : container);
    }
}
