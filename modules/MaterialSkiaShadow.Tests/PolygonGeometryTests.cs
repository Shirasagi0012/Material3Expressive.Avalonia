using MaterialSkiaShadow.Internal;
using SkiaSharp;
using Xunit;

namespace MaterialSkiaShadow.Tests;

public sealed class PolygonGeometryTests
{
    [Theory]
    [InlineData(1, -1, 0, 4, 0.25f, 0.25f)]
    [InlineData(1, 3, 0, -4, 0.25f, 0.75f)]
    [InlineData(4, 1, 0, -1, 1, 1)]
    [InlineData(2, 0, -4, 0, 0.5f, 0)]
    [InlineData(5, 0, -2, 0, 0.75f, 1)]
    [InlineData(-2, 0, 8, 0, 0, 0.25f)]
    [InlineData(3, 0, 0, 0, 0.75f, 0)]
    public void IntersectionPreservesBothSegmentParameters(
        float x, float y, float dx, float dy, float expectedFirst, float expectedSecond)
    {
        Assert.True(PolygonGeometry.TryIntersect(default, new(4, 0), new(x, y), new(dx, dy),
            out var intersection, out var first, out var second));

        Assert.Equal(expectedFirst, first);
        Assert.Equal(expectedSecond, second);
        Assert.Equal(new SKPoint(4 * expectedFirst, 0), intersection);
    }

    [Theory]
    [InlineData(0, 1, 4, 0)]
    [InlineData(5, 0, 1, 0)]
    [InlineData(5, 2, 0, -4)]
    [InlineData(2, -2, 0, 1)]
    [InlineData(-1, 0, 0, 0)]
    public void DisjointSegmentsLeaveAllOutputsAtZero(float x, float y, float dx, float dy)
    {
        Assert.False(PolygonGeometry.TryIntersect(default, new(4, 0), new(x, y), new(dx, dy),
            out var intersection, out var first, out var second));
        Assert.Equal(default, intersection);
        Assert.Equal(0, first);
        Assert.Equal(0, second);
    }

    [Fact]
    public void DegenerateSegmentCanRepresentAPointOnTheOtherSegment()
    {
        SKPoint point = new(2, 1);
        Assert.True(PolygonGeometry.TryIntersect(point, default, new(2, 0), new(0, 4),
            out var intersection, out var first, out var second));
        Assert.Equal(point, intersection);
        Assert.Equal(0, first);
        Assert.Equal(0.25f, second);
        Assert.True(PolygonGeometry.TryIntersect(point, default, point, default, out _, out _, out _));
        Assert.False(PolygonGeometry.TryIntersect(point, default, default, default, out _, out _, out _));
    }

    [Fact]
    public void EndpointEqualityUsesComponentsEvenWhenSquaredLengthUnderflows()
    {
        SKPoint tiny = new(float.Epsilon, 0);
        Assert.False(PolygonGeometry.EqualsWithinTolerance(default, tiny));
        Assert.True(PolygonGeometry.EqualsWithinTolerance(default, tiny, float.Epsilon));
        Assert.False(PolygonGeometry.TryIntersect(default, tiny, tiny, default, out _, out _, out _));
    }

    [Fact]
    public void SideAndWindingIncludeTheBoundaryInTheCollinearRange()
    {
        const float tolerance = 1f / (4096f * 4096f);
        SKPoint axis = new(1, 0);
        foreach (var direction in new[] { -1, 1 })
        {
            SKPoint boundary = new(0, direction * tolerance);
            SKPoint outside = new(0, direction * MathF.BitIncrement(tolerance));
            Assert.Equal(0, PolygonGeometry.ComputeSide(default, axis, boundary));
            Assert.Equal(0, PolygonGeometry.Winding([default, axis, boundary]));
            Assert.Equal(direction, PolygonGeometry.ComputeSide(default, axis, outside));
            Assert.Equal(direction, PolygonGeometry.Winding([default, axis, outside]));
        }
    }
}
