using System;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using MaterialSymbols;

namespace Material3Expressive.Catalog;

public static class SearchDemoContent
{
    public static IDataTemplate LeadingIcon { get; } = new FuncDataTemplate<SearchBarValue>((value, nameScope) =>
    {
        if (value == SearchBarValue.Collapsed) return new MaterialSymbol { Symbol = MaterialSymbolCodepoint.Search };
        var back = new IconButton { Symbol = MaterialSymbolCodepoint.ArrowBack };
        AutomationProperties.SetName(back, "关闭搜索");
        ToolTip.SetTip(back, "关闭搜索");
        back.Click += (_, _) =>
        {
            if (back.FindAncestorOfType<SearchBarInputField>()?.State is { } state)
                _ = state.AnimateToCollapsedAsync();
        };
        return back;
    });

    internal static ClickableSurface Suggestion(string name, Action<string> select, string supportingText = "Material 3 组件")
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
