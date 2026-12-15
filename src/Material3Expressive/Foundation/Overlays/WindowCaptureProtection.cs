// Window-local adaptation of SecureFlagPolicy.Inherit / SecureOn at the pinned AndroidX baseline.
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Foundation.Overlays;

/// <summary>
/// Requests platform capture restrictions for a whole top-level window. Protection, once
/// applied, lasts for the window lifetime. This is not a guarantee against all forms of capture.
/// </summary>
public static class WindowCaptureProtection
{
    /// <summary>
    /// A platform host may supply an idempotent implementation before opening overlays.
    /// Return true only after applying protection through window destruction.
    /// </summary>
    public static readonly AttachedProperty<Func<TopLevel, bool>?> ProviderProperty =
        AvaloniaProperty.RegisterAttached<TopLevel, Func<TopLevel, bool>?>("Provider", typeof(WindowCaptureProtection));
    public static Func<TopLevel, bool>? GetProvider(TopLevel window) => window.GetValue(ProviderProperty);
    public static void SetProvider(TopLevel window, Func<TopLevel, bool>? value) => window.SetValue(ProviderProperty, value);

    internal static readonly AttachedProperty<bool> SuppressSnapshotsProperty =
        AvaloniaProperty.RegisterAttached<TopLevel, bool>("SuppressSnapshots", typeof(WindowCaptureProtection));

    /// <summary>
    /// Request protection now, before assigning sensitive content. A custom provider takes
    /// precedence. Without one, only an application-owned Windows HWND is supported.
    /// A false result means the application should not display sensitive content.
    /// </summary>
    public static bool TryProtect(TopLevel window)
    {
        window.VerifyAccess();
        var protectedWindow = GetProvider(window) is { } provider ? provider(window)
            : OperatingSystem.IsWindows() && window is Window &&
              window.TryGetPlatformHandle() is { HandleDescriptor: "HWND", Handle: var handle } &&
              TryProtectWindow(handle);
        if (protectedWindow) window.SetValue(SuppressSnapshotsProperty, true);
        return protectedWindow;
    }

    // Also close a live unprotected presentation if a host callback fails unexpectedly.
    // Preserve the exception so the application can diagnose the failing provider.
    internal static bool Require(TopLevel window, Action block)
    {
        var granted = false;
        try { granted = TryProtect(window); }
        finally { if (!granted) block(); }
        return granted;
    }

    [SupportedOSPlatform("windows")]
    internal static bool TryProtectWindow(nint handle)
    {
        const uint monitor = 0x1, excludeFromCapture = 0x11;
        if (handle == 0 || !GetWindowDisplayAffinity(handle, out var current)) return false;
        // Do not replace an existing host restriction or overwrite an unknown policy.
        if (current != 0) return current is monitor or excludeFromCapture;
        return SetWindowDisplayAffinity(handle, excludeFromCapture) &&
            GetWindowDisplayAffinity(handle, out var applied) && applied is monitor or excludeFromCapture;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool GetWindowDisplayAffinity(nint window, out uint affinity);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool SetWindowDisplayAffinity(nint window, uint affinity);
}
