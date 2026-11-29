using Avalonia;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Tests;

public class WindowSizeClassTests
{
    [Theory]
    [InlineData(0, 0, WindowWidthSizeClass.Compact, WindowHeightSizeClass.Compact)]
    [InlineData(599.75, 479.75, WindowWidthSizeClass.Compact, WindowHeightSizeClass.Compact)]
    [InlineData(600, 480, WindowWidthSizeClass.Medium, WindowHeightSizeClass.Medium)]
    [InlineData(839.75, 899.75, WindowWidthSizeClass.Medium, WindowHeightSizeClass.Medium)]
    [InlineData(840, 900, WindowWidthSizeClass.Expanded, WindowHeightSizeClass.Expanded)]
    [InlineData(850, 300, WindowWidthSizeClass.Expanded, WindowHeightSizeClass.Compact)]
    public void BreakpointsAreInclusive(double width, double height, WindowWidthSizeClass w, WindowHeightSizeClass h)
        => Assert.Equal(new WindowSizeClass(w, h), WindowSizeClass.CalculateFromSize(new(width, height)));

    [Fact]
    public void EachAxisSkipsUnsupportedClassesAndFallsBackToItsSmallestSupportedClass()
    {
        var width = new HashSet<WindowWidthSizeClass> { WindowWidthSizeClass.Expanded, WindowWidthSizeClass.Compact };
        var height = new HashSet<WindowHeightSizeClass> { WindowHeightSizeClass.Medium, WindowHeightSizeClass.Expanded };
        Assert.Equal(new(WindowWidthSizeClass.Compact, WindowHeightSizeClass.Medium),
            WindowSizeClass.CalculateFromSize(new(740, 10), width, height));
        Assert.Equal(new(WindowWidthSizeClass.Expanded, WindowHeightSizeClass.Expanded),
            WindowSizeClass.CalculateFromSize(new(840, 900), width, height));
        Assert.Throws<ArgumentException>(() => WindowSizeClass.CalculateFromSize(new(20, 30), new HashSet<WindowWidthSizeClass>()));
        Assert.Throws<ArgumentException>(() => WindowSizeClass.CalculateFromSize(new(20, 30), null, new HashSet<WindowHeightSizeClass>()));
        Assert.Throws<ArgumentOutOfRangeException>(() => WindowSizeClass.CalculateFromSize(new(-1, 0)));
    }
}
