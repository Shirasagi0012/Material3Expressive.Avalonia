namespace Material3Expressive.Components;

public static class NavigationSuiteScaffoldDefaults
{
    // NavigationSuiteScaffold.kt reserves fixed heights, independent of the short bar's theme tokens.
    internal const double ShortNavigationBarHeight = 64;
    internal const double TallNavigationBarHeight = 80;

    internal static NavigationSuiteType SelectType(NavigationSuiteVariant variant, Avalonia.Controls.TopLevel window, WindowPosture? posture)
    {
        var info = WindowAdaptiveInfo.Calculate(window, posture);
        return variant == NavigationSuiteVariant.Classic ? CalculateFromAdaptiveInfo(info) : NavigationSuiteTypeFor(info);
    }

    public static NavigationSuiteType NavigationSuiteTypeFor(WindowAdaptiveInfo info) =>
        NavigationSuiteTypeFor(info.WindowSizeClass, info.WindowPosture.IsTabletop);

    public static NavigationSuiteType CalculateFromAdaptiveInfo(WindowAdaptiveInfo info) =>
        CalculateFromAdaptiveInfo(info.WindowSizeClass, info.WindowPosture.IsTabletop);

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
