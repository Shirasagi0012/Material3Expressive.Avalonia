using Avalonia.Controls;

namespace ControlCatalog.Pages.Native;

public partial class PrimitivesPage : UserControl
{
    public PrimitivesPage()
    {
        InitializeComponent();
    }

    public static IReadOnlyList<Departure> Departures { get; } =
    [
        new("Riverside", "2"),
        new("Hillcrest", "4"),
        new("Oak Park", "1")
    ];
}

public sealed record Departure(string Destination, string Platform);
