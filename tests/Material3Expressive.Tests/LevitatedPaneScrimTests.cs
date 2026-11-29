using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class LevitatedPaneScrimTests
{
    [AvaloniaFact]
    public void DefaultBlocksInputAndCustomActionReplacesNoOpSemantics()
    {
        var scrim = new LevitatedPaneScrim();
        var background = new Border { Background = Brushes.Blue };
        var presses = 0;
        background.PointerPressed += (_, _) => presses++;
        var window = DialogTests.Show(new Grid { Children = { background, scrim } });
        try
        {
            void Click()
            {
                window.MouseMove(new Point(20, 20));
                window.MouseDown(new Point(20, 20), MouseButton.Left);
                window.MouseUp(new Point(20, 20), MouseButton.Left);
            }
            Assert.Equal(window.ClientSize, scrim.Bounds.Size);
            Assert.Equal(Color.FromArgb(82, 0, 0, 0), ((ISolidColorBrush)scrim.Background!).Color);
            var peer = ControlAutomationPeer.CreatePeerForElement(scrim)!;
            Assert.True(peer.IsControlElement());
            Click();
            Assert.Equal(0, presses);
            var dismissals = 0;
            scrim.DismissAction = () => { dismissals++; scrim.IsVisible = false; };
            Assert.False(peer.IsControlElement());
            ((IInvokeProvider)peer).Invoke();
            Assert.Equal(0, dismissals);
            Click();
            Assert.Equal(1, dismissals);
            window.UpdateLayout();
            Click();
            Assert.Equal(1, presses);
        }
        finally { window.Close(); }
    }
}
