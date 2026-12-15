using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class WindowCaptureProtectionTests
{
    [AvaloniaFact]
    public void DenialFromInitialDialogFocus_DoesNotPublishOrAnimateThePresentation()
    {
        using var clock = new MotionTestClockScope();
        var action = new Button { Content = "Action" };
        var dialog = new Dialog { Content = action };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        var calls = 0;
        WindowCaptureProtection.SetProvider(window, _ => { calls++; return false; });
        var presented = 0;
        dialog.PropertyChanged += (_, e) =>
        {
            if (e.Property == Dialog.IsPresentedProperty && dialog.IsPresented) presented++;
        };
        action.GotFocus += (_, _) => dialog.RequireCaptureProtection = true;

        dialog.IsOpen = true;
        Advance(clock, window);
        Assert.Equal(1, calls);
        Assert.Equal(0, presented);
        Assert.True(dialog.IsOpen && dialog.IsCaptureBlocked);
        Assert.False(dialog.IsPresented);
        Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaFact]
    public void DenialFromMenuPresentedNotification_ReleasesTheHostAndMotion()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Anchor" };
        var menu = new DropdownMenuPopup { PlacementTarget = anchor, Items = { new Button { Content = "Item" } } };
        var window = DialogTests.Show(new Grid { Children = { anchor, menu } });
        WindowCaptureProtection.SetProvider(window, _ => false);
        menu.PropertyChanged += (_, e) =>
        {
            if (e.Property == DropdownMenuPopup.IsPresentedProperty && menu.IsPresented)
                menu.RequireCaptureProtection = true;
        };
        anchor.Focus();
        menu.IsOpen = true;
        Advance(clock, window);
        Assert.True(menu.IsOpen && menu.IsCaptureBlocked);
        Assert.False(menu.IsPresented);
        Assert.True(anchor.IsFocused);
        Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
        Assert.Equal(0, clock.PendingFrameCount);
        Assert.Null(window.MotionRoot.Diagnostics.LastError);
    }

    [AvaloniaFact]
    public void UnsupportedWindowDoesNotPresentOrFocusProtectedContentAndCanRetry()
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Open" };
        var dialog = new AlertDialog { Title = "Protected", RequireCaptureProtection = true, ConfirmButton = new Button { Content = "OK" } };
        var menu = new DropdownMenuPopup { PlacementTarget = anchor, RequireCaptureProtection = true,
            Items = { new Button { Content = "Item" } } };
        var window = DialogTests.Show(new Grid { Children = { anchor, dialog, menu } });
        try
        {
            Assert.False(WindowCaptureProtection.TryProtect(window));
            anchor.Focus();
            dialog.IsOpen = true;
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.True(dialog.IsCaptureBlocked && menu.IsCaptureBlocked);
            Assert.True(dialog.IsOpen && menu.IsOpen);
            Assert.False(dialog.IsPresented || menu.IsPresented);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            Assert.True(anchor.IsFocused);
            Assert.False(OverlayBackGesture.TryBegin(window, out _));
            dialog.IsOpen = menu.IsOpen = false;
            Assert.False(dialog.IsCaptureBlocked || menu.IsCaptureBlocked);

            var calls = 0;
            WindowCaptureProtection.SetProvider(window, owner =>
            {
                Assert.Same(window, owner);
                Assert.False(dialog.IsPresented || menu.IsPresented);
                calls++;
                return true;
            });
            dialog.IsOpen = true;
            Advance(clock, window);
            Assert.True(dialog.IsPresented);
            Assert.Equal(1, calls);
            dialog.IsOpen = false;
            Assert.False(dialog.IsPresented);
            Assert.Equal(0, dialog.ExitingPresentationCount);
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.True(menu.IsPresented);
            Assert.Equal(2, calls);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void DeniedLiveRequirementReleasesOverlaysBeforeReportingFailureAndNeverFreezes()
    {
        using var clock = new MotionTestClockScope();
        var button = new Button { Content = "Anchor" };
        var dialog = new Dialog { Content = new Border { Width = 90, Height = 32 } };
        var menu = new DropdownMenu { PlacementTarget = button, Items = { new DropdownMenuItem { Content = "Item" } } };
        var window = DialogTests.Show(new Grid { Children = { button, dialog, menu } });
        try
        {
            var calls = 0;
            WindowCaptureProtection.SetProvider(window, _ => { calls++; return false; });
            dialog.IsOpen = true;
            Advance(clock, window);
            Assert.True(dialog.IsPresented);
            Assert.Equal(0, calls);
            Assert.True(OverlayBackGesture.TryBegin(window, out var gesture));
            dialog.RequireCaptureProtection = true;
            Assert.False(gesture.Commit());
            Assert.True(dialog.IsCaptureBlocked);
            Assert.False(dialog.IsPresented);
            Assert.Equal(0, dialog.ExitingPresentationCount);
            Assert.Equal(1, calls);
            dialog.IsOpen = false;
            menu.IsOpen = true;
            Advance(clock, window);
            Assert.True(menu.IsPresented);
            menu.RequireCaptureProtection = true;
            Assert.False(menu.IsPresented);
            Assert.True(menu.IsCaptureBlocked);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
            Assert.Equal(2, calls);
            menu.RequireCaptureProtection = false;
            Advance(clock, window);
            Assert.False(menu.IsCaptureBlocked);
            Assert.True(menu.IsPresented);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NestedProtectedWindowNeverCopiesOtherDialogsOnExitOrWeakensAnExistingPolicy()
    {
        using var clock = new MotionTestClockScope();
        var nested = new Dialog { RequireCaptureProtection = true, Content = new Button { Content = "Confirm" } };
        var parent = new Dialog { RequireCaptureProtection = true,
            Content = new Grid { Children = { new Button { Content = "Open" }, nested } } };
        var window = DialogTests.Show(new Grid { Children = { parent } });
        try
        {
            var calls = 0;
            WindowCaptureProtection.SetProvider(window, _ => { calls++; return true; });
            parent.IsOpen = true;
            Advance(clock, window);
            nested.IsOpen = true;
            Advance(clock, window);
            Assert.True(nested.IsPresented && parent.IsPresented);
            Assert.Equal(2, calls);
            nested.RequireCaptureProtection = false;
            nested.IsOpen = false;
            Assert.False(nested.IsPresented);
            Assert.True(parent.IsPresented);
            parent.IsOpen = false;
            Assert.False(parent.IsPresented);
            Assert.Empty(window.GetVisualDescendants().OfType<DialogSnapshot>());
            Assert.Equal(2, calls);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ThrowingProviderClosesTheActiveDialogAndPreservesTheException()
    {
        using var clock = new MotionTestClockScope();
        var dialog = new Dialog { Content = new Button { Content = "Dismiss" } };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            dialog.IsOpen = true;
            Advance(clock, window);
            var error = new InvalidOperationException("Capture service unavailable");
            WindowCaptureProtection.SetProvider(window, _ => throw error);
            Assert.Same(error, Assert.Throws<InvalidOperationException>(() => dialog.RequireCaptureProtection = true));
            Assert.True(dialog.IsCaptureBlocked);
            Assert.False(dialog.IsPresented);
            Assert.Empty(window.GetVisualDescendants().OfType<OverlayPopupHost>());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ProviderCanWithdrawTheOriginalOpenRequestBeforeMounting(bool useMenu)
    {
        using var clock = new MotionTestClockScope();
        var anchor = new Button { Content = "Anchor" };
        var menu = new DropdownMenuPopup { RequireCaptureProtection = true, PlacementTarget = anchor,
            Items = { new Button { Content = "Item" } } };
        var dialog = new Dialog { RequireCaptureProtection = true, Content = new Border { Width = 120, Height = 48 } };
        var window = DialogTests.Show(new Grid { Children = { anchor, menu, dialog } });
        var shown = 0;
        menu.Popup.Opened += (_, _) => shown++;
        dialog.Popup.Opened += (_, _) => shown++;
        try
        {
            WindowCaptureProtection.SetProvider(window, _ =>
            {
                dialog.IsOpen = menu.IsOpen = false;
                return true;
            });
            if (useMenu) menu.IsOpen = true;
            else dialog.IsOpen = true;
            Advance(clock, window);
            Assert.Equal(0, shown);
            Assert.False(dialog.IsPresented || menu.IsPresented);
            Assert.False(dialog.IsCaptureBlocked || menu.IsCaptureBlocked);
            Assert.Null(window.MotionRoot.Diagnostics.LastError);
        }
        finally { window.Close(); }
    }

    private static void Advance(MotionTestClockScope clock, Window window)
    {
        for (var i = 0; i < 45; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
        }
    }

    [Fact]
    public void WindowsProtectionIsReadBackOnAnOwnedHiddenWindowAndExistingRestrictionsSurvive()
    {
        if (OperatingSystem.IsWindows()) VerifyWindowsProtection();
        else Assert.Skip("Requires an interactive Windows compositor.");
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static void VerifyWindowsProtection()
    {
        Assert.False(WindowCaptureProtection.TryProtectWindow(0));
        // Own the hidden test HWND, never inspect another application or read the screen.
        var handle = CreateWindowExW(0x80000, "STATIC", "Capture policy test", 0x80000000,
            0, 0, 96, 48, 0, 0, 0, 0);
        if (handle == 0) Assert.Skip("Cannot create a window on this desktop.");
        try
        {
            if (!GetWindowDisplayAffinity(handle, out var initial)) Assert.Skip("DWM cannot report display affinity.");
            Assert.Equal(0u, initial);
            Assert.True(WindowCaptureProtection.TryProtectWindow(handle));
            Assert.True(GetWindowDisplayAffinity(handle, out var applied));
            Assert.Equal(OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) ? 0x11u : 1u, applied);
            Assert.True(WindowCaptureProtection.TryProtectWindow(handle));
            Assert.True(GetWindowDisplayAffinity(handle, out var again));
            Assert.Equal(applied, again);
        }
        finally { Assert.True(DestroyWindow(handle)); }
    }

    [DllImport("user32.dll", ExactSpelling = true, CharSet = CharSet.Unicode)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern nint CreateWindowExW(uint exStyle, string className, string name, uint style,
        int x, int y, int width, int height, nint parent, nint menu, nint instance, nint parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool GetWindowDisplayAffinity(nint handle, out uint result);

    [DllImport("user32.dll", ExactSpelling = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static extern bool DestroyWindow(nint handle);
}
