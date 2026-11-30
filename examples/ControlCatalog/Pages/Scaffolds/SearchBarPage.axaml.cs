using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;
using Material3Expressive.Components;

namespace ControlCatalog.Pages.Scaffolds;

public partial class SearchBarPage : UserControl
{
    private static readonly string[] PlaceNames = ["Ferry landing", "Harbor gate", "Station square", "Tide pools"];
    private readonly CatalogPageContext? _context;

    public SearchBarPage()
    {
        InitializeComponent();
        PlaceInput.EditingState.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TextFieldState.Text))
                FilterPlaces();
        };
        FilterPlaces();
        ShowMatchingNotes();
    }

    public SearchBarPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.search-bar",
            () => new ComponentSandboxWindow(_context.Environment, "Destination search", new SearchBarSandboxContent()),
            800, 660);

    private void FilterPlaces()
    {
        var query = PlaceInput.EditingState.Text;
        var matches = PlaceNames.Where(name => name.Contains(query, StringComparison.OrdinalIgnoreCase)).ToArray();
        Places.ItemsSource = matches;
        NoPlaces.IsVisible = matches.Length == 0;
    }

    private async void ChoosePlace(object? sender, RoutedEventArgs e)
    {
        if (sender is ListItem { Content: string name })
            PlaceInput.EditingState.SetTextAndPlaceCursorAtEnd(name);

        await PlaceSearch.State!.AnimateToCollapsedAsync().AllowInterruption();
    }

    private async void SubmitPlace(object? sender, RoutedEventArgs e) =>
        await PlaceSearch.State!.AnimateToCollapsedAsync().AllowInterruption();

    private void ExpandInline(object? sender, RoutedEventArgs e) => InlineSearch.IsExpanded = true;

    private void CollapseInline(object? sender, RoutedEventArgs e) => InlineSearch.IsExpanded = false;

    private void SubmitInline(object? sender, RoutedEventArgs e)
    {
        ShowMatchingNotes();
        InlineSearch.IsExpanded = false;
    }

    private void ShowMatchingNotes()
    {
        string[] notes = CurrentNotebookOnly.IsChecked == true
            ? ["Ferry timetable", "Studio hours"]
            : ["Ferry timetable", "Studio hours", "Trail map"];
        var query = InlineInput.EditingState.Text;
        var matches = notes.Where(note => note.Contains(query, StringComparison.OrdinalIgnoreCase));
        MatchingNotes.Text = string.Join(", ", matches.DefaultIfEmpty("No matching notes"));
    }
}
