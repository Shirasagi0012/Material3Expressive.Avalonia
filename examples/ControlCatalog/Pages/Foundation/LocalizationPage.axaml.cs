using System.Globalization;
using Avalonia.Controls;

namespace ControlCatalog.Pages.Foundation;

public partial class LocalizationPage : UserControl
{
    public LocalizationPage()
    {
        InitializeComponent();
        RegionalDate.SelectedDate = new DateOnly(2026, 5, 12);
        RegionalTime.SelectedTime = new TimeOnly(14, 30);
        ApplyRegion();
        Region.SelectionChanged += (_, _) => ApplyRegion();
    }

    private void ApplyRegion()
    {
        if (Region.SelectedItem is ComboBoxItem { Tag: string languageTag })
            RegionalDate.Culture = CultureInfo.GetCultureInfo(languageTag);
    }
}
