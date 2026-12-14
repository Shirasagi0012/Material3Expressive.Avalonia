using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.VisualTree;
using MaterialSkiaShadow.Internal;
using SkiaSharp;

namespace MaterialSkiaShadow;

/// <summary>Draws Compose-compatible elevation shadows through Avalonia's Skia backend.</summary>
public static class ComposeShadowRenderer
{
    /// <summary>
    /// While an attached visual draws a retained shadow, invalidate it when the viewport
    /// light or the mapping of device-space blur to local bounds changes. Detaching
    /// releases the subscription. Dispose earlier if the visual stops drawing shadows.
    /// Returns null without a TopLevel. Observe again after reattachment.
    /// </summary>
    public static IDisposable? ObserveViewport(Visual owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return TopLevel.GetTopLevel(owner) is { } root ? new ShadowViewport(owner, root) : null;
    }

    /// <summary>
    /// Adds a shadow custom draw operation at the current drawing-context transform.
    /// Call this immediately before drawing the occluder fill.
    /// </summary>
    public static void Draw(
        DrawingContext context,
        Visual owner,
        ComposeShadowShape shape,
        ComposeShadowParameters parameters)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(owner);
        if (parameters.Elevation <= 0 || shape.Bounds.Width <= 0 || shape.Bounds.Height <= 0)
            return;

        var topLevel = TopLevel.GetTopLevel(owner)
            ?? throw new InvalidOperationException("A Compose shadow can only be drawn by a visual attached to a TopLevel.");
        var viewport = topLevel.ClientSize;
        if (viewport.Width <= 0 || viewport.Height <= 0)
            return;
        var lighting = ComposeShadowLighting.ForViewport(viewport, topLevel.RenderScaling);

