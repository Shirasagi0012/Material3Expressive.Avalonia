using Avalonia;
using Avalonia.Media;
using MaterialSkiaShadow;
using SkiaSharp;
using Xunit;

namespace MaterialSkiaShadow.Tests;

public sealed class ComposeShadowContractTests
{
    [Fact]
    public void PathSnapshotRetainsConicsAndSurvivesNativePathDisposal()
    {
        ComposeShadowShape shape;
        using (var builder = new SKPathBuilder())
        {
            builder.MoveTo(0, 0); builder.ConicTo(10, 0, 10, 10, .70710677f);
            builder.LineTo(0, 10); builder.Close();
            using var path = builder.Detach();
            shape = ComposeShadowShape.FromPath(path);
        }
        Assert.Equal(new Rect(0, 0, 10, 10), shape.Bounds);
        Assert.Equal(SKPathVerb.Conic, shape.PathData![1].Verb);
        Assert.Equal(.70710677f, shape.PathData[1].Weight);
        Assert.Equal(new SKPoint(10, 0), shape.PathData[1].First);
        Assert.Equal(new SKPoint(10, 10), shape.PathData[1].Second);
    }

    [Fact]
    public void MultipleContoursAreRetainedForWholePathBlurFallback()
    {
        using var builder = new SKPathBuilder { FillType = SKPathFillType.EvenOdd };
        builder.AddRect(new SKRect(0, 0, 20, 20));
        builder.AddRect(new SKRect(30, 0, 40, 10));
        using var path = builder.Detach();
        var shape = ComposeShadowShape.FromPath(path);
        Assert.Equal(2, shape.PathData!.Count(segment => segment.Verb == SKPathVerb.Move));
        Assert.Equal(SKPathFillType.EvenOdd, shape.PathFillType);
        Assert.Equal(new Rect(0, 0, 40, 20), shape.Bounds);
    }

