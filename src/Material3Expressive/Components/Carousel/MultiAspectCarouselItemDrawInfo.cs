/*
 * Translated from AndroidX Material3 carousel/CarouselParallaxScrollEffect.kt.
 * Copyright 2025-2026 The Android Open Source Project. Licensed under the Apache License, Version 2.0.
 * Fixed AndroidX / Core commits: docs/upstream-baseline.json.
 */
using Avalonia;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

/// <summary>The mask and content translation of one multi-aspect carousel item, in DIP.</summary>
public readonly record struct MultiAspectCarouselItemDrawInfo(
    float MaskStart, float MaskEnd, float MinSize, float MaxSize, float Parallax, Orientation Orientation)
{
    public float Size => MathF.Max(0, MaskEnd - MaskStart);

    /// <summary>Fraction of the item's main axis scrolled beyond the active edge, clamped to [0, 1].</summary>
    public float MaskProgress { get; init; }

    // MaskShape uses full bounds for an absent item. Parallax is physical
    // even when the containing list has logical RTL placement.
    internal Rect Mask(Size size) => Size == 0 ? new Rect(size) : Orientation == Orientation.Horizontal
        ? new Rect(MaskStart, 0, Size, size.Height)
        : new Rect(0, MaskStart, size.Width, Size);

    internal Vector Translation => Orientation == Orientation.Horizontal ? new(Parallax, 0) : new(0, Parallax);

    /// <summary>Computes the upstream mask from viewport and item offsets along the layout main axis.
    /// List layouts use the viewport cross-axis size; grids use the item's cross-axis size.
    /// All arguments must use the same units. No layout or scrolling is performed.</summary>
    public static MultiAspectCarouselItemDrawInfo Calculate(float viewportStart, float viewportEnd,
        float itemOffset, float mainAxisSize, float crossAxisSize, bool isVisible = true,
        Orientation orientation = Orientation.Horizontal)
    {
        if (!isVisible || mainAxisSize == 0) return new(0, 0, 0, mainAxisSize, 0, orientation);

        var aspectRatio = mainAxisSize / crossAxisSize;
        // The strict comparisons (including the discontinuities at exactly 1 and 16/9)
        // are intentional: preserve the fixed upstream getMaskIntensity branches.
        var intensity = aspectRatio switch
        {
            > 16 / 9f => 1 / 2f,
            > 1f and < 16 / 9f => CarouselStrategy.Lerp(1 / 3f, 1 / 2f, 1f, 16 / 9f, aspectRatio),
            > 9 / 16f and < 1f => CarouselStrategy.Lerp(1 / 4f, 1 / 3f, 9 / 16f, 1f, aspectRatio),
            _ => 1 / 4f,
        };
        // Retain the original MinSize / MaxSize values for existing DrawInfo consumers.
        var minSize = mainAxisSize * (1f - intensity);
        var parallaxDistance = mainAxisSize * intensity;
        if (itemOffset < viewportStart)
        {
            var distance = viewportStart - itemOffset;
            var progress = Math.Clamp(distance / mainAxisSize, 0f, 1f);
            return new(MathUtils.Lerp(0, minSize, progress), mainAxisSize, minSize, mainAxisSize,
                MathUtils.Lerp(0, parallaxDistance, progress), orientation) { MaskProgress = progress };
        }
        if (itemOffset > viewportEnd - mainAxisSize)
        {
            var distance = -(viewportEnd - itemOffset - mainAxisSize);
            var progress = Math.Clamp(distance / mainAxisSize, 0f, 1f);
            return new(0, MathUtils.Lerp(mainAxisSize, parallaxDistance, progress), minSize, mainAxisSize,
                -MathUtils.Lerp(0, parallaxDistance, progress), orientation) { MaskProgress = progress };
        }
        return new(0, mainAxisSize, minSize, mainAxisSize, 0, orientation);
    }
}
