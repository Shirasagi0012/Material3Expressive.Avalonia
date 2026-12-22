using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace ComposeAnimation;

/// <summary>
/// Captures a static bitmap snapshot of a <see cref="Control"/> via <see cref="RenderTargetBitmap"/>
/// and renders it cleanly in a <see cref="FlightOverlayHost"/>.
/// </summary>
internal static class FlightSnapshot
{
    internal const int MaxPixelEdge = 4096;

    internal static FlightSnapshotVisual Capture(Control source, TopLevel? topLevel, double? rasterScaleOverride)
    {
        var logicalSize = source.Bounds.Size;
        if (!double.IsFinite(logicalSize.Width) || !double.IsFinite(logicalSize.Height) ||
            logicalSize.Width <= 0 || logicalSize.Height <= 0)
        {
            throw new InvalidOperationException(
                $"Cannot capture a Flight snapshot of '{source.GetType().Name}' because its bounds size ({logicalSize}) is empty or non-finite.");
        }

        var desiredScale = rasterScaleOverride ?? topLevel?.RenderScaling ?? 1.0;
        if (!double.IsFinite(desiredScale) || desiredScale <= 0)
            desiredScale = 1.0;

        var effectiveScale = ComputeEffectiveScale(logicalSize, desiredScale);
        var pixelWidth = Math.Clamp((int)Math.Ceiling(logicalSize.Width * effectiveScale), 1, MaxPixelEdge);
        var pixelHeight = Math.Clamp((int)Math.Ceiling(logicalSize.Height * effectiveScale), 1, MaxPixelEdge);
        var dpi = new Vector(96.0 * effectiveScale, 96.0 * effectiveScale);

        RenderTargetBitmap bitmap;
        try
        {
            bitmap = new RenderTargetBitmap(new PixelSize(pixelWidth, pixelHeight), dpi);
        }
        catch (Exception error)
        {
            throw new InvalidOperationException(
                $"Failed to allocate a Flight snapshot bitmap ({pixelWidth}x{pixelHeight}) for '{source.GetType().Name}'.",
                error);
        }

        try
        {
            bitmap.Render(source);
            return new FlightSnapshotVisual(bitmap, logicalSize, effectiveScale);
        }
        catch (Exception error)
        {
            bitmap.Dispose();
            throw new InvalidOperationException(
                $"Failed to render a Flight snapshot for '{source.GetType().Name}'.",
                error);
        }
    }

    internal static double ComputeEffectiveScale(Size logicalSize, double desiredScale)
    {
        var maxLogicalEdge = Math.Max(logicalSize.Width, logicalSize.Height);
        if (maxLogicalEdge <= 0) return desiredScale;

        var maxPhysicalEdge = maxLogicalEdge * desiredScale;
        if (maxPhysicalEdge <= MaxPixelEdge) return desiredScale;

        return MaxPixelEdge / maxLogicalEdge;
    }
}

/// <summary>
/// Lightweight visual that draws a captured <see cref="RenderTargetBitmap"/> at exact 1:1 logical
/// DIP coordinates inside the Flight overlay without stealing pointer hit-testing.
/// </summary>
internal sealed class FlightSnapshotVisual : Control, IDisposable
{
    private RenderTargetBitmap? _bitmap;
    private readonly Size _logicalSize;

    internal FlightSnapshotVisual(RenderTargetBitmap bitmap, Size logicalSize, double effectiveScale)
    {
        _bitmap = bitmap;
        _logicalSize = logicalSize;
        EffectiveScale = effectiveScale;
        IsHitTestVisible = false;
        RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
    }

    internal RenderTargetBitmap? Bitmap => _bitmap;
    internal Size LogicalSize => _logicalSize;
    internal double EffectiveScale { get; }

    // The captured bitmap already contains the source visual's flow direction; avoid double-mirroring in RTL hosts.
    protected override bool BypassFlowDirectionPolicies => true;

    protected override Size MeasureOverride(Size availableSize) => _logicalSize;

    protected override Size ArrangeOverride(Size finalSize) => _logicalSize;

    public override void Render(DrawingContext context)
    {
        var bitmap = _bitmap;
        if (bitmap is null) return;

        // Avalonia's Bitmap.IImage.Draw forwards sourceRect directly to Skia's SKCanvas.DrawImage
        // in physical pixel coordinates, while destRect is in logical DIPs. Using bitmap.Size (DIPs)
        // here would crop non-96-DPI RenderTargetBitmaps to the top-left 1/scale region.
        var srcWidth = Math.Min(_logicalSize.Width * EffectiveScale, bitmap.PixelSize.Width);
        var srcHeight = Math.Min(_logicalSize.Height * EffectiveScale, bitmap.PixelSize.Height);
        if (srcWidth <= 0 || srcHeight <= 0) return;

        context.DrawImage(
            bitmap,
            new Rect(0, 0, srcWidth, srcHeight),
            new Rect(0, 0, _logicalSize.Width, _logicalSize.Height));
    }

    public void Dispose()
    {
        var bitmap = _bitmap;
        _bitmap = null;
        bitmap?.Dispose();
    }
}
