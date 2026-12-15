using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using ComposeAnimation.Runtime;

namespace ComposeAnimation.Test;

public class SheetTest
{
    [Fact]
    public Task BooleanBindingOwnsVisibilityBeforeTemplateAndSurvivesOpenFrom() => OnUi(() =>
    {
        var root = AvaloniaRuntimeXamlLoader.Parse<Grid>("""
            <Grid xmlns="https://github.com/avaloniaui"
                  xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml"
                  xmlns:ca="https://github.com/Shirasagi0012/ComposeAnimation"
                  xmlns:test="using:ComposeAnimation.Test"
                  x:DataType="test:SheetBindingModel" x:CompileBindings="True">
                <ContentControl VerticalAlignment="Bottom" Height="90">
                    <Grid x:Name="Bar">
                        <Border Width="48" Height="48" ca:Sheet.Part="picture"/>
                    </Grid>
                </ContentControl>
                <Grid>
                    <Border x:Name="Full" Background="LightBlue" ca:Sheet.IsOpen="{Binding Open}">
                        <Border Width="180" Height="180" ca:Sheet.Part="picture"/>
                    </Border>
                </Grid>
            </Grid>
            """, typeof(SheetTest).Assembly);
        var model = new SheetBindingModel();
        root.DataContext = model;
        var bar = root.FindControl<Grid>("Bar")!;
        var full = root.FindControl<Border>("Full")!;
        using var clock = new ManualFrameSource();
        var window = new AnimationTestWindow(clock) { Content = root, Width = 320, Height = 600 };
        try
        {
            window.Show();
            Flush(window);
            Assert.False(full.IsVisible);
            Sheet.SetFrom(full, bar);
            Assert.False(full.IsVisible);
            Sheet.OpenFrom(full, bar);
            Flush(window);
            Assert.True(model.Open);
            Assert.True(full.IsVisible);
            Advance(window, clock);
            using (var pointer = window.TouchBegin(new Point(154, 212)))
            {
                window.TouchMove(pointer, new Point(160, 595));
                Assert.Equal(383, full.TranslatePoint(default, window)!.Value.Y, 6);
                window.TouchEnd(pointer, new Point(160, 595));
            }
            Advance(window, clock);
            Assert.False(model.Open);
            Assert.False(full.IsVisible);
            full.ClearValue(Sheet.FromProperty);
            Assert.False(full.IsVisible);
            model.Open = true;
            Assert.True(full.IsVisible);
            model.Open = false;
            Assert.False(full.IsVisible);
            full.ClearValue(Sheet.IsOpenProperty);
            Assert.True(full.IsVisible);
        }
        finally
        {
            window.Close();
        }
    });

    [Fact]
    public Task ExplicitSourceIsPerOpeningAndSupportsTheSourceItselfAsAPart() => OnUi(() =>
    {
        using var scene = new Scene();
        var source = scene.Position(scene.RowArt);
        Sheet.OpenFrom(scene.Full, scene.RowArt);
        scene.Flush();
        Assert.Equal(source, scene.Position(scene.Art));
        Assert.Equal(scene.Position(scene.SmallPlay), scene.Position(scene.Play));
        scene.Settle(true);
        scene.Model.Open = false;
        scene.Settle(false);
        scene.Model.Open = true;
        scene.Flush();
        Assert.Equal(scene.Position(scene.SmallArt), scene.Position(scene.Art));
        scene.Settle(true);
    });

