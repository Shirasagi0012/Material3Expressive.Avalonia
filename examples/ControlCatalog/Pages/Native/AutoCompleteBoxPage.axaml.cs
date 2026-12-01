using Avalonia.Controls;

namespace ControlCatalog.Pages.Native;

public partial class AutoCompleteBoxPage : UserControl
{
    public static IReadOnlyList<string> Destinations { get; } =
        ["Hsinchu", "Kaohsiung", "Keelung", "Taichung", "Tainan", "Tainan Station", "Taipei",
            "Taipei Main Station", "Taitung", "Taitung Station", "Taoyuan"];

    public AutoCompleteBoxPage()
    {
        InitializeComponent();
    }
}
