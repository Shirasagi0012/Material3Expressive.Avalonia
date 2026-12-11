using System.Globalization;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTranslationTests
{
    [Theory]
    [InlineData("zh-HK", "搜尋", "頁底面板", "導覽選單")]
    [InlineData("zh-Hant-HK", "Search", "Bottom Sheet", "導覽選單")]
    [InlineData("fr-CA", "Recherche", "Zone de contenu dans le bas de l'écran", "Menu de navigation")]
    [InlineData("fr-BE", "Rechercher", "Bottom sheet", "Menu de navigation")]
    [InlineData("id-ID", "Telusuri", "Sheet Bawah", "Menu navigasi")]
    [InlineData("he-IL", "חיפוש", "גיליון תחתון", "תפריט הניווט")]
    [InlineData("", "Search", "Bottom Sheet", "Navigation menu")]
    public void ComponentTablesKeepTheirLocaleSelection(string locale, string search, string sheet, string menu)
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(locale);
            Assert.Equal(search, SearchBarStrings.Get("SearchBarSearch"));
            Assert.Equal(sheet, BottomSheetStrings.Get("BottomSheetPaneTitle"));

            var overlays = new MaterialTranslations("Material3Expressive.Foundation.Overlays.OverlayStrings.json");
            Assert.Equal(menu, overlays.Get("NavigationMenu"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}
