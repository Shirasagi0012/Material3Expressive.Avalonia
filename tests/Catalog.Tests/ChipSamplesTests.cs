using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using MaterialSymbols;
using Xunit;

namespace Catalog.Tests;

public sealed class ChipSamplesTests
{
    [AvaloniaFact]
    public void Selection_defaults_track_initial_and_live_choices_without_sharing_controls()
    {
        var samples = new ChipSamples();
        var window = new Window { Content = samples, Width = 840, Height = 760 };
        try
        {
            window.Show();
            var all = samples.GetLogicalDescendants().OfType<FilterChip>().ToArray();
            var selected = all.Single(chip => Equals("Selected", chip.Content));
            var filter = all.Single(chip => Equals("Filter", chip.Content));
            var check = Assert.IsType<MaterialSymbol>(selected.LeadingIcon);
            Assert.Equal(MaterialSymbolCodepoint.Check, check.Symbol);
            Assert.Null(filter.LeadingIcon);
            filter.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            Assert.True(filter.IsSelected);
            Assert.Equal(check.Symbol, Assert.IsType<MaterialSymbol>(filter.LeadingIcon).Symbol);
            Assert.NotSame(check, filter.LeadingIcon);
            selected.IsSelected = false;
            window.UpdateLayout();
            Assert.Null(selected.LeadingIcon);
            Assert.NotNull(filter.LeadingIcon);
        }
        finally { window.Close(); }
    }

    [AvaloniaTheory]
    [InlineData("Space between", MaterialSymbolCodepoint.Person)]
    [InlineData("Physical order in RTL", MaterialSymbolCodepoint.Person)]
    [InlineData("Centered", MaterialSymbolCodepoint.Check)]
    public void Slot_examples_keep_their_explicit_icon_through_a_selection_cycle(string caption, MaterialSymbolCodepoint icon)
    {
        var samples = new ChipSamples();
        var window = new Window { Content = samples, Width = 840, Height = 760 };
        try
        {
            window.Show();
            var chip = samples.GetLogicalDescendants().OfType<SelectableChip>().Single(b => Equals(caption, b.Content));
            var original = Assert.IsType<MaterialSymbol>(chip.LeadingIcon);
            Assert.Equal(icon, original.Symbol);
            foreach (var selected in new[] { true, false })
            {
                chip.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
                Assert.Equal(selected, chip.IsSelected);
                Assert.Same(original, chip.LeadingIcon);
            }
        }
        finally { window.Close(); }
    }
}
