using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Catalog.Tests;

public sealed class InlineDemoTests
{
    [AvaloniaFact]
    public void Grouped_examples_keep_switches_split_buttons_dividers_and_live_surface_elevations()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var switches = Sample<SelectionSamples>(window).GetLogicalDescendants().OfType<ToggleSwitch>().ToArray();
            Assert.Equal(4, switches.Length);
            Assert.True(Assert.Single(switches, s => !s.IsEnabled).IsChecked);
            var split = Sample<ButtonSamples>(window).GetLogicalDescendants().OfType<Material3Expressive.Components.SplitButton>().ToArray();
            Assert.Equal(5, split.Length);
            Assert.All(split, button =>
            {
                Assert.NotNull(button.LeadingButton);
                Assert.NotNull(button.TrailingButton);
            });
            Assert.Equal(4, Sample<DividerSamples>(window).GetLogicalDescendants().OfType<Separator>().Count());
            var surfaces = Sample<SurfaceSamples>(window);
            var elevation = surfaces.FindControl<Slider>("ShadowElevationSlider")!;
            var inner = surfaces.GetLogicalDescendants().OfType<MaterialSurface>().Single(s => s.Width == 200);
            elevation.Value = 12.5;
            window.UpdateLayout();
            Assert.Equal(12.5, inner.ShadowElevation);
            Assert.Equal(12.5, inner.TonalElevation);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Toggle_fab_updates_the_live_overlay_inside_the_tinted_icon()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var toggle = Sample<FloatingActionButtonSamples>(window).FindControl<ToggleFloatingActionButton>("DemoToggleFab")!;
            var icon = Assert.IsType<ToggleFloatingActionButtonIcon>(toggle.Content);
            var viewbox = Assert.IsType<Viewbox>(icon.Child);
            var layer = Assert.Single(Assert.IsType<Grid>(viewbox.Child).Children.OfType<Border>());
            Assert.False(layer.IsVisible);
            toggle.IsChecked = true;
            Assert.True(layer.IsVisible);
            toggle.IsChecked = false;
            Assert.False(layer.IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Replacing_fab_source_keeps_the_other_hover_preview_and_pairs_each_exit()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var fab = Sample<FloatingActionButtonSamples>(window).FindControl<FloatingActionButton>("DemoElevationFab")!;
            var selection = (MaterialInteractionSource)Sample<SelectionSamples>(window).Resources["SelectionPreviewSource"]!;
            var selectionEvents = new List<MaterialInteractionEvent>();
            var fabEvents = new List<MaterialInteractionEvent>();
            selection.Interaction += selectionEvents.Add;
            fab.InteractionSource!.Interaction += fabEvents.Add;
            Click(window, "Toggle hover preview");
            Click(window, "Hold / release hover");
            Click(window, "Replace interaction source");
            var replacement = new List<MaterialInteractionEvent>();
            fab.InteractionSource!.Interaction += replacement.Add;
            Click(window, "Hold / release hover");
            Click(window, "Toggle hover preview");
            Click(window, "Hold / release hover");

            // Hoverable.kt updateInteractionSource ends the active hover on the old source.
            CheckPair(fabEvents);
            CheckPair(selectionEvents);
            CheckPair(replacement);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Detaching_an_active_hover_preview_completes_each_original_source_once()
    {
        var window = new MainWindow();
        var selectionEvents = new List<MaterialInteractionEvent>();
        var fabEvents = new List<MaterialInteractionEvent>();
        try
        {
            window.Show();
            var fab = Sample<FloatingActionButtonSamples>(window).FindControl<FloatingActionButton>("DemoElevationFab")!;
            var selection = (MaterialInteractionSource)Sample<SelectionSamples>(window).Resources["SelectionPreviewSource"]!;
            selection.Interaction += selectionEvents.Add;
            fab.InteractionSource!.Interaction += fabEvents.Add;
            Click(window, "Toggle hover preview");
            Click(window, "Hold / release hover");
            Assert.Single(selectionEvents);
            Assert.Single(fabEvents);
        }
        finally { window.Close(); }
        CheckPair(selectionEvents);
        CheckPair(fabEvents);
    }

    [AvaloniaFact]
    public void Removing_one_example_leaves_the_other_preview_live()
    {
        var selection = new SelectionSamples();
        var fab = new FloatingActionButtonSamples();
        var stack = new StackPanel { Children = { selection, fab } };
        var window = new Window { Content = stack, Width = 840, Height = 760 };
        try
        {
            window.Show();
            var selectionEvents = new List<MaterialInteractionEvent>();
            var fabEvents = new List<MaterialInteractionEvent>();
            ((MaterialInteractionSource)selection.Resources["SelectionPreviewSource"]!).Interaction += selectionEvents.Add;
            fab.FindControl<FloatingActionButton>("DemoElevationFab")!.InteractionSource!.Interaction += fabEvents.Add;
            Click(window, "Toggle hover preview");
            Click(window, "Hold / release hover");
            stack.Children.Remove(selection);
            CheckPair(selectionEvents);
            Assert.Single(fabEvents);
            stack.Children.Add(selection);
            Click(window, "Hold / release hover");
            CheckPair(fabEvents);
            Click(window, "Toggle hover preview");
            stack.Children.Remove(selection);
            CheckPair(selectionEvents.GetRange(2, 2));
            Assert.Equal(4, selectionEvents.Count);
        }
        finally { window.Close(); }
    }

    private static void CheckPair(List<MaterialInteractionEvent> events)
    {
        Assert.Equal(2, events.Count);
        var start = Assert.IsType<MaterialInteractionEvent.HoverEnter>(events[0]);
        Assert.Same(start, Assert.IsType<MaterialInteractionEvent.HoverExit>(events[1]).Start);
    }

    [AvaloniaFact]
    public void Modal_rail_actions_do_not_depend_on_string_tags_or_the_other_item_collection()
    {
        var window = new MainWindow();
        try
        {
            var side = window.FindControl<ModalWideNavigationRail>("DemoNavigationRail")!;
            var hidden = window.FindControl<ModalWideNavigationRail>("DemoHiddenModalRail")!;
            side.State = new PageRailState();
            hidden.State = new PageRailState();
            window.Show();
            var open = window.GetLogicalDescendants().OfType<Button>().Single(b => Equals("Open hidden modal rail", b.Content));
            open.Tag = "application";
            open.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(WideNavigationRailValue.Expanded, hidden.State.TargetValue);
            Assert.Equal(WideNavigationRailValue.Collapsed, side.State.TargetValue);
            var hiddenItems = hidden.Items.OfType<WideNavigationRailItem>().ToArray();
            var sideItems = side.Items.OfType<WideNavigationRailItem>().ToArray();
            hiddenItems[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Same(hiddenItems[1], Assert.Single(hiddenItems, item => item.IsSelected));
            Assert.Same(sideItems[0], Assert.Single(sideItems, item => item.IsSelected));
            ((Button)hidden.ExpandedHeader!).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(WideNavigationRailValue.Collapsed, hidden.State.TargetValue);
            Click(window, "Toggle modal rail");
            Assert.Equal(WideNavigationRailValue.Expanded, side.State.TargetValue);
            Assert.Equal(WideNavigationRailValue.Collapsed, hidden.State.TargetValue);
            sideItems[2].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Same(sideItems[2], Assert.Single(sideItems, item => item.IsSelected));
            Assert.True(hiddenItems[1].IsSelected);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Navigation_selection_and_scaffold_slots_stay_local_to_their_examples()
    {
        var window = new MainWindow();
        try
        {
            window.Show();
            var scaffold = Sample<ScaffoldSamples>(window).FindControl<Scaffold>("DemoScaffold")!;
            var top = scaffold.TopBar;
            var bottom = scaffold.BottomBar;
            Assert.NotNull(top);
            Assert.NotNull(bottom);
            Click(window, "Bars");
            Assert.Null(scaffold.TopBar);
            Assert.Null(scaffold.BottomBar);

            var wide = window.FindControl<WideNavigationRail>("DemoWideNavigationRail")!;
            var modal = window.FindControl<ModalWideNavigationRail>("DemoNavigationRail")!;
            var destinations = wide.Items.OfType<WideNavigationRailItem>().ToArray();
            destinations[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Same(destinations[1], Assert.Single(destinations, item => item.IsSelected));
            Assert.True(modal.Items.OfType<WideNavigationRailItem>().First().IsSelected);

            Click(window, "Bars");
            Assert.Same(top, scaffold.TopBar);
            Assert.Same(bottom, scaffold.BottomBar);
        }
        finally { window.Close(); }
    }

    private static T Sample<T>(Window window) where T : Control =>
        Assert.Single(window.GetLogicalDescendants().OfType<T>());

    private static void Click(Window window, string caption) =>
        window.GetLogicalDescendants().OfType<Button>().Single(b => Equals(b.Content, caption))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
}
