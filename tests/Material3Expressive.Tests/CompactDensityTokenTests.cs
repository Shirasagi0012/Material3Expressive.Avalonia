using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class CompactDensityTokenTests
{
    [AvaloniaFact]
    public void CompactScopeUpdatesFieldAndListLayoutWithoutAffectingSibling()
    {
        using var clock = new MotionTestClockScope();
        var field = new TextBox { Text = "alex@example.com", FontFamily = FontManager.Current.DefaultFontFamily };
        MaterialTextField.SetLabel(field, "Email");
        var combo = new ComboBox { SelectedIndex = 0, ItemsSource = new[] { "Local time", "UTC" } };
        MaterialComboBox.SetLabel(combo, "Time zone");
        var one = new ListItem { Content = "Account", InteractionMode = ListItemInteractionMode.Click };
        var two = new ListItem { Content = "Notifications", SupportingContent = "Email and desktop" };
        var three = new ListItem { Content = "Privacy", SupportingContent = "Profile visibility", OverlineContent = "Account settings" };
        var sibling = new TextBox { Text = "Default" };
        var scope = new StackPanel { Children = { field, combo, one, two, three } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(new StackPanel { Children = { scope, sibling } }, height: 520, fluent: true);
        try
        {
            combo.Theme = (ControlTheme)window.FindResource("MaterialFilledComboBoxTheme")!;
            Flush(window);
            Assert.Equal(56, Part<TextFieldLayout>(field).ContainerBounds.Height);
            Assert.Equal(56, one.Bounds.Height);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);

            Assert.Equal(new Thickness(16, 4), field.Padding);
            Assert.Equal(48, Part<TextFieldLayout>(field).ContainerBounds.Height);
            Assert.Equal(48, combo.Bounds.Height);
            Assert.Equal(48, one.Bounds.Height);
            Assert.Equal(64, two.Bounds.Height);
            Assert.Equal(80, three.Bounds.Height);
            Assert.Equal(56, Part<TextFieldLayout>(sibling).ContainerBounds.Height);

            scope.Resources[Sys.TypeScale.FontScale] = 1.25d;
            Flush(window);
            var fieldLayout = Part<TextFieldLayout>(field);
            var label = Part<Control>(fieldLayout, "Label");
            var editor = Part<Control>(fieldLayout, "Editor");
            Assert.True(editor.Bounds.Top >= label.Bounds.Bottom);
            Assert.True(editor.Bounds.Bottom <= fieldLayout.ContainerBounds.Bottom);

            scope.Resources.Remove(Sys.TypeScale.FontScale);
            resources.Children.Clear();
            Flush(window);
            Assert.Equal(56, Part<TextFieldLayout>(field).ContainerBounds.Height);
            Assert.Equal(56, one.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactButtonsShrinkTheirSurfaceAndKeepTheInteractiveLayoutAndMenuBarHeight()
    {
        using var clock = new MotionTestClockScope();
        var button = new Button { Content = "Save" };
        var toggle = new ToggleButton { Content = "Auto-save" };
        var menuItem = new MenuItem { Header = "File" };
        var scope = new StackPanel { Children = { button, toggle, new Menu { Items = { menuItem } } } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            scope.Resources[Comp.ButtonSmall.ContainerHeight] = 42d;
            Flush(window);
            Assert.Equal(42, Part<MenuItemChrome>(menuItem).MinimumContainerHeight);
            scope.Resources.Remove(Comp.ButtonSmall.ContainerHeight);
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);

            Assert.Equal(36, Part<MaterialSurface>(button, "PART_Container").Bounds.Height);
            Assert.Equal(36, Part<ButtonLayout>(toggle).ContainerMinHeight);
            Assert.Equal(new Thickness(12, 8), toggle.Padding);
            Assert.Equal(48, button.Bounds.Height);
            Assert.Equal(48, toggle.Bounds.Height);
            Assert.Equal(40, Part<MenuItemChrome>(menuItem).MinimumContainerHeight);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void AlertDialogUsesCompactLayoutFromItsLocalScopeWhenPresentedInTheOverlay()
    {
        using var clock = new MotionTestClockScope();
        var dialog = new AlertDialog
        {
            Title = new Border { Width = 10, Height = 10 },
            Content = new Border { Width = 40, Height = 40 },
            ConfirmButton = new Border { Width = 40, Height = 40 },
            IsOpen = true,
            AnimateTransition = false,
        };
        var scope = new Grid { Children = { dialog } };
        var resources = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(resources);
        var window = DialogTests.Show(scope);
        try
        {
            var surface = Part<MaterialSurface>(window, "PART_Container");
            var standardHeight = surface.Bounds.Height;
            resources.Children.Add(new CompactDensityTokenSource());
            Flush(window);

            Assert.Equal(standardHeight - 16, surface.Bounds.Height);
            Assert.Equal(new Thickness(20), Part<AlertDialogColumn>(surface).Margin);
        }
        finally { window.Close(); }
    }

    private static T Part<T>(Control root, string? name = null) where T : Control =>
        root.GetVisualDescendants().OfType<T>().Single(control => name is null || control.Name == name);

    private static void Flush(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }
}
