using Avalonia;
using Avalonia.Media;
using SkiaSharp;

namespace MaterialSkiaShadow;

/// <summary>The Compose Desktop point-light configuration in physical pixels.</summary>
public readonly record struct ComposeShadowLighting(
    float LightX,
    float LightY,
    float LightZ,
    float LightRadius,
    float AmbientAlpha,
    float SpotAlpha,
    PixelSize Viewport)
{
    public const float DefaultLightYDp = 0f;
    public const float DefaultLightZDp = 500f;
    public const float DefaultLightRadiusDp = 800f;
    public const float DefaultAmbientAlpha = 0.039f;
    public const float DefaultSpotAlpha = 0.19f;
    public const float ReferenceViewportDp = 450f;

    /// <summary>
    /// Reproduces Compose Desktop's <c>SkiaGraphicsContext.setLightingInfo</c> calculation.
    /// </summary>
    public static ComposeShadowLighting ForViewport(Size viewportDip, double renderScaling)
    {
        var scale = ComposeShadowContract.DeviceScale(renderScaling);
        if (!float.IsFinite(DefaultLightRadiusDp * scale))
            throw new ArgumentOutOfRangeException(nameof(renderScaling));

        var width = Pixels(viewportDip.Width);
        var height = Pixels(viewportDip.Height);
        int Pixels(double extent)
        {
            var pixels = Math.Round(extent * renderScaling);
            if (!(extent > 0 && pixels <= int.MaxValue))
                throw new ArgumentOutOfRangeException(nameof(viewportDip));
            return (int)pixels;
        }

        var zRatio = MathF.Min(width, height) / (ReferenceViewportDp * scale);
        var zWeightedAdjustment = (zRatio + 2f) / 3f;
        var lightZ = DefaultLightZDp * scale * zWeightedAdjustment;
        if (!float.IsFinite(lightZ))
            throw new ArgumentOutOfRangeException(nameof(viewportDip));

        return new ComposeShadowLighting(
            width / 2f,
            DefaultLightYDp * scale,
            lightZ,
            DefaultLightRadiusDp * scale,
            DefaultAmbientAlpha,
            DefaultSpotAlpha,
            new PixelSize(width, height));
    }
}

/// <summary>A flat occluder represented by a rounded rectangle or a supported path snapshot.</summary>
public readonly record struct ComposeShadowShape(Rect Bounds, CornerRadius Corners)
{
    // Managed snapshot preserves conics and contour direction without sharing native lifetimes
    // with a retained draw operation. Coordinates remain local DIP.
    internal PathSegment[]? PathData { get; private init; }
    internal SKPathFillType PathFillType { get; private init; }
    internal readonly record struct PathSegment(SKPathVerb Verb, SKPoint First, SKPoint Second, float Weight, SKPoint Third = default);

    /// <summary>Snapshots closed contours of lines, quadratics, cubics and conics in local DIP coordinates.</summary>
    public static ComposeShadowShape FromPath(SKPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var bounds = path.Bounds;
        var data = new List<PathSegment>();
        using var iterator = path.CreateRawIterator();
        Span<SKPoint> points = stackalloc SKPoint[4];
        SKPathVerb verb;
        while ((verb = iterator.Next(points)) != SKPathVerb.Done)
        {
            if (verb == SKPathVerb.Move && data.Count > 0 && data[^1].Verb != SKPathVerb.Close)
                throw new ArgumentException("Every shadow contour must be closed.", nameof(path));
            data.Add(verb switch
            {
                SKPathVerb.Move => new(verb, points[0], default, 0),
                SKPathVerb.Line => new(verb, points[1], default, 0),
                SKPathVerb.Quad => new(verb, points[1], points[2], 0),
                SKPathVerb.Conic => new(verb, points[1], points[2], iterator.ConicWeight()),
                SKPathVerb.Cubic => new(verb, points[1], points[2], 0, points[3]),
                SKPathVerb.Close => new(verb, default, default, 0),
                _ => throw new NotSupportedException($"Unsupported shadow path verb: {verb}.")
            });
        }
        if (data.Count == 0 || data[^1].Verb != SKPathVerb.Close)
            throw new ArgumentException("A shadow contour must be closed.", nameof(path));
        return new(new Rect(bounds.Left, bounds.Top, bounds.Width, bounds.Height), default)
        { PathData = data.ToArray(), PathFillType = path.FillType };
    }

    public static ComposeShadowShape Rectangle(Rect bounds) => new(bounds, default);

    public static ComposeShadowShape RoundedRectangle(Rect bounds, CornerRadius corners) =>
        new(bounds, corners);

    public static ComposeShadowShape Circle(Rect bounds)
    {
        if (Math.Abs(bounds.Width - bounds.Height) > 1e-6)
            throw new ArgumentException("A circular shadow shape must have equal width and height.", nameof(bounds));
        return new ComposeShadowShape(bounds, new CornerRadius(bounds.Width / 2));
    }
}

