using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class ComponentLayoutTokenTests
{
    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExpressiveMenu_LayoutTokensHonorCallerDefaults(bool checkable)
    {
        DropdownMenuItem item = checkable ? new CheckableDropdownMenuItem() : new SelectableDropdownMenuItem();
        item.Content = new Border { Width = 32, Height = 16 };
        var window = DialogTests.Show(item);
        try
        {
            Assert.Equal(new Thickness(12), item.Padding);
            Assert.Equal(8, item.LeadingSpacing);
            Assert.Equal(8, item.TrailingSpacing);
            item.Styles.Add(new Style(s => s.OfType(item.GetType())) { Setters = { new Setter(Button.PaddingProperty, new Thickness(3)) } });
            item.LeadingSpacing = 5;
            window.UpdateLayout();
            Assert.Equal(new Thickness(3), item.Padding); Assert.Equal(5, item.LeadingSpacing); Assert.Equal(8, item.TrailingSpacing);
            item.Styles.Clear(); item.ClearValue(DropdownMenuItem.LeadingSpacingProperty); window.UpdateLayout();
            Assert.Equal(new Thickness(12), item.Padding); Assert.Equal(8, item.LeadingSpacing);
            window.Resources[MaterialTokens.Comp.Menu.VerticalContentSpacing] = 14d;
            window.UpdateLayout(); Assert.Equal(14, item.LeadingSpacing); Assert.Equal(14, item.TrailingSpacing);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void Dialog_LayoutTokensUpdateAcrossOverlay()
    {
        using var clock = new MotionTestClockScope();
        var confirm = new Button { Content = new Border { Width = 32, Height = 16 } };
        var dialog = new AlertDialog { Title = "Title", Content = "Body", ConfirmButton = confirm,
            IsOpen = true, AnimateTransition = false };
        var window = DialogTests.Show(new Grid { Children = { dialog } });
        try
        {
            Control Part(string name) => window.GetVisualDescendants().OfType<Control>().Single(c => c.Name == name);
            var title = Part("PART_Title");
            var column = window.GetVisualDescendants().OfType<AlertDialogColumn>().Single();
            var body = Part("PART_Text");
            var normal = MaterialText.GetStyle(title)!;
            Assert.Equal(new Thickness(24), column.Margin);
            Assert.Equal(new Thickness(0, 0, 0, 24), body.Margin);
            Assert.Equal(40, confirm.GetVisualDescendants().OfType<MaterialSurface>().Single().Bounds.Height);

            var customTitle = normal with { FontSize = 22, LineHeight = 28 };
            dialog.Resources[MaterialTokens.Comp.Dialog.ContentPadding] = new Thickness(18);
            dialog.Resources[MaterialTokens.Comp.Dialog.HeadlineFont] = customTitle;
            dialog.Resources[MaterialTokens.Comp.Dialog.SupportingTextBottomSpacing] = 16d;
            window.UpdateLayout();
            Assert.Equal(new Thickness(18), column.Margin);
            Assert.Equal(new Thickness(0, 0, 0, 16), body.Margin);
            Assert.Equal(customTitle, MaterialText.GetStyle(title));

            dialog.Resources.Clear();
            window.UpdateLayout();
            Assert.Equal(new Thickness(24), column.Margin);
            Assert.Equal(new Thickness(0, 0, 0, 24), body.Margin);
            Assert.Equal(normal, MaterialText.GetStyle(title));
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitStyleAndTokenConfiguration_RemainEffective(bool toggle)
    {
        Button button = toggle ? new ToggleButton() : new Button();
        button.Content = new Border { Width = 32, Height = 16 };
        var window = DialogTests.Show(button);
        try
        {
            var surface = button.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.Equal(new Thickness(16, 10), button.Padding);
            Assert.Equal(40, surface.Bounds.Height);
            Assert.Equal(48, button.Bounds.Height);
            window.Resources[MaterialTokens.Comp.ButtonSmall.ContentPadding] = new Thickness(20, 6);
            window.Resources[MaterialTokens.Comp.ButtonSmall.ContainerHeight] = 44d;
            window.UpdateLayout();
            Assert.Equal(new Thickness(20, 6), button.Padding);
            Assert.Equal(44, surface.Bounds.Height);
            var style = new Style(selector => selector.OfType(button.GetType())) { Setters = { new Setter(Button.PaddingProperty, new Thickness(2, 3)) } };
            button.Styles.Add(style); window.UpdateLayout();
            Assert.Equal(new Thickness(2, 3), button.Padding);
            window.Resources.Clear(); window.UpdateLayout();
            Assert.Equal(new Thickness(2, 3), button.Padding);
            button.Styles.Remove(style); window.UpdateLayout();
            Assert.Equal(new Thickness(16, 10), button.Padding);
        }
        finally { window.Close(); }
    }
}
