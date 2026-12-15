using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.TextFormatting;
using Avalonia.Layout;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Avalonia.VisualTree;
using SkiaSharp;

namespace Material3Expressive.Foundation.Typography;

internal static class GlyphDrawing
{
    internal static IEnumerable<(DrawableTextRun Run, Point Position)> PositionedRuns(TextLine line, Point origin)
    {
        var x = origin.X + line.Start;
        foreach (var run in line.TextRuns)
        {
            if (run is not DrawableTextRun drawable) continue;
            var offset = drawable.Properties?.BaselineAlignment == BaselineAlignment.Baseline
                ? line.Baseline - drawable.Baseline
                : BaselineOffset(null, line, drawable);
            yield return (drawable, new Point(x, origin.Y + offset));
            x += drawable.Size.Width;
        }
    }

    private static readonly Type? RetainedContext = typeof(DrawingContext).Assembly.GetType(
        "Avalonia.Rendering.Composition.Drawing.RenderDataDrawingContext");

    internal static bool IsRetained(DrawingContext context) => context.GetType() == RetainedContext;

    internal static void DrawShadow(TextLine line, DrawingContext context, Point origin, TextShadow shadow, Layoutable owner)
    {
        var retained = IsRetained(context);
        var useMask = shadow.BlurRadius > 0 &&
            (retained || context.GetType().FullName == "Avalonia.Media.PlatformDrawingContext");
        var scale = LayoutHelper.GetLayoutScale(owner);
        var options = default(TextOptions);
        var edge = EdgeMode.Unspecified;
        if (useMask)
        {
            for (Visual? node = owner; node is not null; node = node.GetVisualParent())
            {
                options = TextOptions.GetTextOptions(node).MergeWith(options);
                var mode = RenderOptions.GetEdgeMode(node);
                if (mode != EdgeMode.Unspecified) edge = mode;
            }
        }
        ImmutableSolidColorBrush? brush = null;

        foreach (var (run, position) in PositionedRuns(line, origin + shadow.Offset))
        {
            if (run is not ShapedTextRun { Properties.ForegroundBrush: not null } text || text.GlyphRun.GlyphInfos.Count == 0)
                continue;
            using var move = context.PushTransform(Matrix.CreateTranslation(position));
            var glyphs = text.GlyphRun;
            if (useMask && glyphs.GlyphTypeface.PlatformTypeface.GetType().Assembly == typeof(ISkiaSharpApiLeaseFeature).Assembly)
            {
                MaskShadow? operation = new(glyphs, options, edge, shadow, scale);
                try
                {
                    context.Custom(operation);
                    if (retained) operation = null; // The compositor now owns the command.
                }
                finally { operation?.Dispose(); }
            }
            else
            {
                // Generic drawing groups and non-Skia backends expose only layer effects.
                var radius = Math.Max(.001, (shadow.BlurRadius - .5) / .288675f);
                using var effect = shadow.BlurRadius == 0 ? default :
                    context.PushEffect(new ImmutableBlurEffect(radius), glyphs.InkBounds);
                context.DrawGlyphRun(brush ??= new ImmutableSolidColorBrush(shadow.Color), glyphs);
            }
        }
    }

    // SkParagraph's CanvasParagraphPainter uses a normal mask filter, not
    // a blurred layer. Keep an immutable copy of glyph ids and positions, never
    // the editable text, source TextLine or its disposable shaping buffer.
    private sealed class MaskShadow : ICustomDrawOperation
    {
        private readonly IDisposable _run;
        private readonly Point _baseline;
        private readonly SKTextBlob _blob;
        private readonly Color _color;
        private readonly float _sigma;
        public Rect Bounds { get; }

        internal MaskShadow(GlyphRun glyphs, TextOptions options, EdgeMode edge, TextShadow shadow, double scale)
        {
            _baseline = glyphs.BaselineOrigin;
            _color = shadow.Color;
            _sigma = (float)(shadow.BlurRadius * scale);
            Bounds = glyphs.InkBounds.Inflate((Math.Ceiling(3d * _sigma) + 1) / scale);
            _run = (IDisposable)Snapshot(glyphs.GlyphTypeface, glyphs.FontRenderingEmSize, glyphs.GlyphInfos, _baseline);
            try { _blob = TextBlob(_run, options, new RenderOptions { EdgeMode = edge }); }
            catch
            {
                _run.Dispose();
                throw;
            }
        }

        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() => _run.Dispose();

        public void Render(ImmediateDrawingContext context)
        {
            using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease()
                ?? throw new NotSupportedException("Skia glyph shadows require a Skia canvas.");
            using var filter = SKMaskFilter.CreateBlur(SKBlurStyle.Normal, _sigma, respectCTM: false);
            using var paint = new SKPaint
            {
                Color = new SKColor(_color.R, _color.G, _color.B, (byte)Math.Clamp(_color.A * lease.CurrentOpacity, 0, 255)),
                MaskFilter = filter,
            };
            lease.SkCanvas.DrawText(_blob, (float)_baseline.X, (float)_baseline.Y, paint);
        }

        // Use the same glyph placement, font simulation and text options as Avalonia.Skia 12.1.5.
        private const string SkiaRun = "Avalonia.Skia.GlyphRunImpl, Avalonia.Skia";

        [UnsafeAccessor(UnsafeAccessorKind.Constructor)]
        [return: UnsafeAccessorType(SkiaRun)]
        private static extern object Snapshot(GlyphTypeface face, double size, IReadOnlyList<GlyphInfo> infos, Point baseline);

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "GetTextBlob")]
        private static extern SKTextBlob TextBlob([UnsafeAccessorType(SkiaRun)] object run, TextOptions options, RenderOptions render);
    }

    // ShapedTextRun.Draw always repaints its background. After separating the
    // background and shadow, reuse Avalonia's exact native decoration rules.
    [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "Draw")]
    internal static extern void DrawDecoration(TextDecoration decoration, DrawingContext context,
        GlyphRun glyphRun, TextMetrics metrics, IBrush foreground);

    // Keep baseline, top, subscript and superscript placement identical to
    // TextLineImpl.Draw without reimplementing its alignment switch (Avalonia 12.1.5).
    [UnsafeAccessor(UnsafeAccessorKind.StaticMethod, Name = "GetBaselineOffset")]
    private static extern double BaselineOffset(
        [UnsafeAccessorType("Avalonia.Media.TextFormatting.TextLineImpl, Avalonia.Base")] object? type,
        TextLine line, DrawableTextRun run);
}
