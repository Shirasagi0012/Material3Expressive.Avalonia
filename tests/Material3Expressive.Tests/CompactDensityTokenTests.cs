using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Tokens;
using Xunit;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Tests;

public class CompactDensityTokenTests
{
    [AvaloniaFact]
    public void SlotAndLocalSymbolDimensionsWinOverStandaloneIconSize()
    {
        using var clock = new MotionTestClockScope();
        var symbol = new MaterialSymbol { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var scope = new Border { Child = symbol };
        var source = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(source);
        var window = DialogTests.Show(scope);
        try
        {
            Assert.True(double.IsNaN(symbol.GetValue(MaterialSymbol.DefaultSizeProperty)));
            Assert.Equal(24, MaterialSymbol.GetDefaultSize(symbol));
            Assert.Equal(new Size(24, 24), symbol.Bounds.Size);
            source.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(18, MaterialSymbol.GetDefaultSize(symbol));
            Assert.Equal(new Size(18, 18), symbol.Bounds.Size);
            MaterialSymbol.SetDefaultSize(scope, 24);
            Flush(window);
            Assert.Equal(24, MaterialSymbol.GetDefaultSize(symbol));
            Assert.Equal(new Size(24, 24), symbol.Bounds.Size);
            scope.ClearValue(MaterialSymbol.DefaultSizeProperty);
            Flush(window);
            Assert.Equal(new Size(18, 18), symbol.Bounds.Size);
            MaterialSymbol.SetDefaultSize(scope, 16);
            symbol.Width = 30;
            Flush(window);
            Assert.Equal(new Size(30, 16), symbol.Bounds.Size);
            scope.ClearValue(MaterialSymbol.DefaultSizeProperty);
            Flush(window);
            Assert.Equal(new Size(30, 18), symbol.Bounds.Size);
            source.Children.Clear();
            Flush(window);
            Assert.Equal(new Size(30, 24), symbol.Bounds.Size);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactValuesResolveToTheirDeclaredTypesInBothThemeVariants()
    {
        using var clock = new MotionTestClockScope();
        var compact = new CompactDensityTokenSource();
        var scope = new Border();
        scope.Resources.MergedDictionaries.Add(new MaterialResource { Children = { compact } });
        var window = DialogTests.Show(scope);
        try
        {
            var keys = TokenScan.KeysUnder(typeof(MaterialTokens));
            foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
            foreach (var key in keys)
            {
                if (!compact.TryGetToken(key, theme, out _)) continue;
                Assert.True(TokenResolver.TryResolve(scope, key, theme, out var value), key.DebugName);
                Assert.True(key.ValueType.IsInstanceOfType(value), $"{key.DebugName}: {value} must be {key.ValueType.Name}");
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void InteractiveMinimumRespectsExplicitScopeComponentOverridesAndRemoval()
    {
        using var clock = new MotionTestClockScope();
        var box = new MinimumInteractiveComponent { Child = new Border { Width = 12, Height = 12 } };
        var surface = new ClickableSurface { Content = new Border { Width = 12, Height = 12 } };
        var button = new Button { Content = "A" };
        var scope = new StackPanel { Children = { box, surface, button } };
        var preset = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(preset);
        var window = DialogTests.Show(scope);
        try
        {
            Check(48, 48);
            preset.Children.Add(new CompactDensityTokenSource());
            Check(28, 30);
            scope.Resources[Sys.MinimumInteractiveSize] = 35d;
            Check(35, 35);
            button.Resources[Comp.Button.MinimumInteractiveSize] = 38d;
            Check(35, 38);
            MaterialInteractiveSize.SetMinimum(scope, 44);
            Check(44, 44);
            MaterialInteractiveSize.SetMinimum(scope, 0);
            Check(12, 30);
            scope.Resources.Remove(Sys.MinimumInteractiveSize);
            button.Resources.Remove(Comp.Button.MinimumInteractiveSize);
            preset.Children.Clear();
            Check(12, 40);
            MaterialInteractiveSize.SetMinimum(scope, null);
            Check(48, 48);

            void Check(double minimumHeight, double buttonHeight)
            {
                Flush(window);
                Assert.Equal(minimumHeight, box.Bounds.Height);
                Assert.Equal(minimumHeight, surface.Bounds.Height);
                Assert.Equal(buttonHeight, button.Bounds.Height);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompactMetricsKeepTextScaleAndExplicitDimensionsIndependent()
    {
        using var clock = new MotionTestClockScope();
        var badge = new Badge { Content = "2" };
        var snackbar = new Snackbar { Content = "Saved", Width = 280 };
        var tip = new PlainTooltip { Content = new Border { Width = 10, Height = 10 } };
        var load = new LoadingIndicator { IsIndeterminate = false, HorizontalAlignment = HorizontalAlignment.Left };
        var circle = new CircularProgressIndicator { HorizontalAlignment = HorizontalAlignment.Left };
        var wave = new CircularWavyProgressIndicator { HorizontalAlignment = HorizontalAlignment.Left };
        var line = new LinearProgressIndicator { HorizontalAlignment = HorizontalAlignment.Left };
        var path = new PathIcon { HorizontalAlignment = HorizontalAlignment.Left };
        var scope = new StackPanel { Children = { badge, snackbar, tip, load, circle, wave, line, path } };
        var preset = new MaterialResource();
        scope.Resources.MergedDictionaries.Add(preset);
        var window = DialogTests.Show(scope, height: 460);
        try
        {
            Assert.Equal(48, snackbar.Bounds.Height);
            Assert.Equal(24, path.Bounds.Height);
            Assert.Equal(16, badge.Bounds.Height);
            preset.Children.Add(new CompactDensityTokenSource());
            Flush(window);
            Assert.Equal(14, badge.Bounds.Height);
            Assert.Equal(36, snackbar.Bounds.Height);
            Assert.Equal(20, tip.Bounds.Height);
            Assert.Equal(new Size(32, 32), load.Bounds.Size);
            Assert.Equal(new Size(28, 28), circle.Bounds.Size);
            Assert.Equal(new Size(36, 36), wave.Bounds.Size);
            Assert.Equal(new Size(160, 3), line.Bounds.Size);
            Assert.Equal(new Size(18, 18), path.Bounds.Size);
            Assert.Equal(new CornerRadius(8), TokenScan.Resolve(scope, Sys.Shape.Medium));
            Assert.Equal(new CornerRadius(10, 10, 0, 0), TokenScan.Resolve(scope, Sys.Shape.LargeTop));
            Assert.Equal(new CornerRadius(1000), TokenScan.Resolve(scope, Sys.Shape.Full));
            path.Width = 26;
            scope.Resources[Sys.TypeScale.FontScale] = 1.5d;
            Flush(window);
            var style = Assert.IsType<TextStyle>(TokenScan.Resolve(scope, Sys.TypeScale.BodyLargeEmphasized.Style));
            Assert.Equal(19.5, style.FontSize);
            Assert.Equal(27, style.LineHeight);
            Assert.Equal(26, path.Bounds.Width);
            Assert.True(badge.Bounds.Height >= 21);
            preset.Children.Clear();
            Flush(window);
            Assert.Equal(24, path.Bounds.Height);
            Assert.Equal(26, path.Bounds.Width);
            Assert.Equal(24d, TokenScan.Resolve(scope, Sys.TypeScale.BodyLarge.Size));
            Assert.Equal(new Size(40, 40), circle.Bounds.Size);
        }
        finally { window.Close(); }
    }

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

            Assert.Equal(new Thickness(10, 3), field.Padding);
            Assert.Equal(38, Part<TextFieldLayout>(field).ContainerBounds.Height);
            Assert.Equal(38, combo.Bounds.Height);
            Assert.Equal(32, one.Bounds.Height);
            Assert.Equal(44, two.Bounds.Height);
            Assert.Equal(60, three.Bounds.Height);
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
    public void CompactButtonsAndMenuBarReduceTheSpaceReservedByTheParent()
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

            Assert.Equal(30, Part<MaterialSurface>(button, "PART_Container").Bounds.Height);
            Assert.Equal(30, Part<ButtonLayout>(toggle).ContainerMinHeight);
            Assert.Equal(new Thickness(10, 5), toggle.Padding);
            Assert.Equal(30, button.Bounds.Height);
            Assert.Equal(30, toggle.Bounds.Height);
            Assert.Equal(28, Part<MenuItemChrome>(menuItem).MinimumContainerHeight);
            Assert.Equal(28, menuItem.Bounds.Height);
            Assert.Equal(88, scope.DesiredSize.Height);

            MaterialInteractiveSize.SetMinimum(scope, 44);
            Flush(window);
            Assert.Equal(44, button.Bounds.Height);
            Assert.Equal(44, toggle.Bounds.Height);
            Assert.Equal(30, Part<MaterialSurface>(button, "PART_Container").Bounds.Height);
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

            Assert.Equal(standardHeight - 42, surface.Bounds.Height);
            Assert.Equal(new Thickness(14), Part<AlertDialogColumn>(surface).Margin);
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
