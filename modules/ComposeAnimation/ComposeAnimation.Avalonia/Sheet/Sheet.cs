using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// Connects a compact control with a vertically expanding view in the same visual tree.
/// Set IsOpen on the expanded view in place of IsVisible. Mark the corresponding parts
/// inside each region with a local name. The views can mount in either order.
/// </summary>
public sealed class Sheet : AvaloniaObject
{
    /// <summary>The compact view that supplies the closed position.</summary>
    public static readonly AttachedProperty<Control?> FromProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, Control?>("From");

    /// <summary>Optional background content. Synchronous button commands here may launch from a row.</summary>
    public static readonly AttachedProperty<Control?> BackdropProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, Control?>("Backdrop");

    /// <summary>
    /// The committed destination. Bind a Boolean to enable the sheet. Clearing the value
    /// returns visibility to the application. Dragging writes at most once, at release.
    /// </summary>
    public static readonly AttachedProperty<bool?> IsOpenProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, bool?>("IsOpen", defaultBindingMode: BindingMode.TwoWay);

    /// <summary>A unique, case-sensitive name in the compact, expanded or launch region.</summary>
    public static readonly AttachedProperty<string?> PartProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, string?>("Part");

    /// <summary>Whether a pointer press in this subtree can start a sheet drag.</summary>
    public static readonly AttachedProperty<bool> IsDragEnabledProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, bool>("IsDragEnabled", true, inherits: true);

    public static Control? GetFrom(Control view) => view.GetValue(FromProperty);
    public static void SetFrom(Control view, Control? value) => view.SetValue(FromProperty, value);
    public static Control? GetBackdrop(Control view) => view.GetValue(BackdropProperty);
    public static void SetBackdrop(Control view, Control? value) => view.SetValue(BackdropProperty, value);
    public static bool? GetIsOpen(Control view) => view.GetValue(IsOpenProperty);
    public static void SetIsOpen(Control view, bool? value) => view.SetValue(IsOpenProperty, value);
    public static string? GetPart(Control view) => view.GetValue(PartProperty);
    public static void SetPart(Control view, string? value) => view.SetValue(PartProperty, value);
    public static bool GetIsDragEnabled(Control view) => view.GetValue(IsDragEnabledProperty);
    public static void SetIsDragEnabled(Control view, bool value) => view.SetValue(IsDragEnabledProperty, value);

    /// <summary>
    /// Opens the sheet from the current geometry of a source control, preserving the IsOpen binding.
    /// Missing source parts use the compact view. The launch applies only to this opening.
    /// </summary>
    public static void OpenFrom(Control sheet, Control source)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(source);
        if (sheet.GetValue(ConnectionProperty)?.session is { } session)
        {
            session.OpenFrom(source);
        }
        else
        {
            sheet.SetCurrentValue(IsOpenProperty, true);
        }
    }

    private static readonly AttachedProperty<Sheet?> ConnectionProperty =
        AvaloniaProperty.RegisterAttached<Sheet, Control, Sheet?>("Connection");

    static Sheet()
    {
        FromProperty.Changed.AddClassHandler<Control>(static (view, _) => Bind(view));
        BackdropProperty.Changed.AddClassHandler<Control>(static (view, _) => Bind(view));
        IsOpenProperty.Changed.AddClassHandler<Control>(static (view, _) =>
        {
            if (GetIsOpen(view) is { } open)
            {
                if (view.GetValue(ConnectionProperty) is { } sheet)
                {
                    sheet.Navigate(open);
                    return;
                }
                view.AttachedToVisualTree -= Attach;
                view.DetachedFromVisualTree -= Detach;
                view.AttachedToVisualTree += Attach;
                view.DetachedFromVisualTree += Detach;
                Bind(view);
            }
            else
            {
                view.AttachedToVisualTree -= Attach;
                view.DetachedFromVisualTree -= Detach;
                Unbind(view);
            }
        });
    }

    private static void Attach(object? sender, VisualTreeAttachmentEventArgs e) => Bind((Control)sender!);
    private static void Detach(object? sender, VisualTreeAttachmentEventArgs e) => Unbind((Control)sender!);

    private static void Bind(Control view)
    {
        Unbind(view);
        // Releasing the old contributions can synchronously bind a new pair.
        if (view.GetValue(ConnectionProperty) != null)
        {
            return;
        }
        if (view.IsAttachedToVisualTree() && TopLevel.GetTopLevel(view) != null && GetIsOpen(view).HasValue)
        {
            var sheet = new Sheet(view);
            view.SetValue(ConnectionProperty, sheet);
            sheet.Connect();
        }
    }

    private static void Unbind(Control view)
    {
        if (view.GetValue(ConnectionProperty) is { } sheet)
        {
            view.ClearValue(ConnectionProperty);
            foreach (var peer in sheet.peers)
            {
                peer.AttachedToVisualTree -= sheet.Attached;
                peer.DetachedFromVisualTree -= sheet.Detached;
            }
            sheet.session?.Dispose();
            sheet.hidden?.Dispose();
        }
    }

    private readonly Control view;
    private readonly Control[] peers;
    private SheetSession? session;
    private SheetContributions? hidden;

    private Sheet(Control view)
    {
        this.view = view;
        var compact = GetFrom(view);
        var backdrop = GetBackdrop(view);
        if (compact == null || compact == view || backdrop == view)
        {
            peers = [];
            return;
        }
        peers = backdrop == null || backdrop == compact ? [compact] : [compact, backdrop];
        foreach (var peer in peers)
        {
            peer.AttachedToVisualTree += Attached;
            peer.DetachedFromVisualTree += Detached;
        }
    }

    private void Attached(object? sender, VisualTreeAttachmentEventArgs e) => Connect();

    private void Detached(object? sender, VisualTreeAttachmentEventArgs e)
    {
        var retired = session;
        session = null;
        retired?.Dispose();
        if (view.GetValue(ConnectionProperty) == this)
        {
            ShowNative();
        }
    }

    // A control template may mount a peer later. An unpaired sheet still respects IsOpen.
    private void Connect()
    {
        if (session != null || view.GetValue(ConnectionProperty) != this)
        {
            return;
        }
        Visual? common = view;
        foreach (var peer in peers)
        {
            if (!peer.IsAttachedToVisualTree() || peer.IsVisualAncestorOf(view) ||
                view.IsVisualAncestorOf(peer))
            {
                ShowNative();
                return;
            }
            common = common.FindCommonVisualAncestor(peer);
        }
        if (peers.Length > 0 && common is Control host)
        {
            // Initialize can disconnect a peer and acquire a new visibility override.
            using var prior = hidden;
            hidden = null;
            session = new SheetSession(host, peers[0], view);
            session.Initialize();
        }
        else
        {
            ShowNative();
        }
    }

    private void Navigate(bool open)
    {
        if (session != null)
        {
            session.Navigate(open);
        }
        else
        {
            ShowNative();
        }
    }

    private void ShowNative()
    {
        if (GetIsOpen(view) != false)
        {
            var prior = hidden;
            hidden = null;
            prior?.Dispose();
        }
        else if (hidden == null)
        {
            hidden = new SheetContributions();
            hidden.Set(view, Visual.IsVisibleProperty, false);
        }
    }
}
