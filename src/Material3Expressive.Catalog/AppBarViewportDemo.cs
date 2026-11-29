using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using ComposeAnimation;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

internal sealed class AppBarViewportDemo : Window
{
    public AppBarViewportDemo()
    {
        Title = "App bars with a custom viewport";
        Width = 480;
        Height = 440;
        AnimationScope.Initialize(this);
        var top = new TopAppBarScrollBehavior(TopAppBarScrollMode.ExitUntilCollapsed);
        var bottom = new BottomAppBarScrollBehavior();
        var topBar = new MediumTopAppBar { Title = "Custom viewport", ScrollBehavior = top };
        var bottomBar = new BottomAppBar { ScrollBehavior = bottom };
        var scope = new AppBarScrollScope { TopScrollBehavior = top, BottomScrollBehavior = bottom };
        var rows = new StackPanel { Margin = new Thickness(16, 0) };
        for (var i = 1; i <= 40; i++)
            rows.Children.Add(new TextBlock { Text = $"Item {i}", Height = 40 });
        var viewport = new Canvas { Background = Brushes.Transparent, ClipToBounds = true, Children = { rows } };
        double offset = 0;
        void Scroll(double dip)
        {
            scope.Interrupt();
            var scale = RenderScaling;
            scope.DispatchScroll(new Vector(0, dip * scale), remaining =>
            {
                var next = Math.Clamp(offset - remaining.Y / scale, 0, Math.Max(0, rows.Bounds.Height - viewport.Bounds.Height));
                var consumed = offset - next;
                offset = next;
                Canvas.SetTop(rows, -offset);
                top.IsScrollingContentAtStart = offset == 0;
                return new Vector(0, consumed * scale);
            });
        }
        viewport.PointerWheelChanged += (_, args) =>
        {
            if (args.Delta.Y == 0) return;
            Scroll(args.Delta.Y * 40);
            args.Handled = true;
        };
        var up = new Button { Content = "Scroll up" };
        var down = new Button { Content = "Scroll down" };
        var settle = new Button { Content = "Release" };
        up.Click += (_, _) => Scroll(32);
        down.Click += (_, _) => Scroll(-32);
        settle.Click += async (_, _) =>
        {
            try { await scope.DispatchFlingAsync(default, (_, _) => Task.FromResult(default(Vector))); }
            catch (OperationCanceledException) { }
        };
        bottomBar.CustomContent = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 8, Children = { up, down, settle }
        };
        var layout = new DockPanel { Children = { topBar, bottomBar, viewport } };
        DockPanel.SetDock(topBar, Dock.Top);
        DockPanel.SetDock(bottomBar, Dock.Bottom);
        scope.Child = layout;
        Content = scope;
    }
}
