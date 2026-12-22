using Avalonia;
using Avalonia.VisualTree;

namespace ComposeAnimation;

/// <summary>
/// Resting geometry of a visual expressed in a <see cref="Flight"/> host's local coordinate space,
/// excluding transforms currently contributed by the Flight session.
/// </summary>
internal readonly struct FlightRestingGeometry
{
    private readonly Matrix _inverseAfterRenderTransformToHost;
    private readonly bool _hasInverseAfterRenderTransformToHost;

    internal FlightRestingGeometry(
        Size localSize,
        Rect hostBounds,
        Matrix localToHost,
        Matrix afterRenderTransformToHost,
        Matrix mirrorBeforeRenderTransform)
    {
        LocalSize = localSize;
        HostBounds = hostBounds;
        LocalToHost = localToHost;
        AfterRenderTransformToHost = afterRenderTransformToHost;
        MirrorBeforeRenderTransform = mirrorBeforeRenderTransform;
        _hasInverseAfterRenderTransformToHost = afterRenderTransformToHost.TryInvert(out _inverseAfterRenderTransformToHost);
    }

    internal Size LocalSize { get; }
    internal Rect HostBounds { get; }
    internal Matrix LocalToHost { get; }
    internal Matrix AfterRenderTransformToHost { get; }
    internal Matrix MirrorBeforeRenderTransform { get; }

    internal bool TryComputeLiveRenderTransform(Matrix targetLocalToHost, out Matrix renderTransform)
    {
        if (!_hasInverseAfterRenderTransformToHost)
        {
            renderTransform = Matrix.Identity;
            return false;
        }

        // Row-vector order: p_host = p_local * Mirror * RT * AfterRtToHost
        // Solving for RT gives: RT = Mirror^-1 * targetLocalToHost * AfterRtToHost^-1.
        // Mirror is an involution (Mirror^-1 == Mirror).
        renderTransform = MirrorBeforeRenderTransform * targetLocalToHost * _inverseAfterRenderTransformToHost;
        return true;
    }
}

internal static class FlightGeometry
{
    internal static bool IsEffectivelyVisible(Visual visual)
    {
        for (Visual? cur = visual; cur is not null; cur = cur.GetVisualParent())
        {
            if (!cur.IsVisible) return false;
        }

        return true;
    }

    internal static bool IsAncestorOrDescendant(Visual a, Visual b)
    {
        if (ReferenceEquals(a, b)) return true;
        return IsVisualAncestorOf(a, b) || IsVisualAncestorOf(b, a);
    }

    internal static bool IsVisualAncestorOf(Visual ancestor, Visual visual)
    {
        for (var cur = visual.GetVisualParent(); cur is not null; cur = cur.GetVisualParent())
        {
            if (ReferenceEquals(cur, ancestor)) return true;
        }

        return false;
    }

    internal static bool TryMeasureResting(
        Visual visual,
        Visual host,
        FlightPropertyScope? propertyScope,
        bool skipVisualOwnTransform,
        out FlightRestingGeometry geometry)
    {
        geometry = default;
        var common = visual.FindCommonVisualAncestor(host);
        if (common is null) return false;

        var localSize = visual.Bounds.Size;
        var mirror = visual.HasMirrorTransform
            ? new Matrix(-1.0, 0.0, 0.0, 1.0, localSize.Width, 0.0)
            : Matrix.Identity;

        Matrix afterRtToCommon;
        if (ReferenceEquals(visual, common))
        {
            afterRtToCommon = Matrix.Identity;
        }
        else
        {
            // Step from visual's post-RenderTransform frame into its parent, then walk ancestors up to common.
            afterRtToCommon = visual.Bounds.TopLeft != default
                ? Matrix.CreateTranslation(visual.Bounds.TopLeft)
                : Matrix.Identity;

            var parent = visual.GetVisualParent();
            if (parent is null) return false;

            if (!TryAccumulateToAncestor(parent, common, propertyScope, ref afterRtToCommon))
                return false;
        }

        Matrix commonToHost;
        if (ReferenceEquals(host, common))
        {
            commonToHost = Matrix.Identity;
        }
        else
        {
            var hostToCommon = Matrix.Identity;
            if (!TryAccumulateToAncestor(host, common, propertyScope, ref hostToCommon))
                return false;
            if (!hostToCommon.TryInvert(out commonToHost))
                return false;
        }

        var afterRtToHost = afterRtToCommon * commonToHost;

        var ownTransform = Matrix.Identity;
        if (!skipVisualOwnTransform &&
            !(propertyScope?.OwnsTransform(visual) ?? false) &&
            visual.RenderTransform?.Value is { } rt)
        {
            var origin = visual.RenderTransformOrigin.ToPixels(localSize);
            var offset = Matrix.CreateTranslation(origin);
            ownTransform = (-offset) * rt * offset;
        }

        var localToHost = mirror * ownTransform * afterRtToHost;
        var hostBounds = TransformRectToAabb(new Rect(localSize), localToHost);

        geometry = new FlightRestingGeometry(
            localSize,
            hostBounds,
            localToHost,
            afterRtToHost,
            mirror);
        return true;
    }

