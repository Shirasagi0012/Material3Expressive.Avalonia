using System;
using Avalonia.Controls;
using Material3Expressive.Components;

namespace Material3Expressive.Catalog;

public partial class TextSamples : StackPanel
{
    public TextSamples() => InitializeComponent();

    private void OnReadLink(object? sender, EventArgs e) => LinkAction.Text = "Collection is available from 9 am.";

    private void CaptionLayoutChanged(object? sender, MaterialTextLayoutEventArgs e) =>
        CaptionLayoutDetails.Text = $"Lines: {e.LineCount}   First baseline: {e.FirstBaseline:0.#} DIP   Last baseline: {e.LastBaseline:0.#} DIP";

    public static TextAutoSize CaptionPresetSizes { get; } = TextAutoSize.Custom(scope =>
    {
        foreach (var candidate in new[] { 28, 20 })
            if (!scope.PerformLayout(candidate).HasVisualOverflow) return candidate;
        return 14;
    });
}