    [Fact]
    public void OpenContoursFailAndCubicControlPointsAreRetained()
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, 0); builder.LineTo(10, 10);
        using var open = builder.Snapshot();
        Assert.Throws<ArgumentException>(() => ComposeShadowShape.FromPath(open));
        builder.CubicTo(10, 20, 0, 20, 0, 0); builder.Close();
        using var cubic = builder.Detach();
        var snapshot = ComposeShadowShape.FromPath(cubic);
        var segment = Assert.Single(snapshot.PathData!, part => part.Verb == SKPathVerb.Cubic);
        Assert.Equal(new SKPoint(10,20), segment.First);
        Assert.Equal(new SKPoint(0,20), segment.Second);
        Assert.Equal(new SKPoint(0,0), segment.Third);

        using var mixedBuilder = new SKPathBuilder();
        mixedBuilder.MoveTo(0, 0); mixedBuilder.LineTo(10, 10);
        mixedBuilder.AddRect(new SKRect(20, 0, 30, 10));
        using var mixed = mixedBuilder.Detach();
        Assert.Throws<ArgumentException>(() => ComposeShadowShape.FromPath(mixed));
    }

    private static readonly ComposeShadowShape Shape =
        ComposeShadowShape.RoundedRectangle(
            new Rect(new Size(96, 64)),
            new CornerRadius(20));

    private static readonly ComposeShadowLighting Lighting =
        ComposeShadowLighting.ForViewport(new Size(240, 180), 2);

    [Theory]
    [InlineData(double.NaN, 1)]
    [InlineData(double.PositiveInfinity, 1)]
    [InlineData(double.MaxValue, 2)]
    [InlineData(1, double.Epsilon)]
    [InlineData(1, double.MaxValue)]
    public void NonRepresentableViewportOrScaleFailsBeforeProducingLighting(double extent, double density)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => ComposeShadowLighting.ForViewport(new Size(extent, 80), density));
    }

    [Fact]
    public void ExtremeViewportCannotOverflowTheWeightedPointLight()
    {
        Assert.Throws<ArgumentOutOfRangeException>("viewportDip", () =>
            ComposeShadowLighting.ForViewport(new Size(1e46, 1e46), 1e-38));
    }

    [Fact]
    public void RecordedOperationsRetainOwnerOpacityPrecisionAndRejectInfiniteDamage()
    {
        var parameters = ComposeShadowParameters.Material(6, Colors.Black) with { Opacity = 0.3 };
        using var first = ComposeShadowRenderer.CreateOperation(Shape, parameters, Lighting, 2, Matrix.Identity);
        using var same = ComposeShadowRenderer.CreateOperation(Shape, parameters, Lighting, 2, Matrix.Identity);
        using var rounded = ComposeShadowRenderer.CreateOperation(Shape, parameters with { Opacity = 0.3f }, Lighting, 2, Matrix.Identity);
        Assert.True(first.Equals(same));
        Assert.False(first.Equals(rounded));
        Assert.Throws<ArgumentOutOfRangeException>("viewportToLocal", () =>
            ComposeShadowRenderer.CreateOperation(Shape, parameters, Lighting, 2, Matrix.CreateScale(double.MaxValue, 1)));
        Assert.Throws<ArgumentOutOfRangeException>("inheritedOpacity", () =>
            ComposeShadowContract.Resolve(Shape, parameters, Lighting, 2, double.NaN));
    }

    [Fact]
    public void NonFinitePathCannotBecomeARetainedShadow()
    {
        using var builder = new SKPathBuilder();
        builder.MoveTo(0, 0);
        builder.QuadTo(float.NaN, 20, 30, 40);
        builder.LineTo(0, 50);
        builder.Close();
        using var path = builder.Detach();
        Assert.Throws<ArgumentException>(() => ComposeShadowShape.FromPath(path));
    }

    [Fact]
    public void ShadowContractRejectsAnOverflowingDeviceElevation()
    {
        var parameters = ComposeShadowParameters.Material(float.MaxValue, Colors.Black);
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () =>
            ComposeShadowContract.Resolve(Shape, parameters, Lighting, 2));
    }

    [Fact]
    public void ShadowContractRejectsNonFiniteLightsAndGeometry()
    {
        var parameters = ComposeShadowParameters.Material(6, Colors.Black);
        foreach (var light in new[] { Lighting with { LightX = float.NaN }, Lighting with { SpotAlpha = float.PositiveInfinity },
                     Lighting with { LightZ = float.NaN }, Lighting with { LightRadius = float.NegativeInfinity } })
            Assert.Throws<ArgumentOutOfRangeException>("lighting", () =>
                ComposeShadowContract.Resolve(Shape, parameters, light, 2));
        foreach (var shape in new[] { Shape with { Bounds = new Rect(double.NaN, 0, 20, 20) },
                     Shape with { Bounds = new Rect(0, 0, float.MaxValue, 20) },
                     Shape with { Corners = new CornerRadius(0, 0, double.NaN, 0) } })
            Assert.Throws<ArgumentOutOfRangeException>("shape", () =>
                ComposeShadowContract.Resolve(shape, parameters, Lighting, 2));
    }

    [Fact]
    public void InvalidOpacityIsRejectedWhenComputingRetainedBounds()
    {
        var parameters = ComposeShadowParameters.Material(6, Colors.Black) with { Opacity = double.NaN };
        Assert.Throws<ArgumentOutOfRangeException>("parameters", () =>
            ComposeShadowRenderer.CreateOperation(Shape, parameters, Lighting, 2, Matrix.Identity));
    }

    [Fact]
    public void InheritedLayerOpacityDoesNotMakeAnOpaqueOccluderTransparent()
    {
        var resolved = ComposeShadowContract.Resolve(
            Shape,
            ComposeShadowParameters.Material(6, Colors.Black),
            Lighting,
            renderScaling: 2,
            inheritedOpacity: .5);

        Assert.Equal(.5f, resolved.Opacity);
        Assert.False(resolved.TransparentOccluder);
    }

    [Fact]
    public void ShadowOwnerOpacityMakesItsOccluderTransparent()
    {
        var resolved = ComposeShadowContract.Resolve(
            Shape,
            new ComposeShadowParameters(
                6,
                Colors.Black,
                Colors.Black,
                Opacity: .5),
            Lighting,
            renderScaling: 2);

        Assert.Equal(.5f, resolved.Opacity);
        Assert.True(resolved.TransparentOccluder);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1.5)]
    [InlineData(4)]
    public void DrawOperationBoundsCoverProjectedSpotsAtBothEndsWithoutFollowingTranslation(double density)
    {
        var shape = ComposeShadowShape.Rectangle(new Rect(3, 7, 100, 50));
        var light = ComposeShadowLighting.ForViewport(new Size(160, 1800), density);
        var parameters = ComposeShadowParameters.Material(6, Colors.Black);
        Rect Bounds(Matrix transform)
        {
            using var operation = ComposeShadowRenderer.CreateOperation(shape, parameters, light, density, transform);
            return operation.Bounds;
        }

        var normal = Bounds(Matrix.Identity);
        // The bottom-most spot shifts by ~28 DIP, with a further ~12 DIP penumbra.
        Assert.InRange(normal.Bottom - shape.Bounds.Bottom, 40, 60);
        Assert.InRange(shape.Bounds.Top - normal.Top, 40, 60);
        Assert.Equal(normal, Bounds(Matrix.CreateTranslation(9000, -3200)));
        Assert.Equal(normal, Bounds(Matrix.CreateScale(-1, 1)));

        var rotated = Bounds(new Matrix(0, 1, -1, 0, 0, 0));
        Assert.Equal(normal.Height - shape.Bounds.Height, rotated.Width - shape.Bounds.Width, 6);
        Assert.Equal(normal.Width - shape.Bounds.Width, rotated.Height - shape.Bounds.Height, 6);
        var scaled = Bounds(Matrix.CreateScale(1, 4));
        Assert.Equal(4 * (normal.Height - shape.Bounds.Height), scaled.Height - shape.Bounds.Height, 6);
        Assert.Equal(normal.Width, scaled.Width);
    }

    [Fact]
    public void DrawOperationBoundsUseLocalShadowSupportInsteadOfTheViewport()
    {
        var shape = ComposeShadowShape.RoundedRectangle(
            new Rect(0, 0, 320, 48),
            new CornerRadius(4));

        var lighting = ComposeShadowLighting.ForViewport(new Size(720, 640), 4);
        using var operation = ComposeShadowRenderer.CreateOperation(
            shape, ComposeShadowParameters.Material(6, Colors.Black), lighting, 4, Matrix.Identity);

        Assert.Equal(new Rect(-24, -24, 368, 96), operation.Bounds);

        var translated = ComposeShadowShape.Rectangle(new Rect(7.5, -3.25, 28, 10));
        using var shifted = ComposeShadowRenderer.CreateOperation(
            translated, ComposeShadowParameters.Material(1.5, Colors.Black), lighting, 4, Matrix.Identity);
        Assert.Equal(new Rect(1.5, -9.25, 40, 22), shifted.Bounds);
    }
}