        var bounds = GetOperationBounds(shape, parameters, lighting, topLevel.RenderScaling,
            topLevel.TransformToVisual(owner) ?? Matrix.Identity);
        context.Custom(new ShadowDrawOperation(shape, parameters, lighting, topLevel.RenderScaling, bounds));
    }

    // The device-space spot can move with the owner without re-recording the draw.
    // Bound the displacement at both viewport edges, without including the position of
    // the viewport itself in the local dirty rectangle.
    internal static Rect GetOperationBounds(
        ComposeShadowShape shape,
        ComposeShadowParameters parameters,
        ComposeShadowLighting lighting,
        double renderScaling,
        Matrix viewportToLocal)
    {
        var elevation = (float)(parameters.Elevation * renderScaling);
        var spot = ShadowMetrics.GetSpotParameters(elevation, lighting.LightX, lighting.LightY,
            lighting.LightZ, lighting.LightRadius);
        var extentX = Math.Max(-spot.Translation.X, (spot.Scale - 1) * lighting.Viewport.Width + spot.Translation.X);
        var extentY = Math.Max(-spot.Translation.Y, (spot.Scale - 1) * lighting.Viewport.Height + spot.Translation.Y);

        // A path may take the mask-filter fallback at replay. Allow its three-sigma
        // footprint as well as the mesh radius. Keep the original local padding floor.
        var blur = Math.Ceiling(3 * SKMaskFilter.ConvertRadiusToSigma(spot.Radius));
        var x = (extentX + blur) / renderScaling;
        var y = (extentY + blur) / renderScaling;
        var floor = parameters.Elevation * 4;
        var horizontal = Math.Abs(viewportToLocal.M11) * x + Math.Abs(viewportToLocal.M21) * y;
        var vertical = Math.Abs(viewportToLocal.M12) * x + Math.Abs(viewportToLocal.M22) * y;
        return shape.Bounds.Inflate(new Thickness(Math.Max(floor, horizontal), Math.Max(floor, vertical)));
    }

    private sealed class ShadowDrawOperation : ICustomDrawOperation
    {
        private static readonly SKRuntimeEffect s_rasterGaussianEffect = CreateRasterGaussianEffect();
        private static readonly SKRuntimeEffect s_ganeshGaussianEffect = CreateGaneshGaussianEffect();

        private readonly ComposeShadowShape _shape;
        private readonly ComposeShadowParameters _parameters;
        private readonly ComposeShadowLighting _lighting;
        private readonly double _renderScaling;

        public ShadowDrawOperation(
            ComposeShadowShape shape,
            ComposeShadowParameters parameters,
            ComposeShadowLighting lighting,
            double renderScaling,
            Rect bounds)
        {
            Bounds = bounds;
            _shape = shape;
            _parameters = parameters;
            _lighting = lighting;
            _renderScaling = renderScaling;
        }

        public Rect Bounds { get; }

        public bool HitTest(Point point) => false;

        public bool Equals(ICustomDrawOperation? other) =>
            other is ShadowDrawOperation operation &&
            Bounds == operation.Bounds &&
            _shape == operation._shape &&
            _parameters == operation._parameters &&
            _lighting == operation._lighting &&
            _renderScaling.Equals(operation._renderScaling);

        public void Render(ImmediateDrawingContext context)
        {
            var leaseFeature = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()
                ?? throw new NotSupportedException("MaterialSkiaShadow requires the Avalonia.Skia rendering backend.");

            using var lease = leaseFeature.Lease();
            var resolved = ComposeShadowContract.Resolve(
                _shape,
                _parameters,
                _lighting,
                _renderScaling,
                lease.CurrentOpacity);
            if (resolved.ElevationPx <= 0 || resolved.Opacity <= 0)
                return;

            var canvas = lease.SkCanvas;
            var gaussianEffect = lease.GrContext is null
                ? s_rasterGaussianEffect
                : s_ganeshGaussianEffect;
            var localToDevice = canvas.TotalMatrix;
            if (localToDevice.Persp0 != 0 || localToDevice.Persp1 != 0 || localToDevice.Persp2 != 1)
                throw new NotSupportedException("Perspective transforms are outside MaterialSkiaShadow's first-stage contract.");
            // DrawShadow converts the device light through the inverse CTM before dispatch.
            // A singular CTM therefore produces no shadow on either native rendering path.
            if (!localToDevice.TryInvert(out var deviceToLocal))
                return;

            using var path = CreatePath(_shape, (float)_renderScaling);
            // Core records outlines in physical pixels. Retain the owner transform while
            // removing only density from the path CTM, including for nested transforms.
            localToDevice = SKMatrix.Concat(localToDevice,
                SKMatrix.CreateScale(1f / (float)_renderScaling, 1f / (float)_renderScaling));
            if (!localToDevice.TryInvert(out deviceToLocal)) return;
            // Preserve DrawShadow's device -> local -> device float rounding.
            var lightPosition = localToDevice.MapPoint(deviceToLocal.MapPoint(
                new SKPoint(_lighting.LightX, _lighting.LightY)));
            var ambientColor = MultiplyAlpha(
                resolved.AmbientColor,
                _lighting.AmbientAlpha * resolved.Opacity);
            var spotColor = MultiplyAlpha(
                resolved.SpotColor,
                _lighting.SpotAlpha * resolved.Opacity);
            if (lease.GrContext is not null && AnalyticShadowRenderer.TryDraw(
                    canvas, path, localToDevice, resolved.ElevationPx, lightPosition,
                    _lighting.LightZ, _lighting.LightRadius, resolved.TransparentOccluder,
                    ambientColor, spotColor))
                return;

            // SkShadowTessellator rejects a second Move verb and DrawShadow uses its
            // existing blur fallback for the whole path, not one shadow per contour.
            var multipleContours = _shape.PathData?.Count(segment => segment.Verb == SKPathVerb.Move) > 1;
            var ambient = multipleContours ? null : ConvexShadowTessellator.MakeAmbient(
                path,
                localToDevice,
                resolved.ElevationPx,
                resolved.TransparentOccluder);
            var spot = multipleContours ? null : ConvexShadowTessellator.MakeSpot(
                path,
                localToDevice,
                resolved.ElevationPx,
                lightPosition,
                _lighting.LightZ,
                _lighting.LightRadius,
                resolved.TransparentOccluder);

            var saveCount = canvas.Save();
            try
            {
                canvas.SetMatrix(SKMatrix.Identity);
                if (ambient is null)
                    DrawAmbientBlurFallback(canvas, path, localToDevice, resolved.ElevationPx, ambientColor);
                else
                    DrawMesh(canvas, ambient, ambientColor, gaussianEffect);

                if (spot is null)
                {
                    DrawSpotBlurFallback(
                        canvas,
                        path,
                        localToDevice,
                        resolved.ElevationPx,
                        lightPosition,
                        _lighting.LightZ,
                        _lighting.LightRadius,
                        spotColor);
                }
                else
                {
                    DrawMesh(canvas, spot, spotColor, gaussianEffect);
                }
            }
            finally
            {
                canvas.RestoreToCount(saveCount);
            }
        }

        public void Dispose()
        {
        }

        private static void DrawMesh(
            SKCanvas canvas,
            ShadowMesh mesh,
            SKColor color,
            SKRuntimeEffect gaussianEffect)
        {
            if (mesh.IsEmpty || color.Alpha == 0)
                return;

            using var vertices = mesh.ToVertices();
            using var uniforms = new SKRuntimeEffectUniforms(gaussianEffect);
            using var gaussian = gaussianEffect.ToColorFilter(uniforms);
            using var modulate = SKColorFilter.CreateBlendMode(color, SKBlendMode.Modulate);
            using var composed = SKColorFilter.CreateCompose(modulate, gaussian);
            using var paint = new SKPaint { ColorFilter = composed };
            canvas.DrawVertices(vertices, SKBlendMode.Dst, paint);
        }

        private static void DrawAmbientBlurFallback(
            SKCanvas canvas,
            SKPath path,
            SKMatrix localToDevice,
            float elevationPx,
            SKColor color)
        {
            if (color.Alpha == 0)
                return;

            var outset = ShadowMetrics.AmbientBlurRadius(elevationPx);
            var reciprocalAlpha = ShadowMetrics.AmbientReciprocalAlpha(elevationPx);
            var blurRadius = 0.5f * outset * reciprocalAlpha;
            var strokeWidth = 0.5f * (outset - blurRadius);

            using var devicePath = new SKPath();
            path.Transform(localToDevice, devicePath);
            using var maskFilter = SKMaskFilter.CreateBlur(
                SKBlurStyle.Normal,
                SKMaskFilter.ConvertRadiusToSigma(blurRadius),
                respectCTM: false);
            using var paint = new SKPaint
            {
                Color = color,
                Style = SKPaintStyle.StrokeAndFill,
                StrokeWidth = strokeWidth,
                MaskFilter = maskFilter
            };
            canvas.DrawPath(devicePath, paint);
        }

        private static void DrawSpotBlurFallback(
            SKCanvas canvas,
            SKPath path,
            SKMatrix localToDevice,
            float elevationPx,
            SKPoint lightPosition,
            float lightZ,
            float lightRadius,
            SKColor color)
        {
            if (color.Alpha == 0)
                return;

            var spot = ShadowMetrics.GetSpotParameters(
                elevationPx,
                lightPosition.X,
                lightPosition.Y,
                lightZ,
                lightRadius);
            using var devicePath = new SKPath();
            path.Transform(localToDevice, devicePath);
            using var shadowPath = new SKPath();
            devicePath.Transform(
                new SKMatrix(
                    spot.Scale, 0, spot.Translation.X,
                    0, spot.Scale, spot.Translation.Y,
                    0, 0, 1),
                shadowPath);
            using var maskFilter = SKMaskFilter.CreateBlur(
                SKBlurStyle.Normal,
                SKMaskFilter.ConvertRadiusToSigma(spot.Radius),
                respectCTM: false);
            using var paint = new SKPaint
            {
                Color = color,
                MaskFilter = maskFilter
            };
            canvas.DrawPath(shadowPath, paint);
        }

        private static SKPath CreatePath(ComposeShadowShape shape, float density)
        {
            if (shape.PathData is { } data)
            {
                using var path = new SKPathBuilder { FillType = shape.PathFillType };
                foreach (var segment in data)
                {
                    var first = new SKPoint(segment.First.X * density, segment.First.Y * density);
                    var second = new SKPoint(segment.Second.X * density, segment.Second.Y * density);
                    switch (segment.Verb)
                    {
                        case SKPathVerb.Move: path.MoveTo(first); break;
                        case SKPathVerb.Line: path.LineTo(first); break;
                        case SKPathVerb.Quad: path.QuadTo(first, second); break;
                        case SKPathVerb.Conic: path.ConicTo(first, second, segment.Weight); break;
                        case SKPathVerb.Cubic: path.CubicTo(first, second, new SKPoint(segment.Third.X * density, segment.Third.Y * density)); break;
                        case SKPathVerb.Close: path.Close(); break;
                    }
                }
                return path.Detach();
            }
            var bounds = shape.Bounds;
            var rect = new SKRect(
                (float)bounds.Left * density,
                (float)bounds.Top * density,
                (float)bounds.Right * density,
                (float)bounds.Bottom * density);
            using var builder = new SKPathBuilder();
            if (shape.Corners == default)
            {
                builder.AddRect(rect);
            }
            else
            {
                using var rounded = new SKRoundRect();
                Span<SKPoint> radii =
                [
                    Radius(shape.Corners.TopLeft * density),
                    Radius(shape.Corners.TopRight * density),
                    Radius(shape.Corners.BottomRight * density),
                    Radius(shape.Corners.BottomLeft * density)
                ];
                rounded.SetRectRadii(rect, radii);
                builder.AddRoundRect(rounded, SKPathDirection.Clockwise);
            }

            return builder.Detach();
        }

        private static SKPoint Radius(double radius)
        {
            var value = (float)Math.Max(0, radius);
            return new SKPoint(value, value);
        }

        private static SKColor MultiplyAlpha(Color color, float alpha)
        {
            var resultAlpha = (byte)Math.Clamp((int)(color.A * alpha), 0, 255);
            return new SKColor(color.R, color.G, color.B, resultAlpha);
        }

        private static SKRuntimeEffect CreateRasterGaussianEffect()
        {
            const string source = """
                half4 main(half4 color) {
                    float a = color.a;
                    const float c4 = -2.26661229133605957031;
                    const float c3 =  2.89795351028442382812;
                    const float c2 =  0.21345567703247070312;
                    const float c1 =  0.15489584207534790039;
                    const float c0 =  0.00030726194381713867;
                    a = a * (a * (a * (a * c4 + c3) + c2) + c1) + c0;
                    return half4(a, a, a, a);
                }
                """;
            var effect = SKRuntimeEffect.CreateColorFilter(source, out var errors);
            return effect ?? throw new InvalidOperationException($"Unable to compile the Skia m150 raster Gaussian color filter: {errors}");
        }

        private static SKRuntimeEffect CreateGaneshGaussianEffect()
        {
            // Skia's Ganesh implementation deliberately uses its shader-native exponential,
            // while the CPU raster pipeline uses the quartic approximation above. Selecting by
            // Avalonia's active GrContext reproduces that backend-dependent Skia behavior.
            const string source = """
                half4 main(half4 color) {
                    half factor = 1 - color.a;
                    factor = exp(-factor * factor * 4) - 0.018;
                    return half4(factor);
                }
                """;
            var effect = SKRuntimeEffect.CreateColorFilter(source, out var errors);
            return effect ?? throw new InvalidOperationException($"Unable to compile the Skia m150 Ganesh Gaussian color filter: {errors}");
        }
    }
}
