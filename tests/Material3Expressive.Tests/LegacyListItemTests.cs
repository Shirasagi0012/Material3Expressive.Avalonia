using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Foundation.Typography;
using Material3Expressive.Tokens;
using Xunit;

namespace Material3Expressive.Tests;

public class LegacyListItemTests
{
    [AvaloniaFact]
    public void SidePadding_RespectsLocalValuesAndBindingsAcrossDensityChanges()
    {
        var row = new LegacyListItem { Content = "Sync", LeadingContent = "A", TrailingContent = "B" };
        var density = new MaterialResource();
        row.Resources.MergedDictionaries.Add(density);
        var window = DialogTests.Show(row);
        try
        {
            var slots = row.GetTemplateDescendants().OfType<ContentPresenter>();
            var leading = slots.Single(p => p.Name == "PART_LeadingContent");
            var trailing = slots.Single(p => p.Name == "PART_TrailingContent");
            Assert.Equal(new Thickness(0, 0, 16, 0), leading.Padding);
            Assert.Equal(new Thickness(16, 0, 0, 0), trailing.Padding);
            var source = new Border { Padding = new Thickness(7, 0, 0, 0) };
            leading.Padding = new Thickness(9);
            using (trailing.Bind(ContentPresenter.PaddingProperty, source.GetObservable(Border.PaddingProperty)))
            {
                window.UpdateLayout();
                Assert.Equal(new Thickness(9), leading.Padding);
                Assert.Equal(source.Padding, trailing.Padding);
                density.Children.Add(new CompactDensityTokenSource());
                window.UpdateLayout();
                Assert.Equal(new Thickness(9), leading.Padding);
                Assert.Equal(source.Padding, trailing.Padding);
                source.Padding = new Thickness(11, 0, 0, 0);
                density.Children.Clear();
                window.UpdateLayout();
                Assert.Equal(new Thickness(9), leading.Padding);
                Assert.Equal(source.Padding, trailing.Padding);
            }
            leading.ClearValue(ContentPresenter.PaddingProperty);
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 0, 16, 0), leading.Padding);
            Assert.Equal(new Thickness(16, 0, 0, 0), trailing.Padding);
            density.Children.Add(new CompactDensityTokenSource());
            window.UpdateLayout();
            Assert.Equal(new Thickness(0, 0, 6, 0), leading.Padding);
            Assert.Equal(new Thickness(6, 0, 0, 0), trailing.Padding);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void CompactRowsUseTheirOwnSideGapsAndThreeLineInsets(bool rtl)
    {
        var leading = new Border { Width = 18, Height = 18 };
        var title = new TextBlock { Text = "Sync" };
        var row = new LegacyListItem
        {
            Width = 220, Content = title, LeadingContent = leading,
            FlowDirection = rtl ? FlowDirection.RightToLeft : FlowDirection.LeftToRight,
        };
        var density = new MaterialResource();
        row.Resources.MergedDictionaries.Add(density);
        var window = DialogTests.Show(row);
        try
        {
            // TextBlock counter-mirrors its glyphs. Measure from the logical start of the text.
            double TitleStart() => title.TranslatePoint(new Point(rtl ? title.Bounds.Width : 0, 0), row)!.Value.X;
            Assert.Equal(56, row.Bounds.Height);
            density.Children.Add(new CompactDensityTokenSource());
            window.UpdateLayout();
            Assert.Equal(32, row.Bounds.Height);
            Assert.Equal(32, TitleStart());
            Assert.Equal(13, title.FontSize);
            row.SupportingContent = "All folders";
            window.UpdateLayout();
            Assert.Equal(44, row.Bounds.Height);
            row.OverlineContent = "Account";
            window.UpdateLayout();
            Assert.Equal(60, row.Bounds.Height);
            Assert.Equal(6, leading.TranslatePoint(default, row)!.Value.Y);
            row.Resources[MaterialTokens.Sys.TypeScale.FontScale] = 1.25d;
            window.UpdateLayout();
            Assert.True(row.Bounds.Height > 60);
            row.Resources.Remove(MaterialTokens.Sys.TypeScale.FontScale);
            density.Children.Clear();
            window.UpdateLayout();
            Assert.Equal(88, row.Bounds.Height);
            Assert.Equal(12, leading.TranslatePoint(default, row)!.Value.Y);
            Assert.Equal(50, TitleStart());
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void FiveSlotsReclassifyWithActualBaselinesAndPreserveSideContent(bool rtl)
    {
        var row = new LegacyListItem { Width = 240, Content = new Border { Width = 52, Height = 20 } };
        if (rtl) row.FlowDirection = FlowDirection.RightToLeft;
        var leading = new Border { Width = 24, Height = 24 };
        var trailing = new Button { Width = 24, Height = 20, Content = "X" };
        row.LeadingContent = leading;
        row.TrailingContent = trailing;
        var window = DialogTests.Show(row);
        try
        {
            var body = (Control)row.Content;
            var bounds = body.TranslatePoint(default, row)!.Value;
            Assert.Equal(56, row.Bounds.Height);
            Assert.Equal(56, bounds.X);
            Assert.Equal(18, bounds.Y);
            var supporting = new Border { Width = 48, Height = 22 };
            row.SupportingContent = supporting;
            window.UpdateLayout();
            Assert.Equal(72, row.Bounds.Height);
            MaterialTextBaseline.SetFirst(supporting, 6);
            MaterialTextBaseline.SetLast(supporting, 18);
            window.UpdateLayout();
            Assert.Equal(88, row.Bounds.Height);
            Assert.Equal(12, leading.TranslatePoint(default, row)!.Value.Y);
            MaterialTextBaseline.SetLast(supporting, 6);
            window.UpdateLayout();
            Assert.Equal(72, row.Bounds.Height);
            row.OverlineContent = new Border { Width = 32, Height = 15 };
            window.UpdateLayout();
            Assert.Equal(88, row.Bounds.Height);
            Assert.Equal(27, body.TranslatePoint(default, row)!.Value.Y);
            row.Height = 130;
            row.OverlineContent = null;
            window.UpdateLayout();
            Assert.Equal(53, leading.TranslatePoint(default, row)!.Value.Y);
            Assert.True(trailing.Focusable);
            Assert.False(row.Focusable);
            var peer = ControlAutomationPeer.CreatePeerForElement(row)!;
            Assert.Equal(AutomationControlType.ListItem, peer.GetAutomationControlType());
            Assert.Null(peer.GetProvider<Avalonia.Automation.Provider.IInvokeProvider>());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RealSupportingTextWrapsAndUnwrapsAcrossWidthChanges()
    {
        var support = new TextBlock { Text = "First second third fourth fifth", TextWrapping = TextWrapping.Wrap };
        var row = new LegacyListItem { Width = 102, Content = "Title", SupportingContent = support };
        var window = DialogTests.Show(row);
        try
        {
            Assert.True(support.TextLayout.TextLines.Count > 1);
            Assert.True(row.Bounds.Height >= 88);
            row.Width = 400;
            window.UpdateLayout();
            Assert.Single(support.TextLayout.TextLines);
            Assert.Equal(72, row.Bounds.Height);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TemplatesTonalElevationAndShadowFollowTheLiveRow()
    {
        var row = new LegacyListItem { Width = 240, Content = "Heading", TonalElevation = 4, ShadowElevation = 2 };
        row.SupportingContentTemplate = new FuncDataTemplate<object>((_, _) => new Border { Width = 36, Height = 16 });
        var window = DialogTests.Show(row);
        try
        {
            var surface = row.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.True(surface.ApplyTonalElevation);
            Assert.Equal(4, surface.TonalElevation);
            Assert.Equal(2, surface.ShadowElevation);
            Assert.Equal(72, row.Bounds.Height);
            var leading = new Border { Width = 28, Height = 25 };
            row.LeadingContent = leading;
            var template = row.Template;
            row.Template = null; row.ApplyTemplate();
            row.Template = template; row.ApplyTemplate();
            row.ShadowElevation = 6;
            row.SupportingContentTemplate = null;
            window.UpdateLayout();
            var replacement = row.GetVisualDescendants().OfType<MaterialSurface>().Single();
            Assert.NotSame(surface, replacement);
            Assert.True(leading.IsAttachedToVisualTree());
            Assert.Equal(6, replacement.ShadowElevation);
            Assert.Equal(56, row.Bounds.Height);
        }
        finally { window.Close(); }
    }
}
