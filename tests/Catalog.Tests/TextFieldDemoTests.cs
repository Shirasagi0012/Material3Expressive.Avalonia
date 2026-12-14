using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.VisualTree;
using Avalonia.Headless.XUnit;
using Avalonia.Input.TextInput;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Catalog.Tests;

public class TextFieldDemoTests
{
    [AvaloniaFact]
    public void SharedPreviewRestoresTheStyledDraftAndDirectedSelection()
    {
        var window = Assert.IsType<TextFieldDemo>(DemoWindows.CreateMainWindow(["--text-fields"]));
        try
        {
            window.Show();
            window.UpdateLayout();
            var editor = window.FindControl<StateTextField>("StateEditor")!;
            var preview = window.FindControl<StateTextField>("StatePreview")!;
            Assert.True(editor.AcceptTextDrops);
            Assert.False(preview.AcceptTextDrops);
            var original = editor.EditingState;
            Click("Bold selection");
            Assert.Empty(original.TextStyles);
            Click("Center selection");
            Assert.Empty(original.ParagraphStyles);
            original.Edit(b => b.Selection = new(5, 0));
            Click("Bold selection");
            Click("Bold selection");
            Click("Center selection");
            Click("Center selection");
            Click("Save draft");
            Click("Replace draft and select all");
            Assert.Empty(preview.EditingState.TextStyles);
            Assert.Empty(preview.EditingState.ParagraphStyles);
            Click("Restore saved draft");
            Assert.NotSame(original, editor.EditingState);
            Assert.Same(editor.EditingState, preview.EditingState);
            Assert.Equal("Train itinerary", preview.Text);
            Assert.Equal(new TextSelection(5, 0), preview.EditingState.Selection);
            Assert.Equal(new TextFieldStyleRange(new() { FontWeight = FontWeight.Bold }, 0, 5),
                Assert.Single(preview.EditingState.TextStyles));
            Assert.Equal(new TextFieldParagraphRange(new() { Alignment = TextAlignment.Center }, 0, 5),
                Assert.Single(preview.EditingState.ParagraphStyles));
            window.UpdateLayout();
            foreach (var field in new[] { editor, preview })
            {
                var lines = field.FindDescendantOfType<TextPresenter>()!.TextLayout.TextLines;
                Assert.Equal([0, 5], lines.Select(line => line.FirstTextSourceIndex));
                Assert.True(lines[0].Start > lines[1].Start);
            }

            void Click(string label) => window.GetLogicalDescendants().OfType<Button>()
                .Single(b => Equals(b.Content, label)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        finally { window.Close(); }
    }
}
