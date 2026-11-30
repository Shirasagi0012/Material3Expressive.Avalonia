using Avalonia.Controls;
using Avalonia.Interactivity;
using ControlCatalog.Models;

namespace ControlCatalog.Pages.Scaffolds;

public partial class AppBarPage : UserControl
{
    private readonly CatalogPageContext? _context;

    public AppBarPage()
    {
        InitializeComponent();
    }

    public AppBarPage(CatalogPageContext context) : this()
    {
        _context = context;
    }

    private void OpenSandbox(object? sender, RoutedEventArgs e) =>
        _context?.SandboxWindows.OpenOrActivate(
            "scaffold.app-bar",
            () => new ComponentSandboxWindow(_context.Environment, "Trail guide", new AppBarSandboxContent()),
            760, 600);

    private void PlayPlaylist(object? sender, RoutedEventArgs e) => Playback.Text = "Playing";

    private void PausePlaylist(object? sender, RoutedEventArgs e) => Playback.Text = "Paused";

    private void StopPlaylist(object? sender, RoutedEventArgs e) => Playback.Text = "Stopped";
}
