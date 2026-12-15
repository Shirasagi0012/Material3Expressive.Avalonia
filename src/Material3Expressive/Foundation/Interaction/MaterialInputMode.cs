using System.Runtime.CompilerServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia;
using Avalonia.Controls.Primitives;

namespace Material3Expressive.Foundation.Interaction;

// Core RootNodeOwner.skiko.kt and Indication.skiko.kt: input mode filters only
// indication FocusInteraction, while elevation observes the original source.
internal sealed class MaterialInputMode
{
    private static readonly ConditionalWeakTable<TopLevel, MaterialInputMode> Windows = new();
    private bool _isKeyboard = true;
    internal bool HasMousePosition { get; private set; }
    internal bool IsKeyboard
    {
        get => _isKeyboard;
        private set
        {
            if (_isKeyboard == value) return;
            _isKeyboard = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
    internal event EventHandler? Changed;

    private MaterialInputMode(TopLevel window) => Observe(window);

    private void Observe(TopLevel window)
    {
        // PointerOverPreProcessor sends Enter from the hit element up to the
        // root. While processing the first Enter, each target can tell
        // whether Core could synthesize a Move from a previous mouse position.
        HasMousePosition |= window.IsPointerOver;
        window.PointerEntered += (_, e) =>
        {
            if (e.Pointer.Type == PointerType.Mouse) HasMousePosition = true;
        };
        window.AddHandler(InputElement.PointerPressedEvent, ObservePointer,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        window.AddHandler(InputElement.PointerReleasedEvent, ObservePointer,
            RoutingStrategies.Tunnel, handledEventsToo: true);
        // Core switches back through focus navigation, rather than synthesizing focus
        // indications when a key is typed into an already pointer-focused control.
        window.AddHandler(InputElement.KeyDownEvent, (_, e) =>
        {
            if (e.Key == Key.Tab) IsKeyboard = true;
        }, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    // Compose keeps one input mode per window, and its popups share it. A native popup is its own
    // TopLevel: with a separate default-keyboard mode, a submenu parent that Avalonia focuses
    // programmatically when its submenu opens showed the focus layer instead of pointer hover.
    internal static MaterialInputMode? For(Control owner)
    {
        if (TopLevel.GetTopLevel(owner) is not { } window)
            return null;
        var root = window;
        while (root is PopupRoot { Parent: Visual host }
               && TopLevel.GetTopLevel(host) is { } parent && !ReferenceEquals(parent, root))
            root = parent;
        if (Windows.TryGetValue(window, out var known))
            return known;
        var mode = Windows.GetValue(root, static w => new MaterialInputMode(w));
        if (!ReferenceEquals(root, window))
        {
            mode.Observe(window);
            Windows.AddOrUpdate(window, mode);
        }
        return mode;
    }

    // Desktop Core RootNodeOwner switches mode only for an event with a button.
    // Avalonia exposes a primary-button flag even for a finger on the screen.
    internal static bool IsDesktopTouch(IPointer? pointer) => pointer?.Type == PointerType.Touch &&
        (OperatingSystem.IsWindows() || OperatingSystem.IsLinux() || OperatingSystem.IsMacOS());

    private void ObservePointer(object? sender, PointerEventArgs e)
    {
        if (!IsDesktopTouch(e.Pointer)) IsKeyboard = false;
    }

    internal void ObserveFocusNavigation(NavigationMethod method, IPointer? pointer = null)
    {
        if (method == NavigationMethod.Pointer && !IsDesktopTouch(pointer)) IsKeyboard = false;
        else if (method is NavigationMethod.Tab or NavigationMethod.Directional) IsKeyboard = true;
    }
}
