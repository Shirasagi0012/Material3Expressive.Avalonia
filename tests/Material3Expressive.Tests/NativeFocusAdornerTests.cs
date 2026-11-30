using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Styles;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class NativeFocusAdornerTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void TabAndShiftTab_MoveTheMaterialOutlineBetweenNativeControls(bool withFluent)
    {
        var before = new Button { Content = "Before" };
        var splitter = new GridSplitter { Height = 16 };
        var text = new SelectableTextBlock { Text = "Mail body" };
        var panel = new StackPanel { Children = { before, splitter, text } };
        var window = Show(panel, withFluent);
        try
        {
            Assert.True(before.Focus());
            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(splitter.IsFocused);
            var lightOuter = AssertOutline(window, splitter);

            Press(window, Key.Tab, PhysicalKey.Tab);
            Assert.True(text.IsFocused);
            Assert.Equal(lightOuter, AssertOutline(window, text));

            window.RequestedThemeVariant = ThemeVariant.Dark;
            Layout(window);
            Assert.NotEqual(lightOuter, AssertOutline(window, text));

            Press(window, Key.A, PhysicalKey.A, RawInputModifiers.Control);
            Assert.Equal(text.Text, text.SelectedText);
            Press(window, Key.Tab, PhysicalKey.Tab, RawInputModifiers.Shift);
            Assert.True(splitter.IsFocused);
            AssertOutline(window, splitter);

            var layer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(splitter));
            panel.Children.Remove(splitter);
            Layout(window);
            Assert.DoesNotContain(layer.Children, child => AdornerLayer.GetAdornedElement(child) == splitter);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PointerAndProgrammaticFocusDoNotAddTheKeyboardOutline()
    {
        var text = new SelectableTextBlock { Text = "Selectable text" };
        var window = Show(text);
        try
        {
            var layer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(text));
            Assert.True(text.Focus(NavigationMethod.Tab));
            Layout(window);
            AssertOutline(window, text);
            window.FocusManager!.Focus(null);
            Assert.Empty(layer.Children);

            Assert.True(text.Focus());
            Assert.Empty(layer.Children);
            window.FocusManager.Focus(null);
            var point = text.TranslatePoint(new Point(6, 8), window)!.Value;
            window.MouseDown(point, MouseButton.Left);
            window.MouseUp(point, MouseButton.Left);
            Assert.True(text.IsFocused);
            Assert.Empty(layer.Children);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ExplicitTemplateUsesTheTreeHeaderAndExplicitNullSuppressesTheDefault()
    {
        var decoration = new Border { BorderBrush = Brushes.Magenta, BorderThickness = new Thickness(3) };
        var item = new TreeViewItem
        {
            Header = "Receipts",
            FocusAdorner = new FuncTemplate<Control>(() => decoration),
        };
        var text = new SelectableTextBlock { Text = "No adorner", FocusAdorner = null };
        var window = Show(new StackPanel { Children = { new TreeView { Items = { item } }, text } });
        try
        {
            Assert.True(item.Focus(NavigationMethod.Tab));
            Layout(window);
            var header = item.GetTemplateDescendants().OfType<Border>().Single(part => part.Name == "PART_LayoutRoot");
            var layer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(item));
            Assert.Same(decoration, Assert.Single(layer.Children));
            Assert.Same(header, AdornerLayer.GetAdornedElement(decoration));
            Assert.Equal(header.Bounds.Size, decoration.Bounds.Size);
            Assert.Equal(Colors.Magenta, BrushColor(decoration.BorderBrush));

            Assert.True(text.Focus(NavigationMethod.Tab));
            Layout(window);
            Assert.Empty(layer.Children);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NativePickerButtonKeepsItsOwnFocusStroke()
    {
        var before = new Button { Content = "Before" };
        var picker = new DatePicker();
        var window = Show(new StackPanel { Children = { before, picker } });
        try
        {
            Assert.True(before.Focus());
            Press(window, Key.Tab, PhysicalKey.Tab);
            var button = picker.GetTemplateDescendants().OfType<Button>().Single(part => part.Name == "PART_FlyoutButton");
            Assert.True(button.IsFocused);
            Assert.Equal(new Thickness(2), button.BorderThickness);
            Assert.Equal(ThemeColor(window, MaterialTokens.Sys.Color.Primary), BrushColor(button.BorderBrush));
            Assert.Empty(Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(button)).Children);
        }
        finally { window.Close(); }
    }

    private static Color AssertOutline(Window window, Control target)
    {
        var layer = Assert.IsType<AdornerLayer>(AdornerLayer.GetAdornerLayer(target));
        var outer = Assert.IsType<Border>(Assert.Single(layer.Children));
        var inner = Assert.IsType<Border>(outer.Child);
        Assert.Same(target, AdornerLayer.GetAdornedElement(outer));
        Assert.True(outer.Bounds.Width > 6 && outer.Bounds.Height > 6);
        Assert.Equal(target.Bounds.Size, outer.Bounds.Size);
        Assert.Equal(new Rect(outer.Bounds.Size).Deflate(new Thickness(2)), inner.Bounds);
        Assert.False(outer.IsHitTestVisible);
        Assert.Equal(new Thickness(2), outer.BorderThickness);
        Assert.Equal(new Thickness(1), inner.BorderThickness);
        var outerColor = BrushColor(outer.BorderBrush);
        Assert.Equal(ThemeColor(window, MaterialTokens.Sys.Color.Secondary), outerColor);
        Assert.Equal(ThemeColor(window, MaterialTokens.Sys.Color.OnSecondary), BrushColor(inner.BorderBrush));
        return outerColor;
    }

    private static Color ThemeColor(Window window, MaterialTokenKey<Color> token)
    {
        Assert.True(window.TryFindResource(token, window.ActualThemeVariant, out var color));
        return Assert.IsType<Color>(color);
    }

    private static Color BrushColor(IBrush? brush) => Assert.IsAssignableFrom<ISolidColorBrush>(brush).Color;

    private static Window Show(Control content, bool withFluent = false)
    {
        var window = new MotionTestWindow { Width = 360, Height = 280, RequestedThemeVariant = ThemeVariant.Light };
        if (withFluent)
            window.Styles.Add(new FluentTheme());
        window.Styles.Add(new MaterialTheme());
        window.Content = content;
        window.Show();
        Layout(window);
        return window;
    }

    private static void Press(Window window, Key key, PhysicalKey physical, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, physical, null);
        window.KeyRelease(key, modifiers, physical, null);
        Layout(window);
    }

    private static void Layout(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        using var frame = window.CaptureRenderedFrame();
    }
}
