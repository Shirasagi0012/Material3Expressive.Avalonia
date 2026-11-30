using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Shared;

public partial class TextFieldPage : UserControl
{
    private TextFieldStateSnapshot? _savedSnapshot;

    public TextFieldPage()
    {
        InitializeComponent();

        NativeSectionHeading.Tag = new CatalogSectionAnchor("native-textbox", "Native TextBox");
        StateSectionHeading.Tag = new CatalogSectionAnchor("state-textfield", "StateTextField");

        SharedDraftEditor.LineLimits = TextFieldLineLimits.MultiLine(2, 4);
        SharedDraftPreview.LineLimits = TextFieldLineLimits.MultiLine(2, 4);
        SharedDraftPreview.EditingState = SharedDraftEditor.EditingState =
            new TextFieldState("Train itinerary: Saturday morning departure");

        BookingCodeField.LineLimits = TextFieldLineLimits.SingleLine;
        BookingCodeField.OutputTransformation = buffer =>
        {
            if (buffer.Length > 3)
                buffer.Insert(3, "-");
        };
        BookingCodeField.InputTransformation = TextFieldInputTransformation.MaxLength(6)
            .Then(new TextFieldInputTransformation(buffer =>
            {
                if (!buffer.ToString().All(char.IsAsciiLetterOrDigit))
                {
                    buffer.RevertAllChanges();
                    return;
                }

                buffer.Changes.ForEachChangeReversed(change =>
                {
                    var inserted = buffer.ToString()[change.Range.Start..change.Range.End];
                    buffer.Replace(change.Range.Start, change.Range.End, inserted.ToUpperInvariant());
                });
            }));

        BookingCodeField.TextChanged += (_, _) =>
        {
            var raw = BookingCodeField.EditingState.Text;
            BookingRawText.Text = string.IsNullOrEmpty(raw) ? "Raw value: (empty)" : $"Raw value: {raw}";
        };
    }

    private void OnClearIconSearch(object? sender, RoutedEventArgs e) => IconSearchBox.Clear();

    private void OnReplaceDraft(object? sender, RoutedEventArgs e) =>
        SharedDraftEditor.EditingState.SetTextAndSelectAll("Updated itinerary: Sunday afternoon return");

    private void OnSaveDraft(object? sender, RoutedEventArgs e)
    {
        _savedSnapshot = SharedDraftEditor.EditingState.Save();
        RestoreDraftButton.IsEnabled = true;
    }

    private void OnRestoreDraft(object? sender, RoutedEventArgs e)
    {
        if (_savedSnapshot is { } snapshot)
            SharedDraftPreview.EditingState = SharedDraftEditor.EditingState = TextFieldState.Restore(snapshot);
    }

    private void OnUndoDraft(object? sender, RoutedEventArgs e) => SharedDraftEditor.Undo();

    private void OnRedoDraft(object? sender, RoutedEventArgs e) => SharedDraftEditor.Redo();
}
