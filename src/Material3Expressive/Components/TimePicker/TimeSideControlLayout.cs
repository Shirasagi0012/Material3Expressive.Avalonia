// Translated from AndroidX TimePicker.kt: SideControlColumn (919e948eaa35).
// Copyright 2026 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Layout;
using Material3Expressive.Foundation;

namespace Material3Expressive.Components;

internal sealed class TimeSideControlLayout : Panel
{
    protected override AutomationPeer OnCreateAutomationPeer() => new TimePeriodGroupPeer(this);

    // SideControlColumn lets localized AM/PM labels and the application toggle grow in width.
    internal const double TapTargetSize = 48;

    protected override Size MeasureOverride(Size availableSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var size = MathUtils.DipToPx(TapTargetSize, scale) / scale;
        var width = size;
        foreach (var child in Children)
        {
            child.Measure(new Size(availableSize.Width, size));
            width = Math.Max(width, child.DesiredSize.Width);
        }
        return new Size(Math.Min(width, availableSize.Width), double.IsFinite(availableSize.Height) ? availableSize.Height : Children.Count * size);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var scale = LayoutHelper.GetLayoutScale(this);
        var size = MathUtils.DipToPx(TapTargetSize, scale);
        var width = MathUtils.DipToPx(finalSize.Width, scale);
        var height = MathUtils.DipToPx(finalSize.Height, scale);
        for (var i = 0; i < Children.Count; i++)
        {
            var child = Children[i];
            var childWidth = MathUtils.DipToPx(child.DesiredSize.Width, scale);
            // Place the 40dp AM/PM visuals at 0 and 48, the 24dp switch at 104
            // (96 in 24-hour mode). Round only after accounting for the tap target.
            var y = Children.Count switch
            {
                3 => MathUtils.DipToPx(i switch { 0 => -4, 1 => 44, _ => 92 }, scale),
                1 => MathUtils.DipToPx(84, scale),
                _ => (height - Children.Count * size) / 2 + i * size
            };
            child.Arrange(new Rect((width - childWidth) / 2 / scale, y / scale, childWidth / scale, size / scale));
        }
        return finalSize;
    }
}
