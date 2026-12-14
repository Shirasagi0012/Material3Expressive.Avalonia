using Avalonia;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

public enum TooltipAnchorPosition { Above, Below, Left, Right, Start, End }

/// <summary>Horizontal preference of the original above-or-below tooltip providers.</summary>
public enum LegacyTooltipPlacement { Plain, Rich, Centered }

/// <summary>All coordinates use physical pixels relative to the window's system bar safe area.</summary>
public interface ITooltipPositionProvider
{
    PixelPoint CalculatePosition(PixelRect anchorBounds, PixelSize windowSize, bool rightToLeft, PixelSize tooltipSize);
}

public static class TooltipDefaults
{
    public static readonly MutatorMutex GlobalMutatorMutex = new();
    public static readonly TimeSpan TooltipDuration = TimeSpan.FromMilliseconds(1500);
    // Fixed Core PlatformContext.DefaultViewConfiguration.longPressTimeoutMillis.
    public static readonly TimeSpan LongPressDuration = TimeSpan.FromMilliseconds(500);
    public const double Spacing = 4;
    public static Size CaretSize => new(16, 8);

    public static ITooltipPositionProvider CreatePositionProvider(TooltipAnchorPosition position = TooltipAnchorPosition.Above,
        double spacing = Spacing, double renderScaling = 1) => new PositionProvider(position, spacing, renderScaling);

    /// <summary>Use the original plain, rich or shared vertical placement from Tooltip.kt.</summary>
    public static ITooltipPositionProvider CreateLegacyPositionProvider(LegacyTooltipPlacement placement,
        double spacing = Spacing, double renderScaling = 1) =>
        new LegacyPositionProvider(placement, MathUtils.DipToPx((float)spacing, (float)renderScaling));

    private sealed class LegacyPositionProvider(LegacyTooltipPlacement placement, int spacing) : ITooltipPositionProvider
    {
        public PixelPoint CalculatePosition(PixelRect anchorBounds, PixelSize windowSize, bool rightToLeft, PixelSize tooltipSize)
        {
            var center = anchorBounds.X + (anchorBounds.Width - tooltipSize.Width) / 2;
            var x = center;
            switch (placement)
            {
                case LegacyTooltipPlacement.Rich:
                    x = anchorBounds.X;
                    if (x + tooltipSize.Width > windowSize.Width)
                    {
                        x = anchorBounds.Right - tooltipSize.Width;
                        if (x < 0) x = center;
                    }
                    break;
                case LegacyTooltipPlacement.Centered:
                    if (x < 0) x = anchorBounds.X;
                    else if (x + tooltipSize.Width > windowSize.Width) x = anchorBounds.Right - tooltipSize.Width;
                    break;
                case LegacyTooltipPlacement.Plain:
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(placement));
            }
            var y = anchorBounds.Y - tooltipSize.Height - spacing;
            if (y < 0) y = anchorBounds.Bottom + spacing;
            return new PixelPoint(x, y);
        }
    }

    internal sealed class PositionProvider(TooltipAnchorPosition position, double spacing, double scaling) : ITooltipPositionProvider
    {
        internal TooltipAnchorPosition Position => position;
        public PixelPoint CalculatePosition(PixelRect anchorBounds, PixelSize windowSize, bool rightToLeft, PixelSize tooltipSize) =>
            TooltipPosition.Calculate(anchorBounds, windowSize, tooltipSize, position,
                (int)MathF.Floor((float)(spacing * scaling) + .5f), rightToLeft);
    }
}
