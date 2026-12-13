using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using Avalonia.Platform;
using Avalonia.Rendering.SceneGraph;
using Avalonia.Skia;
using Material3Expressive.Foundation;
using SkiaSharp;

namespace Material3Expressive.Components;

public sealed partial class ToggleFloatingActionButtonIcon
{
    // Keep the real visual tree live. Avalonia owns both ends of the device-space
    // layer, including dirty-region culling, transforms and inherited opacity.
    private sealed class IconLayer : Panel
    {
        private readonly TintPass _pass = new() { IsHitTestVisible = false, ZIndex = int.MaxValue };

        public IconLayer(Control artwork)
        {
            // A neutral opacity mask gives SrcIn an isolated destination even
            // when an application explicitly disables full opacity handling.
            ClipToBounds = true;
            Children.Add(artwork);
            Children.Add(_pass);
        }

        public void SetTint(Color? color)
        {
            if (color.HasValue != _pass.Tint.HasValue)
            {
                OpacityMask = color.HasValue ? Brushes.White : null;
                // Do not tint inherited text/monochrome artwork once per child as well.
                if (color.HasValue) SetValue(TextElement.ForegroundProperty, Brushes.White);
                else ClearValue(TextElement.ForegroundProperty);
                InvalidateMeasure();
            }
            _pass.Tint = color;
            _pass.InvalidateVisual();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            if (Children.Count > 0)
                ChildConstraints.Apply(Children[0], availableSize, _pass.Tint.HasValue ? availableSize : default);
            return base.MeasureOverride(availableSize);
        }
    }

    private sealed class TintPass : Control
    {
        public Color? Tint { get; set; }
        public override void Render(DrawingContext context)
        {
            if (Tint is not { } tint || Bounds.Width <= 0 || Bounds.Height <= 0) return;
            var operation = new SourceIn(new Rect(Bounds.Size), tint);
            if (context.GetType().FullName != "Avalonia.Media.PlatformDrawingContext" ||
                ClipToBounds || Clip is not null || Effect is not null || OpacityMask is not null || Opacity != 1)
            {
                context.Custom(operation);
                return;
            }

            // 12.1.5 ImmediateRenderer pushes opacity even for this unadorned
            // opacity-1 pass. Rejoin the group for the blend and restore the same
            // scope before returning. RenderDataDrawingContext elides that push.
            new DrawingContext.PushedState(context).Dispose();
            try { context.Custom(operation); }
            finally { _ = context.PushOpacity(1); }
        }
    }

    private sealed class SourceIn(Rect bounds, Color color) : ICustomDrawOperation
    {
        public Rect Bounds => bounds;
        public bool HitTest(Point point) => false;
        public bool Equals(ICustomDrawOperation? other) => ReferenceEquals(this, other);
        public void Dispose() { }

        public void Render(ImmediateDrawingContext context)
        {
            using var lease = context.TryGetFeature<ISkiaSharpApiLeaseFeature>()?.Lease()
                ?? throw new NotSupportedException("Toggle FAB subtree tint requires Avalonia.Skia.");
            lease.SkCanvas.DrawColor(new SKColor(color.R, color.G, color.B, color.A), SKBlendMode.SrcIn);
        }
    }
}