    internal static bool TryMeasureTransformBetween(
        Visual from,
        Visual to,
        FlightPropertyScope? propertyScope,
        out Matrix transform)
    {
        transform = Matrix.Identity;
        if (ReferenceEquals(from, to)) return true;

        var common = from.FindCommonVisualAncestor(to);
        if (common is null) return false;

        var fromToCommon = Matrix.Identity;
        if (!TryAccumulateToAncestor(from, common, propertyScope, ref fromToCommon))
            return false;

        if (ReferenceEquals(to, common))
        {
            transform = fromToCommon;
            return true;
        }

        var toToCommon = Matrix.Identity;
        if (!TryAccumulateToAncestor(to, common, propertyScope, ref toToCommon))
            return false;

        if (!toToCommon.TryInvert(out var commonToTo))
            return false;

        transform = fromToCommon * commonToTo;
        return true;
    }

    internal static Matrix ComputePlaceMatrix(Size localSize, Rect targetRect)
    {
        var width = double.IsFinite(targetRect.Width) ? Math.Max(0, targetRect.Width) : 0;
        var height = double.IsFinite(targetRect.Height) ? Math.Max(0, targetRect.Height) : 0;
        var x = double.IsFinite(targetRect.X) ? targetRect.X : 0;
        var y = double.IsFinite(targetRect.Y) ? targetRect.Y : 0;

        var scaleX = localSize.Width > 0 ? width / localSize.Width : 0;
        var scaleY = localSize.Height > 0 ? height / localSize.Height : 0;
        return new Matrix(scaleX, 0, 0, scaleY, x, y);
    }

    internal static Rect LerpRect(Rect from, Rect to, double progress)
    {
        var left = from.Left + (to.Left - from.Left) * progress;
        var top = from.Top + (to.Top - from.Top) * progress;
        var right = from.Right + (to.Right - from.Right) * progress;
        var bottom = from.Bottom + (to.Bottom - from.Bottom) * progress;

        var width = Math.Max(0, right - left);
        var height = Math.Max(0, bottom - top);
        return new Rect(left, top, width, height);
    }

    internal static Rect TransformRectToAabb(Rect rect, Matrix matrix)
    {
        var p0 = new Point(rect.Left, rect.Top).Transform(matrix);
        var p1 = new Point(rect.Right, rect.Top).Transform(matrix);
        var p2 = new Point(rect.Right, rect.Bottom).Transform(matrix);
        var p3 = new Point(rect.Left, rect.Bottom).Transform(matrix);

        var minX = Math.Min(Math.Min(p0.X, p1.X), Math.Min(p2.X, p3.X));
        var minY = Math.Min(Math.Min(p0.Y, p1.Y), Math.Min(p2.Y, p3.Y));
        var maxX = Math.Max(Math.Max(p0.X, p1.X), Math.Max(p2.X, p3.X));
        var maxY = Math.Max(Math.Max(p0.Y, p1.Y), Math.Max(p2.Y, p3.Y));

        return new Rect(minX, minY, Math.Max(0, maxX - minX), Math.Max(0, maxY - minY));
    }

    private static bool TryAccumulateToAncestor(
        Visual start,
        Visual ancestor,
        FlightPropertyScope? propertyScope,
        ref Matrix result)
    {
        Visual? cur = start;
        while (cur is not null && !ReferenceEquals(cur, ancestor))
        {
            if (cur.HasMirrorTransform)
            {
                result *= new Matrix(-1.0, 0.0, 0.0, 1.0, cur.Bounds.Width, 0.0);
            }

            if (!(propertyScope?.OwnsTransform(cur) ?? false) &&
                cur.RenderTransform?.Value is { } rt)
            {
                var origin = cur.RenderTransformOrigin.ToPixels(cur.Bounds.Size);
                var offset = Matrix.CreateTranslation(origin);
                result *= (-offset) * rt * offset;
            }

            if (cur.Bounds.TopLeft != default)
            {
                result *= Matrix.CreateTranslation(cur.Bounds.TopLeft);
            }

            cur = cur.GetVisualParent();
        }

        return ReferenceEquals(cur, ancestor);
    }
}
