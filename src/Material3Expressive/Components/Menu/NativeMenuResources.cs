using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Material3Expressive.Components;

internal static class NativeMenuResources
{
    public static readonly AttachedProperty<bool> ForwardPopupOwnerChangesProperty =
        AvaloniaProperty.RegisterAttached<MenuBase, bool>("ForwardPopupOwnerChanges", typeof(NativeMenuResources));

    private static readonly AttachedProperty<Action?> DisconnectProperty =
        AvaloniaProperty.RegisterAttached<MenuBase, Action?>("Disconnect", typeof(NativeMenuResources));

    static NativeMenuResources()
    {
        ForwardPopupOwnerChangesProperty.Changed.AddClassHandler<MenuBase>((menu, _) =>
        {
            if (GetForwardPopupOwnerChanges(menu))
            {
                menu.AttachedToVisualTree += OnAttached;
                menu.DetachedFromVisualTree += OnDetached;
                if (menu.IsAttachedToVisualTree()) Connect(menu);
            }
            else
            {
                menu.AttachedToVisualTree -= OnAttached;
                menu.DetachedFromVisualTree -= OnDetached;
                Disconnect(menu);
            }
        });
    }

    public static bool GetForwardPopupOwnerChanges(MenuBase menu) => menu.GetValue(ForwardPopupOwnerChangesProperty);
    public static void SetForwardPopupOwnerChanges(MenuBase menu, bool value) => menu.SetValue(ForwardPopupOwnerChangesProperty, value);

    private static void OnAttached(object? sender, VisualTreeAttachmentEventArgs e) => Connect((MenuBase)sender!);
    private static void OnDetached(object? sender, VisualTreeAttachmentEventArgs e) => Disconnect((MenuBase)sender!);

    private static void Connect(MenuBase menu)
    {
        if (menu.GetValue(DisconnectProperty) is not null ||
            menu.Parent is not Popup { Parent: { } owner } popup ||
            ((ILogical)owner).LogicalChildren.Contains(popup))
            return;

        // Avalonia's SetPopupParent establishes the lookup path for native flyouts and
        // ContextMenu without inserting the Popup into the owner's notification traversal.
        // Reuse the same sequence so the framework can deduplicate its usual propagation.
        void Forward(object? sender, ResourcesChangedEventArgs e) => ((ILogical)popup).NotifyResourcesChanged(e);

        owner.ResourcesChanged += Forward;
        menu.SetValue(DisconnectProperty, () => owner.ResourcesChanged -= Forward);
    }

    private static void Disconnect(MenuBase menu)
    {
        menu.GetValue(DisconnectProperty)?.Invoke();
        menu.ClearValue(DisconnectProperty);
    }
}
