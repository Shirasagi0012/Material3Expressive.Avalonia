// DesktopScrollable.desktop.kt at the fixed Compose Multiplatform Core commit. Apache-2.0.
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;

namespace Material3Expressive.Foundation.Input;

/// <summary>Per-event device metadata for Material pagers and calendar lists.</summary>
/// <param name="Amount">Units per notch. Zero disables movement.</param>
/// <param name="ByPage">Use whole viewports instead of platform scroll units.</param>
/// <param name="Smooth">Animate stepped wheels. False applies the full displacement immediately.</param>
/// <param name="WheelRotation">Optional integer notch rotation, with the same sign as the Avalonia
/// delta. Non-Windows backends compare it to the precise delta to detect free rotation.</param>
public sealed record WheelScrollSettings(uint Amount = 1, bool ByPage = false, bool Smooth = true, int? WheelRotation = null)
{
    internal bool ApplyImmediately(double delta, bool windows) =>
        !Smooth || !windows && WheelRotation is { } steps && Math.Abs(delta - steps) > .001;
}

/// <summary>Platform input configuration inherited by Material pagers and calendar lists.</summary>
public static partial class MaterialScrollInput
{
    public static readonly AttachedProperty<Func<PointerWheelEventArgs, WheelScrollSettings?>?> WheelSettingsProviderProperty =
        AvaloniaProperty.RegisterAttached<Control, Func<PointerWheelEventArgs, WheelScrollSettings?>?>(
            "WheelSettingsProvider", typeof(MaterialScrollInput), inherits: true);

    public static Func<PointerWheelEventArgs, WheelScrollSettings?>? GetWheelSettingsProvider(Control control) =>
        control.GetValue(WheelSettingsProviderProperty);

    /// <summary>Supply device data for individual events. Returning null uses system settings
    /// on a native Windows host and one unit per notch elsewhere.</summary>
    public static void SetWheelSettingsProvider(Control control, Func<PointerWheelEventArgs, WheelScrollSettings?>? provider) =>
        control.SetValue(WheelSettingsProviderProperty, provider);

    private static readonly WheelScrollSettings Default = new();

    internal static WheelScrollSettings GetSettings(Control owner, PointerWheelEventArgs e)
    {
        if (GetWheelSettingsProvider(owner)?.Invoke(e) is { } custom) return custom;
        // AWT reads the live system value on each wheel event. Headless and other
        // hosts without native metadata take the Core fallback, even on Windows.
        if (!OperatingSystem.IsWindows() ||
            TopLevel.GetTopLevel(owner)?.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" })
            return Default;
        return WindowsSettings(e.Delta.Y == 0);
    }

    internal static WheelScrollSettings WindowsSettings(bool horizontal)
    {
        const uint getWheelScrollLines = 0x0068, getWheelScrollChars = 0x006c;
        if (!OperatingSystem.IsWindows() ||
            SystemParametersInfoW(horizontal ? getWheelScrollChars : getWheelScrollLines, 0, out var units, 0) == 0)
            return Default;
        return FromWindowsUnits(units);
    }

    internal static WheelScrollSettings FromWindowsUnits(uint units) =>
        units == uint.MaxValue ? new(ByPage: true) : new(Amount: units);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern int SystemParametersInfoW(uint action, uint parameter, out uint value, uint flags);
}
