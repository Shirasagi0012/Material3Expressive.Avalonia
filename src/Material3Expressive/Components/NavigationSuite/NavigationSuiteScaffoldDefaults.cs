namespace Material3Expressive.Components;

public static class NavigationSuiteScaffoldDefaults
{
    internal static NavigationSuiteType SelectType(NavigationSuiteVariant variant, Avalonia.Controls.TopLevel window)
    {
        var size = WindowSizeClass.Calculate(window);
        return variant == NavigationSuiteVariant.Classic ? CalculateFromAdaptiveInfo(size) : NavigationSuiteTypeFor(size);
    }

    /// <summary>Expressive navigation selection. Compact width takes priority over tabletop posture.</summary>
    public static NavigationSuiteType NavigationSuiteTypeFor(WindowSizeClass window, bool isTabletop = false) =>
        window.WidthSizeClass == WindowWidthSizeClass.Compact ? NavigationSuiteType.ShortNavigationBarCompact :
        isTabletop || window.HeightSizeClass == WindowHeightSizeClass.Compact ? NavigationSuiteType.ShortNavigationBarMedium :
        NavigationSuiteType.WideNavigationRailCollapsed;

    /// <summary>Selection used by the traditional navigation suite overload.</summary>
    public static NavigationSuiteType CalculateFromAdaptiveInfo(WindowSizeClass window, bool isTabletop = false) =>
        isTabletop || window.HeightSizeClass == WindowHeightSizeClass.Compact || window.WidthSizeClass == WindowWidthSizeClass.Compact
            ? NavigationSuiteType.NavigationBar : NavigationSuiteType.NavigationRail;
}
