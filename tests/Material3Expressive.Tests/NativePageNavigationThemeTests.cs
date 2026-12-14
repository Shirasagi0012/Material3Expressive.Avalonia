using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativePageNavigationThemeTests
{
    [AvaloniaTheory]
    [InlineData(DrawerPlacement.Left)]
    [InlineData(DrawerPlacement.Bottom)]
    public void DrawerButtonsFitTheCompactBarAndRespectExplicitPaneLengths(DrawerPlacement placement)
    {
        var drawer = new DrawerPage
        {
            Header = "Files", Drawer = new Border(), DrawerPlacement = placement,
            Content = new ContentPage { Content = new Border() }
        };
        var resources = new MaterialResource();
        drawer.Resources.MergedDictionaries.Add(resources);
        var window = Show(drawer);
        try
        {
            var bottom = placement == DrawerPlacement.Bottom;
            var bar = Part<Border>(drawer, bottom ? "PART_BottomBar" : "PART_TopBar");
            var button = Part<ToggleButton>(drawer, bottom ? "PART_BottomPaneButton" : "PART_PaneButton");
            var content = Part<ContentPresenter>(drawer, "PART_ContentPresenter");
            var split = Part<SplitView>(drawer, "PART_SplitView");
            Assert.Equal(64, bar.Bounds.Height);
            Assert.Equal(new Size(48, 48), button.Bounds.Size);
            Assert.Equal(320, split.OpenPaneLength);
            resources.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(44, bar.Bounds.Height);
            Assert.Equal(drawer.Bounds.Height - 44, content.Bounds.Height);
            Assert.Equal(new Size(28, 28), button.Bounds.Size);
            Assert.True(new Rect(bar.Bounds.Size).Contains(BoundsIn(button, bar)));
            Assert.Equal(new Size(18, 18), button.GetVisualDescendants().OfType<PathIcon>().Single().Bounds.Size);
            Assert.Equal(240, split.OpenPaneLength);
            Assert.Equal(28, split.CompactPaneLength);

            // Removing extra hit space must not collapse the toggle or its narrow pane.
            drawer.Resources[MaterialTokens.Sys.MinimumInteractiveSize] = 0d;
            Layout(window);
            Assert.Equal(new Size(28, 28), button.Bounds.Size);
            Assert.Equal(28, split.CompactPaneLength);
            drawer.Resources[MaterialTokens.Comp.NativePage.DrawerToggleSize] = 34d;
            Layout(window);
            Assert.Equal(new Size(34, 34), button.Bounds.Size);
            Assert.Equal(34, split.CompactPaneLength);
            drawer.Resources.Remove(MaterialTokens.Comp.NativePage.DrawerToggleSize);
            drawer.Resources.Remove(MaterialTokens.Sys.MinimumInteractiveSize);

            drawer.DrawerLayoutBehavior = DrawerLayoutBehavior.CompactOverlay;
            Layout(window);
            var compact = Part<ToggleButton>(drawer, "PART_CompactPaneToggle");
            Assert.False(bar.IsEffectivelyVisible);
            Assert.Equal(new Size(28, 28), compact.Bounds.Size);
            drawer.DrawerLength = 212;
            drawer.CompactDrawerLength = 36;
            resources.Children.Clear();
            Layout(window);
            Assert.Equal(212, split.OpenPaneLength);
            Assert.Equal(36, split.CompactPaneLength);
            Assert.Equal(new Size(36, 36), compact.Bounds.Size);
            drawer.DrawerLayoutBehavior = DrawerLayoutBehavior.Overlay;
            Layout(window);
            Assert.Equal(64, bar.Bounds.Height);
            Assert.Equal(new Size(48, 48), button.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NavigationBarResizesWithDensityAndKeepsNativePageOverrides()
    {
        var page = new ContentPage { Header = "Files", Content = new Border() };
        var navigation = new NavigationPage { Content = page, PageTransition = null };
        var drawer = new DrawerPage { Drawer = new Border(), Content = navigation };
        var resources = new MaterialResource();
        drawer.Resources.MergedDictionaries.Add(resources);
        var window = Show(drawer);
        try
        {
            var button = Part<Button>(navigation, "PART_BackButton");
            var bar = Part<Border>(navigation, "PART_NavigationBar");
            var header = Part<ContentPresenter>(navigation, "PART_Header");
            var body = Part<Panel>(navigation, "PART_ContentHost");
            Assert.Equal(64, bar.Bounds.Height);
            Assert.Equal(48, button.Bounds.Width);
            resources.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(44, bar.Bounds.Height);
            Assert.Equal(44, BoundsIn(body, drawer).Y);
            Assert.Equal(28, button.Bounds.Width);
            Assert.Equal(new Thickness(6, 0), header.Margin);
            Assert.False(Part<Border>(drawer, "PART_TopBar").IsEffectivelyVisible);
            NavigationPage.SetBarHeightOverride(page, 36);
            navigation.BarHeight = 50;
            resources.Children.Clear();
            Layout(window);
            Assert.Equal(36, bar.Bounds.Height);
            NavigationPage.SetBarHeightOverride(page, null);
            Layout(window);
            Assert.Equal(50, bar.Bounds.Height);
            Assert.Equal(48, button.Bounds.Width);
            Assert.Equal(new Thickness(12, 0), header.Margin);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void DrawerSlotsAndToggleUseTheNativeSplitView(bool fluent)
    {
        var pane = new Border();
        var drawer = new DrawerPage
        {
            Header = "Trail guide",
            Drawer = "Trails",
            DrawerTemplate = new FuncDataTemplate<string>((_, _) => pane),
            DrawerHeader = new Border(),
            DrawerFooter = new Border(),
            DrawerHeaderBackground = Brushes.Pink,
            DrawerFooterForeground = Brushes.Blue,
            DrawerIcon = "Custom menu",
            DrawerIconTemplate = new FuncDataTemplate<string>((text, _) => new TextBlock { Text = text }),
            DrawerLength = 120,
            BackdropBrush = Brushes.Black,
            Content = new ContentPage { Content = new Border() },
        };
        var window = Show(drawer, fluent);
        try
        {
            Assert.Null(drawer.Theme);
            var split = Part<SplitView>(drawer, "PART_SplitView");
            var top = Part<Decorator>(drawer, "PART_TopBar");
            var backdrop = Part<Border>(drawer, "PART_Backdrop");
            var toggle = Part<ToggleButton>(drawer, "PART_PaneButton");
            Assert.Same(drawer.Content, Part<ContentPresenter>(drawer, "PART_ContentPresenter").Child);
            Assert.Same(drawer.DrawerHeader, Part<ContentPresenter>(drawer, "PART_DrawerHeader").Child);
            Assert.Same(drawer.DrawerFooter, Part<ContentPresenter>(drawer, "PART_DrawerFooter").Child);
            Assert.Same(Brushes.Pink, Part<ContentPresenter>(drawer, "PART_DrawerHeader").Background);
            Assert.Same(Brushes.Blue, Part<ContentPresenter>(drawer, "PART_DrawerFooter").Foreground);
            Assert.Same(pane, Part<ContentPresenter>(drawer, "PART_DrawerPresenter").Child);
            Assert.Equal("Custom menu", Assert.IsType<TextBlock>(
                Part<ContentPresenter>(drawer, "PART_PaneIconPresenter").Child).Text);
            Assert.Equal("Toggle navigation drawer", ControlAutomationPeer.CreatePeerForElement(toggle)!.GetName());
            Assert.Equal(drawer.DrawerLength, split.OpenPaneLength);
            Assert.Equal(drawer.CompactDrawerLength, split.CompactPaneLength);
            Assert.True(top.IsEffectivelyVisible);

            Click(window, toggle);
            AssertDrawerOpen(true);
            Assert.Same(drawer.BackdropBrush, backdrop.Background);

            var closing = 0;
            var closed = 0;
            var cancel = true;
            drawer.Closing += (_, args) =>
            {
                closing++;
                args.Cancel = cancel;
            };
            drawer.Closed += (_, _) => closed++;
            drawer.IsOpen = false;
            Assert.Equal(1, closing);
            Assert.Equal(0, closed);
            AssertDrawerOpen(true);

            var point = new Point(window.ClientSize.Width - 30, 130);
            using (window.CaptureRenderedFrame())
            {
                window.MouseDown(point, MouseButton.Left);
                AssertDrawerOpen(true);
                window.MouseUp(point, MouseButton.Left);
            }
            Layout(window);
            // In 12.1.5, SplitView's outside-release closes its pane before DrawerPage can
            // coerce IsOpen back to true. The two-way binding also behaves this way in Fluent.
            Assert.True(drawer.IsOpen);
            Assert.False(split.IsPaneOpen);
            Assert.False(toggle.IsChecked);
            Assert.True(backdrop.IsVisible);
            Assert.Equal(0, closed);
            split.SetCurrentValue(SplitView.IsPaneOpenProperty, true);
            AssertDrawerOpen(true);

            cancel = false;
            var attempts = closing;
            using (window.CaptureRenderedFrame())
            {
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                if (!fluent)
                    AssertDrawerOpen(false);
                window.MouseUp(point, MouseButton.Left);
            }
            Layout(window);
            AssertDrawerOpen(false);
            Assert.Equal(attempts + 1, closing);
            Assert.Equal(1, closed);

            split.IsPaneOpen = true;
            AssertDrawerOpen(true);
            drawer.IsOpen = false;
            AssertDrawerOpen(false);

            drawer.DrawerLayoutBehavior = DrawerLayoutBehavior.CompactOverlay;
            Layout(window);
            var compact = Part<ToggleButton>(drawer, "PART_CompactPaneToggle");
            Assert.True(compact.IsEffectivelyVisible);
            Assert.False(top.IsEffectivelyVisible);
            Click(window, compact);
            Assert.True(drawer.IsOpen);
            Assert.True(split.IsPaneOpen);
            Assert.True(compact.IsChecked);

            drawer.BackdropBrush = null;
            Layout(window);
            Assert.False(backdrop.IsVisible);
            using (window.CaptureRenderedFrame())
            {
                window.MouseDown(point, MouseButton.Left);
                Assert.True(drawer.IsOpen);
                window.MouseUp(point, MouseButton.Left);
            }
            Layout(window);
            AssertDrawerOpen(false);
            Assert.False(compact.IsChecked);
        }
        finally { window.Close(); }

        void AssertDrawerOpen(bool expected)
        {
            Assert.Equal(expected, drawer.IsOpen);
            Assert.Equal(expected, Part<SplitView>(drawer, "PART_SplitView").IsPaneOpen);
            Assert.Equal(expected, Part<ToggleButton>(drawer, "PART_PaneButton").IsChecked);
            var backdrop = Part<Border>(drawer, "PART_Backdrop");
            Assert.Equal(expected, backdrop.IsVisible);
            Assert.Equal(expected, backdrop.IsHitTestVisible);
        }
    }

    [AvaloniaTheory]
    [InlineData(DrawerPlacement.Left)]
    [InlineData(DrawerPlacement.Right)]
    [InlineData(DrawerPlacement.Top)]
    [InlineData(DrawerPlacement.Bottom)]
    public async Task NestedNavigationRendersAndOperatesMenuAndBackInBothThemes(DrawerPlacement placement)
    {
        var root = new ContentPage { Header = "Trails", Content = new Border() };
        var navigation = new NavigationPage { Content = root, PageTransition = null };
        var drawer = new DrawerPage
        {
            Header = "Trail guide",
            Drawer = new Border(),
            DrawerPlacement = placement,
            DrawerLength = 96,
            Content = navigation,
        };
        var window = Show(drawer);
        try
        {
            Assert.Null(navigation.Theme);
            var split = Part<SplitView>(drawer, "PART_SplitView");
            Assert.Equal(placement.ToString(), split.PanePlacement.ToString());
            Assert.False(Part<Decorator>(drawer, "PART_TopBar").IsEffectivelyVisible);
            Assert.False(Part<Decorator>(drawer, "PART_BottomBar").IsEffectivelyVisible);
            Assert.True(Part<Decorator>(navigation, "PART_NavigationBar").IsEffectivelyVisible);
            Assert.True(navigation.TryFindResource("NavigationPageMenuIcon", out var resource));
            var menu = Assert.IsType<StreamGeometry>(resource);
            var button = Part<Button>(navigation, "PART_BackButton");
            var peer = ControlAutomationPeer.CreatePeerForElement(button)!;
            var defaultIcon = Part<PathIcon>(navigation, "PART_BackButtonDefaultIcon");
            var content = Part<ContentPresenter>(navigation, "PART_BackButtonContentPresenter");
            var header = Part<ContentPresenter>(navigation, "PART_Header");

            foreach (var variant in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                Layout(window);
                var menuPixels = AssertMenu();
                Click(window, button);
                Assert.True(drawer.IsOpen);
                Assert.True(split.IsPaneOpen);
                var back = new RoutedEventArgs(Page.PageNavigationSystemBackButtonPressedEvent);
                drawer.RaiseEvent(back);
                Assert.True(back.Handled);
                Assert.False(drawer.IsOpen);
                Assert.False(split.IsPaneOpen);
                window.MouseMove(new Point(window.ClientSize.Width / 2, window.ClientSize.Height / 2));
                await WaitForPaneLength(window, split, 0);

                var detail = new ContentPage { Header = "Cedar Loop", Content = new Border() };
                await navigation.PushAsync(detail);
                Layout(window);
                Assert.Equal(2, navigation.StackDepth);
                Assert.Same(detail, navigation.CurrentPage);
                Assert.Equal("Cedar Loop", header.Content);
                Assert.Equal("Go back", peer.GetName());
                Assert.False(content.IsVisible);
                Assert.True(defaultIcon.IsEffectivelyVisible);
                Assert.NotSame(menu, Assert.IsType<StreamGeometry>(defaultIcon.Data));
                Assert.NotEqual(menuPixels, GlyphPixels(window, defaultIcon));

                if (variant == ThemeVariant.Light)
                {
                    Click(window, button);
                }
                else
                {
                    Assert.True(button.Focus(NavigationMethod.Tab));
                    window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                    window.KeyRelease(Key.Space, RawInputModifiers.None, PhysicalKey.Space, null);
                    Layout(window);
                }
                Assert.Same(root, navigation.CurrentPage);
                Assert.Equal(1, navigation.StackDepth);
                Assert.Equal("Trails", header.Content);
                AssertMenu();
            }

            NavigationPage.SetHasNavigationBar(root, false);
            Layout(window);
            Assert.False(Part<Decorator>(navigation, "PART_NavigationBar").IsEffectivelyVisible);
            var drawerBar = placement == DrawerPlacement.Bottom ? "PART_BottomBar" : "PART_TopBar";
            Assert.True(Part<Decorator>(drawer, drawerBar).IsEffectivelyVisible);

            string AssertMenu()
            {
                Assert.Equal("Toggle navigation drawer", peer.GetName());
                Assert.True(button.IsEffectivelyVisible);
                Assert.False(defaultIcon.IsVisible);
                Assert.True(content.IsEffectivelyVisible);
                var icon = Assert.IsType<PathIcon>(content.Child);
                Assert.Same(menu, icon.Data);
                return GlyphPixels(window, icon);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NestedInsetsAndCommandSlotsFollowTheHeightBreakpoint(bool fluent)
    {
        var body = new Border();
        var root = new ContentPage { Content = body, Padding = new Thickness(13, 3, 8, 9) };
        var action = new CommandBarButton { Label = "Map", Icon = new Border { Width = 14, Height = 14 } };
        var topBar = new CommandBar();
        topBar.PrimaryCommands.Add(action);
        var bottomAction = new CommandBarButton { Label = "Save" };
        var bottomBar = new CommandBar();
        bottomBar.PrimaryCommands.Add(bottomAction);
        NavigationPage.SetTopCommandBar(root, topBar);
        NavigationPage.SetBottomCommandBar(root, bottomBar);
        var navigation = new NavigationPage { Content = root, Padding = new Thickness(7, 5, 9, 11) };
        var drawer = new DrawerPage
        {
            Content = navigation,
            Drawer = new Border(),
            DrawerPlacement = DrawerPlacement.Bottom,
            DrawerLayoutBehavior = DrawerLayoutBehavior.Split,
            DrawerBreakpointLength = 340,
            DrawerLength = 72,
            Padding = new Thickness(11, 13, 17, 19),
        };
        var window = Show(drawer, fluent);
        try
        {
            drawer.SafeAreaPadding = new Thickness(37, 41, 23, 47);
            Layout(window);
            var width = drawer.Bounds.Width;
            var top = Part<ContentPresenter>(navigation, "PART_TopCommandBar");
            var bottom = Part<ContentPresenter>(navigation, "PART_BottomCommandBar");
            var bar = Part<Decorator>(navigation, "PART_NavigationBar");
            var host = Part<Panel>(navigation, "PART_ContentHost");
            var drawerPresenter = Part<ContentPresenter>(drawer, "PART_ContentPresenter");
            var drawerBar = Part<Decorator>(drawer, "PART_BottomBar");
            var split = Part<SplitView>(drawer, "PART_SplitView");
            var pagePresenter = Part<ContentPresenter>(root, "PART_ContentPresenter");
            Assert.Same(topBar, top.Child);
            Assert.Same(bottomBar, bottom.Child);
            Assert.Equal(SplitViewDisplayMode.Overlay, drawer.DisplayMode);
            CheckGeometry(0);
            var normalPosition = topBar.DefaultLabelPosition;

            window.Height = 440;
            Layout(window);
            Assert.Equal(width, drawer.Bounds.Width);
            Assert.Equal(SplitViewDisplayMode.Inline, drawer.DisplayMode);
            Assert.True(drawer.IsOpen);
            await WaitForPaneLength(window, split, 72);
            CheckGeometry(72);

            NavigationPage.SetBarHeightOverride(root, 36);
            Layout(window);
            Assert.Equal(width, drawer.Bounds.Width);
            var shortPosition = fluent ? normalPosition : CommandBarDefaultLabelPosition.Collapsed;
            Assert.Equal(shortPosition, topBar.DefaultLabelPosition);
            Assert.Equal(shortPosition, action.LabelPosition);
            CheckGeometry(72);

            NavigationPage.SetBarHeightOverride(root, null);
            window.Height = 285;
            Layout(window);
            Assert.Equal(width, drawer.Bounds.Width);
            Assert.Equal(SplitViewDisplayMode.Overlay, drawer.DisplayMode);
            Assert.False(drawer.IsOpen);
            Assert.Equal(normalPosition, topBar.DefaultLabelPosition);
            CheckGeometry(0);

            void CheckGeometry(double reservedByDrawer)
            {
                Assert.Equal(new Thickness(26, 28, 6, 28), navigation.SafeAreaPadding);
                Assert.Equal(new Thickness(19, 0, 0, 17), root.SafeAreaPadding);
                Assert.Equal(new Thickness(26, 28, 6, 0), bar.Padding);
                Assert.Equal(drawer.Padding, drawerPresenter.Padding);
                // The pinned Fluent template only suppresses its top bar when the detail has a nav bar.
                Assert.Equal(fluent, drawerBar.IsEffectivelyVisible);
                var drawerBarHeight = fluent ? 48 : 0;
                Assert.Equal(new Rect(0, 0, width, drawer.Bounds.Height - reservedByDrawer - drawerBarHeight),
                    BoundsIn(drawerPresenter, drawer));
                Assert.Equal(new Rect(drawerPresenter.Bounds.Size).Deflate(drawer.Padding), BoundsIn(navigation, drawer));

                var bottomHeight = bottomBar.Bounds.Height;
                Assert.True(bottomHeight > 0);
                Assert.True(bottomAction.IsEffectivelyVisible);
                var expectedHost = new Rect(0, navigation.EffectiveBarHeight,
                    navigation.Bounds.Width, navigation.Bounds.Height - navigation.EffectiveBarHeight - bottomHeight);
                Assert.Equal(expectedHost, BoundsIn(host, navigation));
                var front = navigation.GetVisualDescendants().OfType<ContentPresenter>()
                    .Single(presenter => presenter.TemplatedParent == navigation && presenter.Child == root);
                Assert.Equal(navigation.Padding, front.Padding);
                Assert.Equal(expectedHost, BoundsIn(front, navigation));
                Assert.Equal(expectedHost.Deflate(navigation.Padding), BoundsIn(root, navigation));
                Assert.Equal(new Thickness(19, 3, 8, 17), pagePresenter.Padding);
                Assert.Equal(new Rect(root.Bounds.Size), BoundsIn(pagePresenter, root));
                Assert.Equal(new Rect(root.Bounds.Size).Deflate(pagePresenter.Padding), BoundsIn(body, root));
                Assert.Equal(37, BoundsIn(body, drawer).X);
                Assert.True(BoundsIn(bar, navigation).Contains(BoundsIn(top, navigation)));
                Assert.True(BoundsIn(top, navigation).Height > 0);
                Assert.Equal(expectedHost.Bottom, BoundsIn(bottomBar, navigation).Y);
                Assert.Equal(navigation.Bounds.Height, BoundsIn(bottomBar, navigation).Bottom);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task NavigationSlotsTransitionsAndCancellationUseTheNativeStack(bool fluent)
    {
        var root = new ContentPage { Header = "Trails", Content = new Border() };
        var title = new FuncDataTemplate<string>((text, _) => new TextBlock { Text = text });
        var detail = new ContentPage { Header = "Cedar Loop", HeaderTemplate = title, Content = new Border() };
        var navigation = new NavigationPage { Content = root, HasShadow = true };
        var window = Show(navigation, fluent);
        try
        {
            var slide = Assert.IsType<PageSlide>(navigation.PageTransition);
            Assert.Equal(TimeSpan.FromMilliseconds(300), slide.Duration);
            Assert.Equal(TimeSpan.FromMilliseconds(250), Assert.IsType<PageSlide>(navigation.ModalTransition).Duration);

            var cancel = true;
            root.Navigating += args =>
            {
                args.Cancel = cancel;
                return Task.CompletedTask;
            };
            detail.Navigating += args =>
            {
                args.Cancel = cancel;
                return Task.CompletedTask;
            };
            var transition = new RecordingTransition();
            await navigation.PushAsync(detail, transition);
            Assert.Same(root, navigation.CurrentPage);
            Assert.Empty(transition.Calls);

            cancel = false;
            await navigation.PushAsync(detail, transition);
            Layout(window);
            var push = Assert.Single(transition.Calls);
            Assert.True(push.Forward);
            Assert.Equal(root, push.FromContent);
            Assert.Equal(detail, push.ToContent);
            Assert.Contains(Assert.IsType<ContentPresenter>(push.From).Name, new[] { "PART_PagePresenter", "PART_PageBackPresenter" });
            Assert.Contains(Assert.IsType<ContentPresenter>(push.To).Name, new[] { "PART_PagePresenter", "PART_PageBackPresenter" });
            Assert.NotSame(push.From, push.To);
            Assert.Null(Assert.IsType<ContentPresenter>(push.From).Content);
            Assert.Same(slide, navigation.PageTransition);
            Assert.Same(navigation, detail.Navigation);
            var header = Part<ContentPresenter>(navigation, "PART_Header");
            Assert.Same(title, header.ContentTemplate);
            Assert.Equal("Cedar Loop", Assert.IsType<TextBlock>(header.Child).Text);
            var shadow = Part<Decorator>(navigation, "PART_NavBarShadow");
            Assert.True(shadow.IsVisible);
            Assert.Equal(navigation.EffectiveBarHeight, shadow.Margin.Top);
            NavigationPage.SetBarLayoutBehavior(detail, BarLayoutBehavior.Overlay);
            Layout(window);
            Assert.Equal(0, BoundsIn(Part<Panel>(navigation, "PART_ContentHost"), navigation).Y);

            var custom = new TextBlock { Text = "Back to trails" };
            NavigationPage.SetBackButtonContent(detail, custom);
            NavigationPage.SetIsBackButtonEnabled(detail, false);
            Layout(window);
            var backButton = Part<Button>(navigation, "PART_BackButton");
            Assert.False(backButton.IsEnabled);
            Assert.Same(custom, Part<ContentPresenter>(navigation, "PART_BackButtonContentPresenter").Child);
            NavigationPage.SetIsBackButtonEnabled(detail, true);
            Assert.True(backButton.IsEnabled);

            cancel = true;
            Click(window, backButton);
            Assert.Same(detail, navigation.CurrentPage);
            var modal = new ContentPage { Header = "Map", Content = new Border() };
            await navigation.PushModalAsync(modal, transition);
            Assert.Empty(navigation.ModalStack);
            Assert.Single(transition.Calls);

            cancel = false;
            await navigation.PushModalAsync(modal, transition);
            Layout(window);
            Assert.Same(modal, Assert.Single(navigation.ModalStack));
            var modalPush = transition.Calls[1];
            Assert.Equal(modal, modalPush.ToContent);
            Assert.True(modalPush.Forward);
            var modalPresenter = Assert.IsType<ContentPresenter>(modalPush.To);
            Assert.Equal("PART_ModalPresenter", modalPresenter.Name);
            Assert.True(modalPresenter.IsEffectivelyVisible);
            Assert.Same(modal, modalPresenter.Child);
            Assert.Equal(new Rect(navigation.Bounds.Size), BoundsIn(modalPresenter, navigation));
            Assert.Same(detail, navigation.CurrentPage);
            modal.Navigating += args =>
            {
                args.Cancel = cancel;
                return Task.CompletedTask;
            };
            cancel = true;
            Assert.Null(await navigation.PopModalAsync(transition));
            Assert.True(modalPresenter.IsEffectivelyVisible);
            Assert.Equal(2, transition.Calls.Count);
            cancel = false;
            Assert.Same(modal, await navigation.PopModalAsync(transition));
            Layout(window);
            Assert.Empty(navigation.ModalStack);
            Assert.False(transition.Calls[2].Forward);
            Assert.Same(modalPresenter, transition.Calls[2].From);
            Assert.False(modalPresenter.IsVisible);

            Assert.Same(detail, await navigation.PopAsync(transition));
            Layout(window);
            Assert.False(transition.Calls[3].Forward);
            Assert.Equal(detail, transition.Calls[3].FromContent);
            Assert.Equal(root, transition.Calls[3].ToContent);
            Assert.Same(root, Assert.Single(navigation.NavigationStack));
            Assert.Null(detail.Navigation);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitThemesOverrideImplicitThemesAndCanBeCleared()
    {
        var navigation = new NavigationPage { Content = new ContentPage() };
        var drawer = new DrawerPage { Content = navigation, Drawer = new Border() };
        var window = Show(drawer);
        try
        {
            var barHeight = navigation.BarHeight;
            Assert.True(drawer.TryFindResource(typeof(DrawerPage), out var drawerResource));
            Assert.True(navigation.TryFindResource(typeof(NavigationPage), out var navigationResource));
            drawer.Theme = new ControlTheme(typeof(DrawerPage)) { BasedOn = Assert.IsType<ControlTheme>(drawerResource) };
            drawer.Theme.Setters.Add(new Setter(DrawerPage.DrawerBackgroundProperty, Brushes.Fuchsia));
            navigation.Theme = new ControlTheme(typeof(NavigationPage)) { BasedOn = Assert.IsType<ControlTheme>(navigationResource) };
            navigation.Theme.Setters.Add(new Setter(NavigationPage.BarHeightProperty, 53d));
            Layout(window);
            Assert.Same(Brushes.Fuchsia, Part<SplitView>(drawer, "PART_SplitView").PaneBackground);
            Assert.Equal(53, Part<Decorator>(navigation, "PART_NavigationBar").Bounds.Height);

            drawer.ClearValue(StyledElement.ThemeProperty);
            navigation.ClearValue(StyledElement.ThemeProperty);
            Layout(window);
            Assert.NotSame(Brushes.Fuchsia, Part<SplitView>(drawer, "PART_SplitView").PaneBackground);
            Assert.Equal(barHeight, Part<Decorator>(navigation, "PART_NavigationBar").Bounds.Height);
        }
        finally { window.Close(); }
    }

    private static string GlyphPixels(Window window, PathIcon icon)
    {
        Assert.True(icon.IsEffectivelyVisible);
        var bounds = BoundsIn(icon, window);
        Assert.True(bounds.Width > 0 && bounds.Height > 0);
        var foreground = Assert.IsAssignableFrom<ISolidColorBrush>(icon.Foreground).Color;
        var color = new SKColor(foreground.R, foreground.G, foreground.B, foreground.A);
        using var frame = window.CaptureRenderedFrame()!;
        using var stream = new MemoryStream();
        frame.Save(stream, PngBitmapEncoderOptions.Default);
        stream.Position = 0;
        using var bitmap = SKBitmap.Decode(stream);
        var pixels = string.Concat(from y in Enumerable.Range((int)bounds.Y, (int)bounds.Height)
                                   from x in Enumerable.Range((int)bounds.X, (int)bounds.Width)
                                   select MatchesForeground(bitmap.GetPixel(x, y)) ? '#' : '.');
        Assert.True(pixels.Contains('#'), $"The glyph should contain the foreground {color} in {bounds}.");
        Assert.Contains('.', pixels);
        return pixels;

        // Interaction layers can still be fading after a key or pointer release.
        bool MatchesForeground(SKColor sample) =>
            sample.Alpha == color.Alpha &&
            Math.Abs(sample.Red - color.Red) + Math.Abs(sample.Green - color.Green) +
            Math.Abs(sample.Blue - color.Blue) <= 42;
    }

    private static T Part<T>(TemplatedControl owner, string name) where T : Control =>
        Assert.Single(owner.GetVisualDescendants().OfType<T>(), part => part.Name == name && part.TemplatedParent == owner);

    private static Rect BoundsIn(Visual visual, Visual relativeTo) =>
        new Rect(visual.Bounds.Size).TransformToAABB(visual.TransformToVisual(relativeTo)!.Value);

    private static void Click(Window window, Control target)
    {
        using var frame = window.CaptureRenderedFrame();
        var point = BoundsIn(target, window).Center;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private static Window Show(Control content, bool fluent = false)
    {
        var window = new MotionTestWindow { Width = 440, Height = 285, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(fluent ? new FluentTheme() : new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static async Task WaitForPaneLength(Window window, SplitView split, double expected)
    {
        var root = Part<Panel>(split, "PART_PaneRoot");
        var horizontal = split.PanePlacement is SplitViewPanePlacement.Left or SplitViewPanePlacement.Right;
        var deadline = Environment.TickCount64 + 1500;
        while (true)
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Layout(window);
            var length = horizontal ? root.Bounds.Width : root.Bounds.Height;
            if (length == expected)
                return;
            Assert.True(Environment.TickCount64 < deadline, $"Pane length did not reach {expected}. Last length: {length}.");
            await Task.Delay(20);
        }
    }

    private sealed class RecordingTransition : IPageTransition
    {
        public List<(Visual? From, Visual? To, bool Forward, object? FromContent, object? ToContent)> Calls { get; } = [];

        public Task Start(Visual? from, Visual? to, bool forward, CancellationToken cancellationToken)
        {
            Calls.Add((from, to, forward, (from as ContentPresenter)?.Content, (to as ContentPresenter)?.Content));
            return Task.CompletedTask;
        }
    }
}
