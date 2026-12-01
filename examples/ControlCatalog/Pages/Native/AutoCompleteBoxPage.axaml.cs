using Avalonia.Controls;

namespace ControlCatalog.Pages.Native;

public partial class AutoCompleteBoxPage : UserControl
{
    public static IReadOnlyList<string> Destinations { get; } =
        ["Hsinchu", "Kaohsiung", "Keelung", "Taichung", "Tainan", "Taipei", "Taitung", "Taoyuan"];

    public AutoCompleteBoxPage()
    {
        InitializeComponent();
    }
}
