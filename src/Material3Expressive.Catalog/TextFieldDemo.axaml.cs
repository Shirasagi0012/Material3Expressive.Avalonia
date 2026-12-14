using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;

namespace Material3Expressive.Catalog;

public partial class TextFieldDemo : Window
{
    private readonly MaterialInteractionSource _fieldInteractions = new();
    private MaterialInteractionEvent.Focus? _previewFocus;
    public TextFieldDemo()
    {
        InitializeComponent();
        StateEditor.LineLimits = StatePreview.LineLimits = TextFieldLineLimits.MultiLine(2, 4);
        BookingCode.LineLimits = TextFieldLineLimits.SingleLine;
        var bookingSuffix = new TextFieldSpanStyle { FontWeight = FontWeight.Bold };
        BookingCode.OutputTransformation = buffer =>
        {
            if (buffer.Length <= 3) return;
            buffer.Insert(3, "-");
            buffer.AddStyle(bookingSuffix, 4, buffer.Length);
        };
        BookingCode.InputTransformation = TextFieldInputTransformation.MaxLength(6)
            .Then(new TextFieldInputTransformation(buffer =>
            {
                if (!buffer.ToString().All(char.IsAsciiLetterOrDigit)) { buffer.RevertAllChanges(); return; }
                buffer.Changes.ForEachChangeReversed(change =>
                {
                    var inserted = buffer.ToString()[change.Range.Start..change.Range.End];
                    buffer.Replace(change.Range.Start, change.Range.End, inserted.ToUpperInvariant());
                });
            }));
        StatePreview.EditingState = StateEditor.EditingState = new TextFieldState("Train itinerary");
        MaterialTextField.SetKeyboardActionHandler(SearchInput, (_, _) =>
            SearchStatus.Text = string.IsNullOrWhiteSpace(SearchInput.Text) ? "Enter a search term." : $"Search submitted: {SearchInput.Text}");
        MaterialTextField.SetInteractionSource(InteractionInput, _fieldInteractions);
        FilledPreview.InteractionSource = OutlinePreview.InteractionSource = LinePreview.InteractionSource = _fieldInteractions;
        _fieldInteractions.Interaction += interaction => InteractionStatus.Text = interaction.GetType().Name;
    }

    private TextFieldStateSnapshot? _savedDraft;
    private void BoldDraft(object? sender, RoutedEventArgs e)
    {
        StateEditor.EditingState.Edit(buffer =>
        {
            if (!buffer.HasSelection) return;
            var selection = buffer.Selection;
            var start = System.Math.Min(selection.Start, selection.End);
            var end = System.Math.Max(selection.Start, selection.End);
            if (buffer.GetSpanStyles(selection).Any(span =>
                span.Style.FontWeight == FontWeight.Bold && span.Range.Start <= start && span.Range.End >= end)) return;
            buffer.AddStyle(new() { FontWeight = FontWeight.Bold }, start, end);
        });
    }
    private void CenterDraft(object? sender, RoutedEventArgs e)
    {
        StateEditor.EditingState.Edit(buffer =>
        {
            if (!buffer.HasSelection) return;
            var selection = buffer.Selection;
            var start = System.Math.Min(selection.Start, selection.End);
            var end = System.Math.Max(selection.Start, selection.End);
            if (buffer.GetParagraphStyles(selection).Any(p => p.Range.Start == start && p.Range.End == end &&
                p.Style.Alignment == TextAlignment.Center)) return;
            buffer.AddParagraphStyle(new() { Alignment = TextAlignment.Center }, start, end);
        });
    }
    private void SaveDraft(object? sender, RoutedEventArgs e)
    {
        _savedDraft = StateEditor.EditingState.Save();
        RestoreDraftButton.IsEnabled = true;
    }
    private void RestoreDraft(object? sender, RoutedEventArgs e)
    {
        if (_savedDraft is { } saved) StatePreview.EditingState = StateEditor.EditingState = TextFieldState.Restore(saved);
    }
    private void UndoDraft(object? sender, RoutedEventArgs e) => StateEditor.Undo();
    private void RedoDraft(object? sender, RoutedEventArgs e) => StateEditor.Redo();
    private void ReplaceDraft(object? sender, RoutedEventArgs e) => StateEditor.EditingState.SetTextAndSelectAll("Updated itinerary");
    private void ClearSearch(object? sender, RoutedEventArgs e) => SearchInput.Clear();
    private void TogglePreviewFocus(object? sender, RoutedEventArgs e)
    {
        if (_previewFocus is { } focus)
        {
            _previewFocus = null;
            _fieldInteractions.Emit(new MaterialInteractionEvent.Unfocus(focus));
        }
        else _fieldInteractions.Emit(_previewFocus = new MaterialInteractionEvent.Focus());
    }
    private void ToggleTheme(object? sender, RoutedEventArgs e) =>
        RequestedThemeVariant = ActualThemeVariant == ThemeVariant.Dark ? ThemeVariant.Light : ThemeVariant.Dark;
    private void ToggleDirection(object? sender, RoutedEventArgs e) =>
        FlowDirection = FlowDirection == FlowDirection.LeftToRight ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
}
