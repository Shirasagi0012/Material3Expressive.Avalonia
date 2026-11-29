// Fixed PaneMotion.kt / ThreePaneMotion.kt. Apache-2.0.
using Role = Material3Expressive.Components.ThreePaneScaffoldRole;

namespace Material3Expressive.Components;

public enum PaneMotion
{
    NoMotion, AnimateBounds, EnterFromLeft, EnterFromRight, EnterFromLeftDelayed, EnterFromRightDelayed,
    ExitToLeft, ExitToRight, EnterWithExpand, ExitWithShrink, EnterAsModal, ExitAsModal
}

internal static class PaneMotions
{
    private enum Change { Hidden, Shown, Entering, Exiting, EnteringModal, ExitingModal }

    public static PaneMotion[] Calculate(ThreePaneScaffoldValue from, ThreePaneScaffoldValue to, Role[] physicalOrder)
    {
        var changes = physicalOrder.Select(role =>
        {
            var was = from[role] != PaneAdaptedValue.Hidden;
            var now = to[role] != PaneAdaptedValue.Hidden;
            if (was == now) return now ? Change.Shown : Change.Hidden;
            var modal = from[role] is PaneAdaptedValue.Levitated || to[role] is PaneAdaptedValue.Levitated;
            return now ? modal ? Change.EnteringModal : Change.Entering : modal ? Change.ExitingModal : Change.Exiting;
        }).ToArray();
        var result = new PaneMotion[3];
        int First(Change change)
        {
            var index = Array.IndexOf(changes, change);
            return index >= 0 ? index : changes.Length;
        }
        var firstShown = First(Change.Shown);
        var firstEntering = First(Change.Entering);
        var lastShown = Array.LastIndexOf(changes, Change.Shown);
        var lastEntering = Array.LastIndexOf(changes, Change.Entering);
        var firstExitRight = changes.Length;
        var lastExitLeft = -1;

        for (var i = 0; i < changes.Length; i++)
        {
            var role = (int)physicalOrder[i];
            switch (changes[i])
            {
                case Change.Shown: result[role] = PaneMotion.AnimateBounds; break;
                case Change.EnteringModal: result[role] = PaneMotion.EnterAsModal; break;
                case Change.ExitingModal: result[role] = PaneMotion.ExitAsModal; break;
                case Change.Exiting:
                    var motion = lastShown <= i && lastEntering <= i ? PaneMotion.ExitToRight :
                        firstShown >= i && firstEntering >= i ? PaneMotion.ExitToLeft :
                        lastShown <= i ? PaneMotion.ExitToRight : firstShown >= i ? PaneMotion.ExitToLeft : PaneMotion.ExitWithShrink;
                    result[role] = motion;
                    if (motion == PaneMotion.ExitToRight) firstExitRight = Math.Min(firstExitRight, i);
                    if (motion == PaneMotion.ExitToLeft) lastExitLeft = i;
                    break;
            }
        }
        for (var i = 0; i < changes.Length; i++)
        {
            if (changes[i] != Change.Entering) continue;
            var right = lastShown <= i && lastExitLeft <= i;
            var left = firstShown >= i && firstExitRight >= i;
            result[(int)physicalOrder[i]] = right && firstExitRight == changes.Length ? PaneMotion.EnterFromRight :
                left && lastExitLeft < 0 ? PaneMotion.EnterFromLeft : right ? PaneMotion.EnterFromRightDelayed :
                left ? PaneMotion.EnterFromLeftDelayed : PaneMotion.EnterWithExpand;
        }
        return result;
    }

    public static int SlideOffset(Role role, Role[] order, PaneMotion[] motions, int width, Avalonia.PixelRect[] origins, Avalonia.PixelRect[] targets)
    {
        var motion = motions[(int)role];
        var entering = motion is PaneMotion.EnterFromLeft or PaneMotion.EnterFromRight or PaneMotion.EnterFromLeftDelayed or
            PaneMotion.EnterFromRightDelayed or PaneMotion.EnterWithExpand;
        var left = motion is PaneMotion.EnterFromLeft or PaneMotion.EnterFromLeftDelayed or PaneMotion.ExitToLeft;
        var expand = motion is PaneMotion.EnterWithExpand or PaneMotion.ExitWithShrink;
        var bounds = entering != expand ? targets : origins;
        Avalonia.PixelRect? previous = null;
        foreach (var candidate in left ? order.Reverse() : order)
        {
            var m = motions[(int)candidate];
            var rect = bounds[(int)candidate];
            if (expand && role == candidate)
                return (previous?.Right ?? 0) - (entering ? targets : origins)[(int)role].X;
            var matching = motion switch
            {
                PaneMotion.EnterFromLeft or PaneMotion.EnterFromLeftDelayed => m is PaneMotion.EnterFromLeft or PaneMotion.EnterFromLeftDelayed,
                PaneMotion.EnterFromRight or PaneMotion.EnterFromRightDelayed => m is PaneMotion.EnterFromRight or PaneMotion.EnterFromRightDelayed,
                PaneMotion.ExitToLeft or PaneMotion.ExitToRight => m == motion,
                _ => false
            };
            if (matching) return left ? -(previous?.X ?? rect.Right) : width - (previous?.Right ?? rect.X);
            var eligible = m == PaneMotion.AnimateBounds || (entering != expand
                ? m is PaneMotion.EnterFromLeft or PaneMotion.EnterFromRight or PaneMotion.EnterFromLeftDelayed or PaneMotion.EnterFromRightDelayed or PaneMotion.EnterWithExpand
                : m is PaneMotion.ExitToLeft or PaneMotion.ExitToRight or PaneMotion.ExitWithShrink);
            if (eligible) previous = rect;
        }
        return 0;
    }
}
