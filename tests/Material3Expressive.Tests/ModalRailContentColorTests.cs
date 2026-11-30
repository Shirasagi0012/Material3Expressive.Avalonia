using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class ModalRailContentColorTests
{
    [AvaloniaFact]
    public void DataTemplate_KeepsItsItemWhileInheritingTheModalContentColor()
    {
        using var clock = new MotionTestClockScope();
        TextBlock? label = null;
        var rail = new ModalWideNavigationRail
        {
            Foreground = Brushes.Teal,
            ModalForeground = Brushes.Blue,
            ItemsSource = new[] { "Account" },
            ItemTemplate = new FuncDataTemplate<string>((name, _) => label = new TextBlock { Text = name })
        };
        var window = DialogTests.Show(rail);
        try
        {
            var initial = Assert.IsType<TextBlock>(label);
            Assert.Equal(Brushes.Teal, initial.Foreground);
            _ = rail.State.ExpandAsync();
            Settle(clock, window);
            Assert.Same(initial, label);
            Assert.Equal(Brushes.Blue, initial.Foreground);
            Assert.Equal("Account", initial.DataContext);
            rail.ModalForeground = Brushes.Navy;
            Assert.Equal(Brushes.Navy, initial.Foreground);
            _ = rail.State.CollapseAsync();
            Settle(clock, window);
            Assert.Same(initial, label);
            Assert.Equal(Brushes.Teal, initial.Foreground);
            Assert.Equal("Account", initial.DataContext);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MovedContent_InheritsTheActiveSurfaceColorAndKeepsItsOwnValues(bool hide)
    {
        using var clock = new MotionTestClockScope();
        var bare = new TextBlock { Text = "Home" };
        var styled = new TextBlock { Text = "Search" };
        styled.Styles.Add(new Style(x => x.OfType<TextBlock>())
        {
            Setters = { new Setter(TextBlock.ForegroundProperty, Brushes.Coral) }
        });
        var own = new TextBlock { Text = "Settings", Foreground = Brushes.Lime };
        var rail = new ModalWideNavigationRail
        {
            HideOnCollapse = hide,
            DataContext = "inline data",
            Foreground = Brushes.Teal,
            ModalForeground = Brushes.Blue,
            Items = { bare, styled, own }
        };
        var window = DialogTests.Show(rail);
        try
        {
            if (!hide) Assert.Equal(Brushes.Teal, bare.Foreground);
            _ = rail.State.ExpandAsync();
            Settle(clock, window);
            Assert.Equal(Brushes.Blue, bare.Foreground);
            Assert.Equal(Brushes.Coral, styled.Foreground);
            Assert.Equal(Brushes.Lime, own.Foreground);
            Assert.Same(rail, bare.Parent);
            rail.DataContext = "modal data";
            Assert.Equal("modal data", bare.DataContext);
            rail.ModalBackground = Brushes.Pink;
            rail.ModalForeground = Brushes.Brown;
            Assert.Equal(Brushes.Brown, bare.Foreground);
            rail.ModalForeground = Brushes.Navy;
            Assert.Equal(Brushes.Navy, bare.Foreground);
            own.ClearValue(TextBlock.ForegroundProperty);
            Assert.Equal(Brushes.Navy, own.Foreground);
            rail.Foreground = Brushes.Purple;
            _ = rail.State.CollapseAsync();
            Settle(clock, window);
            if (!hide) Assert.Equal(Brushes.Purple, bare.Foreground);
            _ = rail.State.ExpandAsync();
            Settle(clock, window);
            Assert.Equal(Brushes.Navy, bare.Foreground);
            Assert.Equal(Brushes.Coral, styled.Foreground);

            rail.Items.Remove(bare);
            window.Content = new ContentControl { Foreground = Brushes.Red, Content = bare };
            window.UpdateLayout();
            Assert.Equal(Brushes.Red, bare.Foreground);
            rail.ModalForeground = Brushes.Gold;
            Assert.Equal(Brushes.Red, bare.Foreground);
        }
        finally { window.Close(); }
    }

    private static void Settle(MotionTestClockScope clock, Window window)
    {
        for (var i = 0; i < 90; i++)
        {
            clock.AdvanceBy(TimeSpan.FromMilliseconds(16));
            window.UpdateLayout();
        }
    }
}
