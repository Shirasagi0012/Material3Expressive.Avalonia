// Dialog.skiko.kt and Popup.skiko.kt at the pinned Compose desktop baseline.
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;

namespace Material3Expressive.Foundation.Rendering;

public sealed partial class MaterialWindowInsets
{
    /// <summary>Host override of physical system bar insets in DIP. Null reads the window's safe area.</summary>
    public static readonly AttachedProperty<Thickness?> SystemBarsOverrideProperty =
        AvaloniaProperty.RegisterAttached<MaterialWindowInsets, TopLevel, Thickness?>("SystemBarsOverride", validate: ValidInsets);
    public static Thickness? GetSystemBarsOverride(TopLevel window) => window.GetValue(SystemBarsOverrideProperty);
    public static void SetSystemBarsOverride(TopLevel window, Thickness? value) => window.SetValue(SystemBarsOverrideProperty, value);

    /// <summary>Host override of physical keyboard insets in DIP, including any system bar beneath it. Null reads InputPane.</summary>
    public static readonly AttachedProperty<Thickness?> SoftwareKeyboardOverrideProperty =
        AvaloniaProperty.RegisterAttached<MaterialWindowInsets, TopLevel, Thickness?>("SoftwareKeyboardOverride", validate: ValidInsets);
    public static Thickness? GetSoftwareKeyboardOverride(TopLevel window) => window.GetValue(SoftwareKeyboardOverrideProperty);
    public static void SetSoftwareKeyboardOverride(TopLevel window, Thickness? value) => window.SetValue(SoftwareKeyboardOverrideProperty, value);

    private static bool ValidInsets(Thickness? value) => value is not { } t ||
        (t.Left >= 0 && t.Top >= 0 && t.Right >= 0 && t.Bottom >= 0 && double.IsFinite(t.Left + t.Top + t.Right + t.Bottom));
}

/// <summary>Subscription to a window's safe area and optionally its input pane.</summary>
internal sealed class PlatformWindowInsets : IDisposable
{
    private readonly TopLevel _window;
    private readonly IInsetsManager? _bars;
    private readonly IInputPane? _pane;
    private readonly Action _changed;
    private readonly bool _observeKeyboard;

    internal PlatformWindowInsets(TopLevel window, Action changed, bool observeKeyboard = false)
    {
        _window = window;
        _changed = changed;
        _observeKeyboard = observeKeyboard;
        _bars = window.InsetsManager;
        _pane = observeKeyboard ? window.InputPane : null;
        if (_bars is not null) _bars.SafeAreaChanged += Changed;
        if (_pane is not null) _pane.StateChanged += Changed;
        window.ScalingChanged += Changed;
        window.PropertyChanged += WindowChanged;
    }

    private void Changed(object? sender, EventArgs e) => _changed();

    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == TopLevel.ClientSizeProperty || e.Property == MaterialWindowInsets.SystemBarsOverrideProperty
            || _observeKeyboard && e.Property == MaterialWindowInsets.SoftwareKeyboardOverrideProperty)
            _changed();
    }

    internal Thickness Read(bool usePlatformInsets, bool useSoftwareKeyboardInset = false)
    {
        var size = _window.ClientSize;
        var scale = _window.RenderScaling;
        var safe = _bars?.SafeAreaPadding ?? default;
        var bars = usePlatformInsets ? MaterialWindowInsets.GetSystemBarsOverride(_window) ?? safe : default;
        var ime = useSoftwareKeyboardInset ? MaterialWindowInsets.GetSoftwareKeyboardOverride(_window) ??
            KeyboardInsets(size, safe, _pane?.State, _pane?.OccludedRect ?? default, scale) : default;
        double Edge(double a, double b, double length) =>
            MathUtils.DipToPx(Math.Clamp(Math.Max(a, b), 0, length), scale) / scale;
        return new Thickness(Edge(bars.Left, ime.Left, size.Width), Edge(bars.Top, ime.Top, size.Height),
            Edge(bars.Right, ime.Right, size.Width), Edge(bars.Bottom, ime.Bottom, size.Height));
    }

    internal static Thickness KeyboardInsets(Size size, Thickness bars, InputPaneState? state, Rect bounds, double scale)
    {
        if (state != InputPaneState.Open) return default;
        // Avalonia 12.1.5 on Android omits the navigation bar from the keyboard rectangle.
        // A floating or off-window keyboard does not define a bottom inset.
        var visible = new Rect(size).Intersect(bounds);
        if (visible.Width <= 0 || visible.Height <= 0 || visible.Bottom + .5 / scale < size.Height - bars.Bottom)
            return default;
        return new Thickness(0, 0, 0, size.Height - visible.Top);
    }

    public void Dispose()
    {
        if (_bars is not null) _bars.SafeAreaChanged -= Changed;
        if (_pane is not null) _pane.StateChanged -= Changed;
        _window.ScalingChanged -= Changed;
        _window.PropertyChanged -= WindowChanged;
    }
}
