using System.Globalization;
using System.Text;
using System.Text.Json;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Headless.XUnit;
using Material3Expressive.Components;
using Material3Expressive.Foundation;
using Xunit;

namespace Material3Expressive.Tests;

public class MaterialTranslationTests
{
    [Fact]
    public void EveryLocalLabelTableHasCompleteKeysAndWorkingPlaceholders()
    {
        var assembly = typeof(MaterialTranslations).Assembly;
        var tables = assembly.GetManifestResourceNames()
            .Where(name => name.EndsWith("Automation.json", StringComparison.Ordinal)).ToArray();
        Assert.NotEmpty(tables);
        foreach (var name in tables)
        {
            using var stream = assembly.GetManifestResourceStream(name)!;
            var data = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!;
            var english = data["en"];
            Assert.NotEmpty(english);
            foreach (var (locale, entries) in data)
            {
                Assert.Equal(english.Keys.Order(), entries.Keys.Order());
                foreach (var (key, value) in entries)
                {
                    Assert.False(string.IsNullOrWhiteSpace(value), $"{name} / {locale} / {key}");
                    Assert.Equal(CompositeFormat.Parse(english[key]).MinimumArgumentCount,
                        CompositeFormat.Parse(value).MinimumArgumentCount);
                }
            }
        }
    }

    [AvaloniaFact]
    public void ExistingSearchAndSheetPeersFollowTheUiLocaleAndKeepOverrides()
    {
        var previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            var field = new SearchBarInputField();
            var sheet = new BottomSheet();
            var searchPeer = ControlAutomationPeer.CreatePeerForElement(field)!;
            var sheetPeer = ControlAutomationPeer.CreatePeerForElement(sheet)!;
            Assert.Equal("Search", searchPeer.GetName());
            Assert.Equal("Bottom Sheet", sheetPeer.GetName());
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("zh-Hant-HK");
            Assert.Equal("搜尋", searchPeer.GetName());
            Assert.Equal("頁底面板", sheetPeer.GetName());
            AutomationProperties.SetName(field, "Custom search");
            AutomationProperties.SetName(sheet, "Custom options");
            Assert.Equal("Custom search", searchPeer.GetName());
            Assert.Equal("Custom options", sheetPeer.GetName());
        }
        finally { CultureInfo.CurrentUICulture = previous; }
    }

    [Theory]
    [InlineData("as-IN", "প্ৰাথমিক পে’ন")]
    [InlineData("id-ID", "Panel utama")]
    [InlineData("is-IS", "Fyrsti gluggi")]
    public void EscapedKotlinLanguageNamesAreIncludedInTheAdaptiveTable(string tag, string expected) =>
        Assert.Equal(expected, ThreePaneScaffold.Strings.Get("PaneTitlePrimary", CultureInfo.GetCultureInfo(tag)));

    [Fact]
    public void UnnumberedLithuanianMinutesAnnounceTheValue() =>
        Assert.Equal("45 min.", DateTimeStrings.Get("TimePickerMinuteSuffix", CultureInfo.GetCultureInfo("lt-LT"), 45));

    [Theory]
    [InlineData("zh-HK", "搜尋", "頁底面板", "導覽選單")]
    // Core Strings.skiko.kt uses locale.language + locale.region, even with a script.
    [InlineData("zh-Hant-HK", "搜尋", "頁底面板", "導覽選單")]
    [InlineData("zh-Hans-CN", "搜索", "底部动作条", "导航菜单")]
    [InlineData("zh-Hant-MO", "Search", "Bottom Sheet", "Navigation menu")]
    [InlineData("fr-CA", "Recherche", "Zone de contenu dans le bas de l'écran", "Menu de navigation")]
    [InlineData("fr-BE", "Rechercher", "Bottom sheet", "Menu de navigation")]
    [InlineData("id-ID", "Telusuri", "Sheet Bawah", "Menu navigasi")]
    [InlineData("he-IL", "חיפוש", "גיליון תחתון", "תפריט הניווט")]
    [InlineData("", "Search", "Bottom Sheet", "Navigation menu")]
    public void ComponentTablesUseTheCoreLanguageAndRegionChain(string locale, string search, string sheet, string menu)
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
