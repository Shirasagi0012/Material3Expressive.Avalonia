using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ControlCatalog.Pages.Shared;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public class TooltipDemoTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void RichActionCanBeEnteredAndDismissedFromBothCatalogs(bool manual)
    {
        Window window = manual ? new TooltipDemo() : new Window { Content = new TooltipPage(), Width = 620, Height = 740 };
        try
        {
            window.Show();
            Pump();
            var box = Assert.Single(window.GetVisualDescendants().OfType<TooltipBox>(), item => item.HasAction);
            var anchor = Assert.IsType<Button>(box.Content);
            var action = Assert.IsType<Button>(Assert.IsType<RichTooltip>(box.Tooltip).Action);
            anchor.Focus(NavigationMethod.Tab);
            if (manual) Enter();
            Pump();
            Assert.True(box.State.Transition.TargetState);
            Assert.Same(anchor, window.FocusManager!.GetFocusedElement());
            window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null);
            Pump();
            Assert.Same(action, window.FocusManager.GetFocusedElement());
            Enter();
            Pump();
            Assert.False(box.State.Transition.TargetState);
            Assert.Same(anchor, window.FocusManager.GetFocusedElement());
        }
        finally { window.Close(); }

        void Enter()
        {
            window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
            window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        }

        void Pump()
        {
            for (var i = 0; i < 4; i++)
            {
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            }
            Dispatcher.UIThread.RunJobs();
        }
    }
}
