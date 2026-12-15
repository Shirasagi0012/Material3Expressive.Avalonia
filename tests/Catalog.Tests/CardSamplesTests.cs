using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public sealed class CardSamplesTests
{
    [AvaloniaFact]
    public void CardsShareOneWeightRuleAndKeepClicksLocal()
    {
        var samples = new CardSamples();
        var window = new Window { Content = samples, Width = 900, Height = 800 };
        try
        {
            window.Show();
            window.UpdateLayout();
            var column = samples.FindControl<CardColumn>("IntrinsicColumn")!;
            Assert.Equal(4, column.Children.Count);
            Assert.All(column.Children.Skip(1), row => Assert.Equal(28, row.Bounds.Height));
            Assert.True(column.Children[1].Bounds.X < column.Children[2].Bounds.X);
            Assert.True(column.Children[2].Bounds.X < column.Children[3].Bounds.X);
            column.Children[1].Height = 36;
            window.UpdateLayout();
            Assert.All(column.Children.Skip(1), row => Assert.Equal(36, row.Bounds.Height));

            var boxes = samples.GetLogicalDescendants().OfType<CardColumnItem>().ToArray();
            Assert.Equal(2, boxes.Length);
            samples.FindControl<CheckBox>("CardColumnFill")!.IsChecked = false;
            window.UpdateLayout();
            Assert.All(boxes, box => Assert.False(box.Fill));

            var card = Assert.Single(samples.GetLogicalDescendants().OfType<ElevatedCard>(), card => card.IsClickable);
            card.RaiseEvent(new RoutedEventArgs(Card.ClickEvent));
            Assert.Equal("ElevatedCard clicked", samples.FindControl<TextBlock>("DemoCardStatus")!.Text);
        }
        finally { window.Close(); }
    }
}