/// <summary>Material shadow inputs before conversion to device-space Skia parameters.</summary>
public readonly record struct ComposeShadowParameters(
    double Elevation,
    Color AmbientColor,
    Color SpotColor,
    double Opacity = 1,
    bool TransparentOccluder = false)
{
    public static ComposeShadowParameters Material(double elevation, Color shadowColor) =>
        new(elevation, shadowColor, shadowColor);
}

/// <summary>Fully resolved parameters sufficient to reproduce one shadow capture.</summary>
public readonly record struct ResolvedComposeShadowParameters(
    ComposeShadowShape Shape,
    ComposeShadowLighting Lighting,
    float ElevationPx,
    Color AmbientColor,
    Color SpotColor,
    float Opacity,
    bool TransparentOccluder,
    double RenderScaling);

/// <summary>Canonical Compose/Skiko shadow constants and parameter resolution.</summary>
public static class ComposeShadowContract
{
    public const string SkiaBehaviorVersion = "m150";

    internal static float DeviceScale(double renderScaling)
    {
        var scale = (float)renderScaling;
        // The recorded path is scaled to pixels and its canvas transform divided by the same float.
        if (!(scale > 0) || !float.IsFinite(scale) || !float.IsFinite(1f / scale))
            throw new ArgumentOutOfRangeException(nameof(renderScaling));
        return scale;
    }

    internal static float ResolveOpacity(double ownerOpacity, double inheritedOpacity)
    {
        if (!double.IsFinite(inheritedOpacity) || inheritedOpacity is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(inheritedOpacity));
        return (float)(ownerOpacity * inheritedOpacity);
    }

    public static ResolvedComposeShadowParameters Resolve(
        ComposeShadowShape shape,
        ComposeShadowParameters parameters,
        ComposeShadowLighting lighting,
        double renderScaling,
        double inheritedOpacity = 1)
    {
        var scale = DeviceScale(renderScaling);
        var bounds = shape.Bounds;
        var corners = shape.Corners;
        // Match CreatePath's conversion order. Finite DIP inputs can still overflow device floats.
        bool Coordinate(double value) => float.IsFinite((float)value * scale);
        bool Radius(double value) => float.IsFinite((float)(value * scale));
        if (bounds.Width <= 0 || bounds.Height <= 0 ||
            !Coordinate(bounds.Left) || !Coordinate(bounds.Top) || !Coordinate(bounds.Right) || !Coordinate(bounds.Bottom) ||
            !Radius(corners.TopLeft) || !Radius(corners.TopRight) || !Radius(corners.BottomLeft) || !Radius(corners.BottomRight))
            throw new ArgumentOutOfRangeException(nameof(shape));
        if (!float.IsFinite(lighting.LightX) || !float.IsFinite(lighting.LightY) ||
            !float.IsFinite(lighting.LightZ) || !float.IsFinite(lighting.LightRadius) ||
            !float.IsFinite(lighting.AmbientAlpha) || !float.IsFinite(lighting.SpotAlpha))
            throw new ArgumentOutOfRangeException(nameof(lighting));
        var elevationPx = (float)(parameters.Elevation * renderScaling);
        if (!float.IsFinite(elevationPx) || parameters.Elevation < 0)
            throw new ArgumentOutOfRangeException(nameof(parameters));
        if (!double.IsFinite(parameters.Opacity) || parameters.Opacity is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(parameters));

        var opacity = ResolveOpacity(parameters.Opacity, inheritedOpacity);
        return new ResolvedComposeShadowParameters(
            shape,
            lighting,
            elevationPx,
            parameters.AmbientColor,
            parameters.SpotColor,
            opacity,
            parameters.TransparentOccluder || parameters.Opacity < 1,
            renderScaling);
    }
}
