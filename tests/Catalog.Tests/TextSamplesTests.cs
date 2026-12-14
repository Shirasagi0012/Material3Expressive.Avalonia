using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Typography;
using Xunit;

namespace Catalog.Tests;

public sealed class TextSamplesTests
{
    [AvaloniaFact]
    public void A_caption_edit_updates_local_glyph_paint_and_all_three_fitting_policies()
    {
        var samples = new TextSamples();
        var window = new Window { Content = samples, Width = 380, Height = 760 };
        try
        {
            window.Show();
            var caption = samples.FindControl<TextBox>("CaptionDraft")!;
            var width = samples.FindControl<Slider>("CaptionWidth")!;
            var painted = samples.FindControl<MaterialTextBlock>("StyledCaption")!;
            var layouts = samples.GetLogicalDescendants().OfType<MaterialTextBlock>().Where(t => t.AutoSize is not null).ToArray();
            Assert.Equal(3, layouts.Length);
            var preset = Assert.Single(layouts, t => ReferenceEquals(t.AutoSize, TextSamples.CaptionPresetSizes));
            caption.Text = "Hi";
            width.Value = 300;
            window.UpdateLayout();
            Assert.Equal("Hi", painted.Text);
            var shadow = Assert.IsType<TextShadow>(MaterialText.GetShadow(painted));
            Assert.Equal(new Vector(1, 2), shadow.Offset);
            Assert.Equal(1.5, shadow.BlurRadius);
            Assert.Equal(TextDecorationLocation.Underline, Assert.Single(painted.TextDecorations!).Location);
            Assert.Equal(28, preset.FontSize);
            Assert.All(layouts, text =>
            {
                Assert.Equal("Hi", text.Text);
                Assert.Equal(300, text.Bounds.Width);
                Assert.Null(MaterialText.GetShadow(text));
            });
            caption.Text = "Collection for customers will be available tomorrow morning";
            width.Value = 80;
            window.UpdateLayout();
            Assert.Equal(caption.Text, painted.Text);
            Assert.Equal(14, preset.FontSize);
            Assert.All(layouts, text =>
            {
                Assert.Equal(caption.Text, text.Text);
                Assert.Equal(80, text.Bounds.Width);
            });
            Assert.Contains("baseline", samples.FindControl<TextBlock>("CaptionLayoutDetails")!.Text);
        }
        finally { window.Close(); }
    }
}
