using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class SelectableKeyActivationTests
{
    [AvaloniaTheory]
    [InlineData(typeof(NavigationBarItem))]
    [InlineData(typeof(NavigationRailItem))]
    [InlineData(typeof(ShortNavigationBarItem))]
    [InlineData(typeof(WideNavigationRailItem))]
    [InlineData(typeof(NavigationDrawerItem))]
    [InlineData(typeof(SegmentedButton))]
    [InlineData(typeof(Tab))]
    public void ActivationRequiresAMatchingReleaseWhileFocused(Type itemType)
    {
        using var clock = new MotionTestClockScope();
        var item = Assert.IsAssignableFrom<Button>(Activator.CreateInstance(itemType));
        var other = new Button();
        var window = DialogTests.Show(new StackPanel { Children = { item, other } });
        var clicks = 0;
        item.Click += (_, _) => clicks++;
        try
        {
            Assert.True(item.Focus(NavigationMethod.Tab));
            foreach (var mode in new[] { ClickMode.Release, ClickMode.Press })
            foreach (var key in new[] { Key.Enter, Key.Space })
            {
                item.ClickMode = mode;
                clicks = 0;
                Release(key);
                Press(key);
                Press(key);
                Assert.True(item.IsPressed);
                Assert.Equal(0, clicks);
                Release(key);
                Assert.False(item.IsPressed);
                Release(key);
                Assert.Equal(1, clicks);

                Press(key);
                Assert.True(other.Focus(NavigationMethod.Tab));
                Assert.True(item.Focus(NavigationMethod.Tab));
                Release(key);
                Assert.Equal(1, clicks);
            }

            // These controls currently track just the first key. Releasing the other
            // key clears the pending activation. ClickableSurface tracks both keys.
            clicks = 0;
            Press(Key.Enter);
            Press(Key.Space);
            Release(Key.Space);
            Release(Key.Enter);
            Assert.Equal(0, clicks);
            Press(Key.Space);
            Press(Key.Enter);
            Release(Key.Space);
            Release(Key.Enter);
            Assert.Equal(1, clicks);
        }
        finally { window.Close(); }
        Assert.Equal(0, clock.PendingFrameCount);

        void Press(Key key) => window.KeyPress(key, RawInputModifiers.None, PhysicalKey.None, null);
        void Release(Key key) => window.KeyRelease(key, RawInputModifiers.None, PhysicalKey.None, null);
    }
}
