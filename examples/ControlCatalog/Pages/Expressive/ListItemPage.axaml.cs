using Avalonia.Controls;
using Avalonia.Interactivity;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Expressive;

public partial class ListItemPage : UserControl
{
    public ListItemPage()
    {
        InitializeComponent();
    }

    private void ToggleTicketPreview(object? sender, RoutedEventArgs e)
    {
        if (e.Source == sender)
            TicketPreview.IsVisible = !TicketPreview.IsVisible;
    }

    private void ChangeTicketStar(object? sender, IconCheckedChangeEventArgs e) =>
        TicketStar.IsChecked = e.Value;

    private void ChangeAlert(object? sender, ListItemCheckedChangeEventArgs e)
    {
        if (sender is SegmentedListItem row)
            row.IsChecked = e.Value;
    }

    private void ReadNote(object? sender, RoutedEventArgs e)
    {
        if (e.Source is ListItem row)
            NoteStatus.Text = row.Tag as string;
    }

    private void ToggleNoteSelectionMode(object? sender, EventArgs e)
    {
        if (sender is not ListItem pressed)
            return;

        var selecting = pressed.InteractionMode == ListItemInteractionMode.Click;
        foreach (var row in Notes.Children.OfType<ListItem>())
        {
            row.InteractionMode = selecting ? ListItemInteractionMode.MultipleSelection : ListItemInteractionMode.Click;
            row.LongClickLabel = selecting ? "Finish selecting notes" : "Select notes";
            row.IsChecked = selecting && row == pressed;
        }

        NoteStatus.Text = selecting ? "1 selected" : "Choose a note to read.";
    }

    private void ChangeNoteSelection(object? sender, ListItemCheckedChangeEventArgs e)
    {
        if (sender is ListItem row)
        {
            row.IsChecked = e.Value;
            NoteStatus.Text = $"{Notes.Children.OfType<ListItem>().Count(note => note.IsChecked)} selected";
        }
    }
}
