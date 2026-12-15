using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using SkiaSharp;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class NativeNotificationThemeTests
{
    [AvaloniaFact]
    public void DensityResizesLiveCardsAndPreservesCustomContentAndLocalValues()
    {
        var (window, manager) = Show();
        var resources = new MaterialResource();
        manager.Resources.MergedDictionaries.Add(resources);
        try
        {
            manager.Show("Saved", NotificationType.Success, TimeSpan.Zero);
            manager.Show(new Notification("Status", "Connected", expiration: TimeSpan.Zero));
            manager.Show(new Border { Height = 76 }, NotificationType.Information, TimeSpan.Zero);
            Layout(window);
            var stack = Part<ReversibleStackPanel>(manager, "PART_Items");
            var simple = Assert.IsType<NotificationCard>(stack.Children[0]);
            var details = Assert.IsType<NotificationCard>(stack.Children[1]);
            var custom = Assert.IsType<NotificationCard>(stack.Children[2]);
            var lines = Assert.IsType<StackPanel>(Part<ContentPresenter>(details, "PART_ContentPresenter").Child);
            var close = Part<Button>(simple, "CloseButton");
            Assert.Equal(new Size(32, 32), close.Bounds.Size);
            Assert.Equal(8, stack.Spacing);
            Assert.Equal(4, lines.Spacing);
            Assert.Equal(new Size(350, 65), simple.Bounds.Size);

            resources.Children.Add(new CompactDensityTokenSource());
            Layout(window);
            Assert.Equal(new Thickness(8), stack.Margin);
            Assert.Equal(4, stack.Spacing);
            Assert.Equal(2, lines.Spacing);
            Assert.Equal(new Size(300, 37), simple.Bounds.Size);
            Assert.Equal(new Thickness(10, 6), simple.Padding);
            Assert.Equal(new Size(24, 24), close.Bounds.Size);
            Assert.True(details.Bounds.Height > simple.Bounds.Height);
            Assert.True(custom.Bounds.Height >= 76);

            simple.Width = 265;
            simple.Padding = new Thickness(5);
            details.Resources[MaterialTokens.Comp.Notification.ContentMinHeight] = 80d;
            Layout(window);
            Assert.Equal(85, details.Bounds.Height);
            resources.Children.Clear();
            Layout(window);
            Assert.Equal(new Thickness(16), stack.Margin);
            Assert.Equal(8, stack.Spacing);
            Assert.Equal(4, lines.Spacing);
            Assert.Equal(new Size(265, 65), simple.Bounds.Size);
            Assert.Equal(new Thickness(5), simple.Padding);
            Assert.Equal(85, details.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task CardPressCloseButtonAndExplicitCloseRemoveTheRightCards()
    {
        var underlying = new Border { Background = Brushes.Transparent };
        var underlyingPresses = 0;
        underlying.PointerPressed += (_, _) => underlyingPresses++;
        var (window, manager) = Show(underlying);
        try
        {
            var items = Part<ReversibleStackPanel>(manager, "PART_Items");
            var layer = Assert.IsType<AdornerLayer>(manager.GetVisualParent());
            Assert.Same(AdornerLayer.GetAdornerLayer(window), layer);
            Assert.Same(layer, AdornerLayer.GetAdornedElement(manager));
            Assert.Null(manager.Theme);

            var pressed = new Calls();
            var dismissed = new Calls();
            var explicitClose = new Calls();
            var notification = new Notification("Trail report", "Cedar Loop is open.", NotificationType.Information,
                TimeSpan.Zero, pressed.Click, pressed.Close);
            var custom = new TextBlock { Text = "Custom content" };
            manager.Show(notification);
            manager.Show("Text notification", NotificationType.Warning, TimeSpan.Zero, dismissed.Click, dismissed.Close);
            manager.Show(custom, NotificationType.Error, TimeSpan.Zero, explicitClose.Click, explicitClose.Close);
            Layout(window);
            var cards = items.Children.Cast<NotificationCard>().ToArray();
            Assert.Equal(3, cards.Length);
            Assert.All(cards, card => Assert.Null(card.Theme));
            Assert.Equal(
                new[] { "Trail report", "Cedar Loop is open." },
                Part<ContentPresenter>(cards[0], "PART_ContentPresenter").GetVisualDescendants()
                    .OfType<TextBlock>().Select(text => text.Text));
            notification.Message = "The boardwalk is open.";
            Layout(window);
            Assert.Contains(Part<ContentPresenter>(cards[0], "PART_ContentPresenter").GetVisualDescendants()
                .OfType<TextBlock>(), text => text.Text == notification.Message);
            Assert.Equal("Text notification",
                Assert.IsType<TextBlock>(Part<ContentPresenter>(cards[1], "PART_ContentPresenter").Child).Text);
            Assert.Same(custom, Part<ContentPresenter>(cards[2], "PART_ContentPresenter").Child);

            var fullHeight = items.Bounds.Height;
            Click(window, At(items, window, new Point(30, cards[0].Bounds.Bottom + items.Spacing / 2)));
            Click(window, new Point(30, 250));
            Assert.Equal(2, underlyingPresses);

            Click(window, BoundsIn(Part<ContentPresenter>(cards[0], "PART_ContentPresenter"), window).Center);
            Assert.True(cards[0].IsClosing);
            Assert.False(cards[0].IsClosed);
            Assert.Equal((1, 0), (pressed.Clicks, pressed.Closes));
            Assert.Contains(cards[0], items.Children);
            await WaitFor(window, () => !items.Children.Contains(cards[0]));
            Assert.Equal(new[] { cards[1], cards[2] }, items.Children);
            Assert.True(items.Bounds.Height < fullHeight);
            Assert.Equal((1, 1), (pressed.Clicks, pressed.Closes));

            var closeButton = Part<Button>(cards[1], "CloseButton");
            Assert.True(NotificationCard.GetCloseOnClick(closeButton));
            var labels = new MaterialTranslations("Material3Expressive.Components.Primitives.NotificationAutomation.json");
            Assert.Equal(labels.Get("Close"), ControlAutomationPeer.CreatePeerForElement(closeButton)!.GetName());
            Click(window, BoundsIn(closeButton, window).Center);
            Assert.True(cards[1].IsClosing);
            await WaitFor(window, () => !items.Children.Contains(cards[1]));
            Assert.Same(cards[2], Assert.Single(items.Children));
            Assert.Equal((0, 1), (dismissed.Clicks, dismissed.Closes));

            manager.Close(custom);
            await WaitFor(window, () => items.Children.Count == 0);
            Assert.Equal(0, items.Bounds.Height);
            Assert.Equal((0, 1), (explicitClose.Clicks, explicitClose.Closes));
            Assert.All(cards, card =>
            {
                Assert.True(card.IsClosed);
                Assert.False(card.IsAttachedToVisualTree());
            });
            Assert.Equal(2, underlyingPresses);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task TimerExpiresAndZeroExpirationStaysUntilCloseAll()
    {
        var (window, manager) = Show();
        try
        {
            var items = Part<ReversibleStackPanel>(manager, "PART_Items");
            var persistent = new Calls();
            var timed = new Calls();
            manager.Show(new Notification("Stays open", null, expiration: TimeSpan.Zero,
                onClick: persistent.Click, onClose: persistent.Close));
            manager.Show(new Notification("Temporary", "Expires automatically",
                expiration: TimeSpan.FromMilliseconds(300), onClick: timed.Click, onClose: timed.Close));
            Layout(window);
            var first = Assert.IsType<NotificationCard>(items.Children[0]);
            var second = Assert.IsType<NotificationCard>(items.Children[1]);
            var fullHeight = items.Bounds.Height;
            Assert.False(second.IsClosing);
            await WaitFor(window, () => !items.Children.Contains(second));
            Assert.True(second.IsClosed);
            Assert.False(second.IsAttachedToVisualTree());
            Assert.Equal((0, 1), (timed.Clicks, timed.Closes));
            Assert.Equal((0, 0), (persistent.Clicks, persistent.Closes));
            Assert.False(first.IsClosing);
            Assert.Same(first, Assert.Single(items.Children));
            Assert.True(items.Bounds.Height < fullHeight);

            manager.CloseAll();
            await WaitFor(window, () => items.Children.Count == 0);
            Assert.True(first.IsClosed);
            Assert.Equal(0, items.Bounds.Height);
            Assert.Equal((0, 1), (persistent.Clicks, persistent.Closes));
            Assert.Equal((0, 1), (timed.Clicks, timed.Closes));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task BottomStackReversesAndCapacityEvictsTheOldestOfEqualContents()
    {
        var (window, manager) = Show();
        manager.MaxItems = 2;
        try
        {
            var items = Part<ReversibleStackPanel>(manager, "PART_Items");
            var calls = new[] { new Calls(), new Calls(), new Calls() };
            manager.Position = NotificationPosition.BottomRight;
            manager.Show("Repeated", NotificationType.Information, TimeSpan.Zero, calls[0].Click, calls[0].Close);
            manager.Show("Repeated", NotificationType.Information, TimeSpan.Zero, calls[1].Click, calls[1].Close);
            Layout(window);
            var first = Assert.IsType<NotificationCard>(items.Children[0]);
            var second = Assert.IsType<NotificationCard>(items.Children[1]);
            Assert.NotSame(first, second);
            Assert.True(items.ReverseOrder);
            Assert.True(second.Bounds.Top < first.Bounds.Top);
            Assert.Equal(VerticalAlignment.Bottom, items.VerticalAlignment);
            Assert.Equal(HorizontalAlignment.Right, items.HorizontalAlignment);
            var bottom = BoundsIn(first, window).Bottom;

            manager.Show("Repeated", NotificationType.Information, TimeSpan.Zero, calls[2].Click, calls[2].Close);
            Layout(window);
            var third = Assert.IsType<NotificationCard>(items.Children[2]);
            var exitingHeight = items.Bounds.Height;
            Assert.True(first.IsClosing);
            Assert.False(second.IsClosing);
            Assert.False(third.IsClosing);
            await WaitFor(window, () => !items.Children.Contains(first));
            Assert.Equal(new[] { second, third }, items.Children);
            Assert.True(first.IsClosed);
            Assert.True(items.Bounds.Height < exitingHeight);
            Assert.Equal(bottom, BoundsIn(second, window).Bottom);
            Assert.True(third.Bounds.Top < second.Bounds.Top);
            Assert.Equal(new[] { 1, 0, 0 }, calls.Select(call => call.Closes));

            manager.Position = NotificationPosition.TopCenter;
            Layout(window);
            Assert.False(items.ReverseOrder);
            Assert.Equal(VerticalAlignment.Top, items.VerticalAlignment);
            Assert.Equal(HorizontalAlignment.Center, items.HorizontalAlignment);
            Assert.True(second.Bounds.Top < third.Bounds.Top);
            manager.Close("Repeated");
            await WaitFor(window, () => items.Children.Count == 0);
            Assert.Equal(0, items.Bounds.Height);
            Assert.All(calls, call => Assert.Equal((0, 1), (call.Clicks, call.Closes)));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void SurfaceAndTypeAccentsRenderInBothThemeVariants()
    {
        var (window, manager) = Show();
        try
        {
            var items = Part<ReversibleStackPanel>(manager, "PART_Items");
            foreach (var type in new[] { NotificationType.Information, NotificationType.Success, NotificationType.Warning, NotificationType.Error })
                manager.Show(new Notification(type.ToString(), "Trail status", type, TimeSpan.Zero));
            Layout(window);
            var cards = items.Children.Cast<NotificationCard>().ToArray();
            Assert.Equal(4, cards.Length);
            var light = ReadColors();
            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            var dark = ReadColors();
            Assert.All(light.Zip(dark), pair =>
            {
                Assert.NotEqual(pair.First.Surface, pair.Second.Surface);
                Assert.NotEqual(pair.First.Accent, pair.Second.Accent);
            });

            (SKColor Surface, SKColor Accent)[] ReadColors()
            {
                using var frame = window.CaptureRenderedFrame()!;
                using var stream = new MemoryStream();
                frame.Save(stream, PngBitmapEncoderOptions.Default);
                stream.Position = 0;
                using var bitmap = SKBitmap.Decode(stream);
                var colors = cards.Select(card =>
                {
                    var surface = Part<Border>(card, "CardSurface");
                    var bar = Part<Panel>(card, "PART_HeaderBar");
                    return (Surface: AssertPixel(surface, surface.Background, new Point(20, surface.Bounds.Height - 6)),
                        Accent: AssertPixel(bar, bar.Background, new Point(20, 1)));
                }).ToArray();
                Assert.Equal(cards.Length, colors.Select(color => color.Accent).Distinct().Count());
                return colors;

                SKColor AssertPixel(Control control, IBrush? brush, Point local)
                {
                    var color = Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;
                    var point = At(control, window, local);
                    var pixel = bitmap.GetPixel((int)point.X, (int)point.Y);
                    Assert.Equal(new SKColor(color.R, color.G, color.B, color.A), pixel);
                    return pixel;
                }
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitThemesReplaceTheImplicitManagerAndCardTemplates()
    {
        var panel = new StackPanel { Name = "PART_Items" };
        var managerTheme = new ControlTheme(typeof(WindowNotificationManager));
        managerTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
            new FuncControlTemplate<WindowNotificationManager>((_, scope) => panel.RegisterInNameScope(scope))));
        var (window, manager) = Show(managerTheme: managerTheme);
        try
        {
            var calls = new Calls();
            manager.Show("Custom template", NotificationType.Success, TimeSpan.Zero, calls.Click, calls.Close);
            Layout(window);
            var card = Assert.IsType<NotificationCard>(Assert.Single(panel.Children));
            var custom = new Border { Background = Brushes.Lime };
            var cardTheme = new ControlTheme(typeof(NotificationCard));
            cardTheme.Setters.Add(new Setter(TemplatedControl.TemplateProperty,
                new FuncControlTemplate<NotificationCard>((_, _) => custom)));
            card.Theme = cardTheme;
            Layout(window);
            Assert.Same(panel, Part<StackPanel>(manager, "PART_Items"));
            Assert.Same(custom, Assert.Single(card.GetVisualChildren()));
            Assert.True(custom.IsEffectivelyVisible);
            card.Close();
            Assert.True(card.IsClosing);
            Assert.False(card.IsClosed);
            card.IsClosed = true;
            Assert.Empty(panel.Children);
            Assert.Equal((0, 1), (calls.Clicks, calls.Closes));
        }
        finally { window.Close(); }
    }

    private static (Window Window, WindowNotificationManager Manager) Show(Control? content = null, ControlTheme? managerTheme = null)
    {
        var window = new MotionTestWindow { Width = 600, Height = 420, RequestedThemeVariant = ThemeVariant.Light };
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        var manager = new WindowNotificationManager(window) { Theme = managerTheme };
        Layout(window);
        return (window, manager);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static async Task WaitFor(Window window, Func<bool> complete)
    {
        var deadline = Environment.TickCount64 + 2500;
        do
        {
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Layout(window);
            if (complete())
                return;
            await Task.Delay(16, TestContext.Current.CancellationToken);
        } while (Environment.TickCount64 < deadline);
        Assert.True(complete(), "The notification did not leave the native items panel.");
    }

    private static T Part<T>(Control owner, string name) where T : Control =>
        owner.GetVisualDescendants().OfType<T>().Single(control => control.Name == name && control.TemplatedParent == owner);

    private static Point At(Control control, Window window, Point local) => control.TranslatePoint(local, window)!.Value;

    private static Rect BoundsIn(Control control, Window window) => new(At(control, window, default), control.Bounds.Size);

    private static void Click(Window window, Point point)
    {
        using var frame = window.CaptureRenderedFrame();
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        Layout(window);
    }

    private sealed class Calls
    {
        public int Clicks { get; private set; }
        public int Closes { get; private set; }
        public void Click() => Clicks++;
        public void Close() => Closes++;
    }
}
