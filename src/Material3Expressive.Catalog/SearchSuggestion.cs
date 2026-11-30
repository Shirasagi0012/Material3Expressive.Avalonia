using System;
using Avalonia.Automation;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using MaterialSymbols;

namespace Material3Expressive.Catalog;

internal static class SearchSuggestion
{
    internal static ClickableSurface Create(string name, Action<string> select, string supportingText = "Material 3 组件")
    {
        var item = new ListItem
        {
            Content = name,
            SupportingContent = supportingText,
            LeadingContent = new MaterialSymbol { Symbol = MaterialSymbolCodepoint.Star, Fill = 1 },
            ContainerColor = Colors.Transparent,
            IsHitTestVisible = false
        };
        // SampleSearchResults places clickable before fillMaxWidth and padding.
        var row = new ClickableSurface
        {
            Background = Brushes.Transparent,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Padding = new(16, 4),
            Content = item
        };
        AutomationProperties.SetName(row, name);
        row.Click += (_, _) => select(name);
        return row;
    }
}
