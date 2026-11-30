using Avalonia.Controls;
using Avalonia.Interactivity;

namespace ControlCatalog.Pages.Scaffolds;

public partial class ScaffoldSandboxContent : UserControl
{
    public ScaffoldSandboxContent()
    {
        InitializeComponent();
    }

    private void SaveEntry(object? sender, RoutedEventArgs e)
    {
        var text = Entry.Text?.Trim();
        if (!string.IsNullOrEmpty(text))
            SavedEntries.Items.Insert(0, text);

        Notice.Content = string.IsNullOrEmpty(text) ? "Write an entry first" : "Entry saved";
        Notice.IsVisible = true;
    }

    private void NewEntry(object? sender, RoutedEventArgs e)
    {
        Entry.Clear();
        Entry.Focus();
        Notice.IsVisible = false;
    }

    private void DismissNotice(object? sender, RoutedEventArgs e) => Notice.IsVisible = false;
}