    [Fact]
    public Task OpenFromUsesAMountedSourceBeyondTheCommonPanel() => OnUi(() =>
    {
        using var s = new Scene();
        s.Window.Content = null;
        Sheet.SetBackdrop(s.Full, null);
        var outside = new Border
        {
            Width = 64, Height = 64, HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 130, 0, 0)
        };
        Sheet.SetPart(outside, "art");
        s.Window.Content = new Grid { Children = { outside, s.Host } };
        s.Flush();
        var start = s.Position(outside);
        Sheet.OpenFrom(s.Full, outside);
        s.Flush();
        Assert.Equal(start, s.Position(s.Art));
        Assert.Equal(s.Position(s.SmallPlay), s.Position(s.Play));
        s.Settle(true);
        Assert.Equal(1, outside.Opacity);
    });

    [Fact]
    public Task UnmarkedLaunchButtonsOpenFromTheCompactView() => OnUi(() =>
    {
        using var s = new Scene();
        Sheet.SetPart(s.RowArt, null);
        s.Row.Opacity = .7;
        s.Click(s.Row);
        Assert.Equal(.7, s.Row.Opacity);
        Assert.Equal(s.Position(s.SmallArt), s.Position(s.Art));
        s.Settle(true);
    });

    [Fact]
    public Task RowClickLaunchesFromTheRightPartEvenAfterTheRowLeaves() => OnUi(() =>
    {
        using var scene = new Scene();
        var launch = scene.Position(scene.RowArt);
        scene.Click(scene.Row);
        Assert.True(scene.Model.Open);
        Assert.Equal(launch, scene.Position(scene.Art));
        Assert.Equal(scene.Position(scene.SmallPlay), scene.Position(scene.Play));
        scene.Step(16);
        scene.Step(96);
        var partial = scene.Position(scene.Art);
        Assert.InRange(partial.Width, 49, 159);
        scene.Backdrop.Children.Remove(scene.Row);
        scene.Flush();
        Assert.Equal(partial, scene.Position(scene.Art));
        scene.Settle(true);
        scene.Model.Open = false;
        scene.Settle(false);
        Assert.Equal(1, scene.Row.Opacity);
    });

    [Fact]
    public Task LateOrUnrelatedCommandCannotClaimAnEarlierClick() => OnUi(() =>
    {
        using var scene = new Scene();
        scene.Row.Command = null;
        scene.Click(scene.Row);
        Assert.False(scene.Model.Open);
        scene.Model.Open = true;
        scene.Flush();
        Assert.Equal(scene.Position(scene.SmallArt), scene.Position(scene.Art));
        scene.Settle(true);
    });

    [Fact]
    public Task DuplicateNameOnlySkipsThatPair() => OnUi(() =>
    {
        using var scene = new Scene();
        Sheet.SetPart(scene.SmallPlay, "art");
        scene.Click(scene.OpenButton);
        scene.Step(16);
        scene.Step(90);
        Assert.InRange(scene.Position(scene.Full).Top, 20, 480);
        Assert.Equal(160, scene.Position(scene.Art).Width);
        scene.Settle(true);
    });

    [Fact]
    public Task NormalRestingValuesAndMissingClockRecovery() => OnUi(() =>
    {
        using var scene = new Scene(new BrokenClock());
        scene.Click(scene.Row);
        Assert.Single(scene.Errors);
        Assert.Equal("frame error", scene.Errors.Single().Message);
        Assert.True(scene.Full.IsVisible);
        Assert.True(scene.Full.ClipToBounds);
        Assert.Equal(0, scene.Position(scene.Full).Top);
        Assert.Equal(160, scene.Position(scene.Art).Width);
        Assert.Equal(1, scene.Row.Opacity);
        Assert.Null(scene.Full.RenderTransform);
    });

    private sealed class BrokenClock : IFrameSource
    {
        public void VerifyAccess() => Dispatcher.UIThread.VerifyAccess();
        public ValueTask<TimeSpan> NextFrameAsync(CancellationToken token) =>
            ValueTask.FromException<TimeSpan>(new InvalidOperationException("frame error"));
    }

    internal static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    internal static void Advance(Window window, ManualFrameSource clock)
    {
        Flush(window);
        clock.Pump(TimeSpan.FromMilliseconds(16));
        clock.Pump(TimeSpan.FromMilliseconds(1500));
        Flush(window);
        Assert.Equal(0, clock.PendingFrameCount);
    }

    internal sealed class Scene : IDisposable
    {
        internal readonly SheetBindingModel Model = new();
        internal readonly ManualFrameSource Clock = new();
        internal readonly AnimationTestWindow Window;
        internal readonly List<Exception> Errors = [];
        internal readonly Grid Host = new();
        internal readonly Grid Backdrop = new();
        internal readonly Grid Bar = new()
        {
            Height = 100, VerticalAlignment = VerticalAlignment.Bottom, Background = Brushes.Teal
        };
        internal readonly Grid Full = new() { Background = Brushes.Pink, ClipToBounds = true };
        internal readonly Button Row;
        internal readonly Border RowArt = Picture(48);
        internal readonly Border SmallArt = Picture(48);
        internal readonly Border Art = Picture(160);
        internal readonly Button SmallPlay = new()
        {
            Width = 40, Height = 40, HorizontalAlignment = HorizontalAlignment.Right
        };
        internal readonly Button Play = new()
        {
            Width = 64, Height = 64, VerticalAlignment = VerticalAlignment.Bottom,
            HorizontalAlignment = HorizontalAlignment.Center
        };
        internal readonly Button OpenButton;
        internal readonly Button Other = new()
        {
            Width = 60, Height = 40, VerticalAlignment = VerticalAlignment.Top,
            HorizontalAlignment = HorizontalAlignment.Right, ZIndex = 10
        };

        private static Border Picture(int side)
        {
            var control = new Border
            {
                Width = side, Height = side, Background = Brushes.Blue, HorizontalAlignment = HorizontalAlignment.Left,
                VerticalAlignment = VerticalAlignment.Center
            };
            Sheet.SetPart(control, "art");
            return control;
        }

        internal Scene(IFrameSource? source = null)
        {
            OpenButton = new Button
            {
                Width = 110, Height = 68, HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center, Command = new RelayCommand(() => Model.Open = true)
            };
            Row = new Button
            {
                Width = 170, Height = 68, Margin = new Thickness(24, 260, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Content = RowArt, Command = OpenButton.Command
            };
            Art.HorizontalAlignment = HorizontalAlignment.Center;
            Art.VerticalAlignment = VerticalAlignment.Top;
            Art.Margin = new Thickness(0, 50, 0, 0);
            Sheet.SetPart(Play, "play");
            Sheet.SetPart(SmallPlay, "play");
            Bar.Children.AddRange([SmallArt, OpenButton, SmallPlay]);
            Full.Children.AddRange([Art, Play]);
            Backdrop.Children.Add(Row);
            Host.Children.AddRange([Backdrop, Bar, Full, Other]);
            Sheet.SetFrom(Full, Bar);
            Sheet.SetBackdrop(Full, Backdrop);
            Full.Bind(Sheet.IsOpenProperty, new Binding(nameof(Model.Open)) { Source = Model });
            Window = new AnimationTestWindow(source ?? Clock) { Content = Host, Width = 360, Height = 600 };
            Window.AnimationRoot.AnimationFailed += (_, failure) => Errors.Add(failure.Exception);
            Window.Show();
            Flush();
        }

        internal void Flush() => SheetTest.Flush(Window);

        internal void Step(double ms)
        {
            Clock.AdvanceBy(TimeSpan.FromMilliseconds(ms));
            Flush();
        }

        internal void Settle(bool open)
        {
            Advance(Window, Clock);
            Assert.Empty(Errors);
            Assert.Equal(open, Model.Open);
            Assert.Equal(open, Full.IsVisible);
            Assert.Equal(open ? 0 : 1, Bar.Opacity);
            Assert.Equal(!open, Bar.IsEnabled);
        }

        internal Rect Position(Control control) =>
            new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(Window)!.Value);

        internal void Click(Button control)
        {
            var point = Position(control).Center;
            Window.MouseMove(point);
            Window.MouseDown(point, MouseButton.Left);
            Window.MouseUp(point, MouseButton.Left);
            Window.MouseMove(new Point(1, 1));
            Flush();
        }

        public void Dispose()
        {
            Window.Close();
            Dispatcher.UIThread.RunJobs();
            Clock.Dispose();
        }
    }
}

public sealed class SheetBindingModel : AvaloniaObject
{
    public static readonly StyledProperty<bool> OpenProperty =
        AvaloniaProperty.Register<SheetBindingModel, bool>(nameof(Open));

    public bool Open
    {
        get => GetValue(OpenProperty);
        set => SetValue(OpenProperty, value);
    }
}
