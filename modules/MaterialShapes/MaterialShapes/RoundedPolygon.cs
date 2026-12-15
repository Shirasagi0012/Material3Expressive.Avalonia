/*
 * Copyright 2022 The Android Open Source Project
 * Copyright 2026 @Shirasagi0012
 *
 * Licensed under the Apache License, Version 2.0 (the "License");
 * you may not use this file except in compliance with the License.
 * You may obtain a copy of the License at
 *
 *      http://www.apache.org/licenses/LICENSE-2.0
 *
 * Unless required by applicable law or agreed to in writing, software
 * distributed under the License is distributed on an "AS IS" BASIS,
 * WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
 * See the License for the specific language governing permissions and
 * limitations under the License.
 */

// Ported from androidx\graphics\graphics-shapes\src\commonMain\kotlin\androidx\graphics\shapes\RoundedPolygon.kt by Shirasagi0012

using System.Text;
using System.Collections.Immutable;
using Avalonia;

namespace MaterialShapes;

public sealed partial class RoundedPolygon : IEquatable<RoundedPolygon>
{
    public Point Center { get; }

    public double CenterX => Center.X;
    public double CenterY => Center.Y;

    public IReadOnlyList<CubicBezier> Cubics { get; }
    public IReadOnlyList<Feature> Features { get; }

    private ImmutableArray<CubicBezier> BuildCubicsList()
    {
        // Start in the middle of the first rounded corner. Either half can become
        // negligible after splitting, so count and emit the same ordered curves.
        var first = Features.Count > 0 && Features[0].Cubics.Count == 3 ? Features[0].Cubics : null;
        var (start, end) = first is null ? default : first[1].Split(.5);
        IEnumerable<CubicBezier> OrderedCubics()
        {
            if (first is not null)
            {
                yield return end;
                yield return first[2];
            }

            for (var i = first is null ? 0 : 1; i < Features.Count; i++)
            {
                var curves = Features[i].Cubics;
                for (var j = 0; j < curves.Count; j++)
                    yield return curves[j];
            }

            if (first is not null)
            {
                yield return first[0];
                yield return start;
            }
        }

        var count = OrderedCubics().Count(static cubic => !cubic.IsZeroLength);
        var cubics = ImmutableArray.CreateBuilder<CubicBezier>(Math.Max(1, count));
        foreach (var cubic in OrderedCubics())
        {
            if (!cubic.IsZeroLength)
                cubics.Add(cubic);
            else if (cubics.Count > 0)
                // A run of negligible curves can accumulate a visible gap.
                cubics[^1] = cubics[^1] with { Anchor1 = cubic.Anchor1 };
        }

        if (cubics.Count == 0)
            cubics.Add(CubicBezier.Empty(CenterX, CenterY));
        else
            cubics[^1] = cubics[^1] with { Anchor1 = cubics[0].Anchor0 };

        return cubics.MoveToImmutable();
    }

    public RoundedPolygon(IReadOnlyList<Feature> features, Point? center = null)
    {
        Features = features.ToImmutableArray();
        if (center is null && Features.Count < 2)
            throw new ArgumentException("Polygons must have at least 2 features", nameof(features));

        Center = center ?? CalculateCenter(Features.SelectMany(static feature => feature.Cubics,
            static (_, cubic) => cubic.Anchor0));
        var contour = BuildCubicsList();
        Cubics = contour;

        var prevCubic = contour[^1];
        foreach (var cubic in contour)
        {
            if (Math.Abs(cubic.Anchor0.X - prevCubic.Anchor1.X) > Utils.DistanceEpsilon ||
                Math.Abs(cubic.Anchor0.Y - prevCubic.Anchor1.Y) > Utils.DistanceEpsilon)
                throw new ArgumentException(
                    "RoundedPolygon must be contiguous, with the anchor points of all curves " +
                    "matching the anchor points of the preceding and succeeding cubics");

            prevCubic = cubic;
        }
    }

    private RoundedPolygon((ImmutableArray<Feature> features, Point center) built) : this(built.features, built.center)
    {
    }

    public RoundedPolygon(
        int numVertices,
        double radius = 1,
        Point center = default,
        CornerRounding rounding = default,
        IReadOnlyList<CornerRounding>? perVertexRounding = null
    )
        : this(BuildFromVertexCount(numVertices, radius, center, rounding, perVertexRounding))
    {
    }

    public RoundedPolygon(
        Point[] vertices,
        CornerRounding rounding = default,
        IReadOnlyList<CornerRounding>? perVertexRounding = null,
        Point? center = null
    )
        : this(BuildFromVertices(vertices, rounding, perVertexRounding, center))
    {
    }

    public RoundedPolygon(RoundedPolygon source)
    {
        Features = source.Features;
        Cubics = source.Cubics;
        Center = source.Center;
    }

    private static (ImmutableArray<Feature> features, Point center) BuildFromVertices(
        Point[] vertices,
        CornerRounding rounding,
        IReadOnlyList<CornerRounding>? perVertexRounding,
        Point? center
    )
    {
        if (vertices.Length < 3)
            throw new ArgumentException("Polygons must have at least 3 vertices", nameof(vertices));

        if (perVertexRounding is { } && perVertexRounding.Count != vertices.Length)
            throw new ArgumentException(
                "perVertexRounding list should be either null or the same size as the number of vertices (vertices.Length)",
                nameof(perVertexRounding));

        var n = vertices.Length;
        var roundedCorners = new RoundedCorner[n];
        for (var i = 0; i < n; i++)
        {
            var vtxRounding = perVertexRounding is null ? rounding : perVertexRounding[i];
            var prevIndex = (i + n - 1) % n;
            var nextIndex = (i + 1) % n;
            roundedCorners[i] = new RoundedCorner(
                vertices[prevIndex],
                vertices[i],
                vertices[nextIndex],
                vtxRounding);
        }

        var cutAdjusts = new (double roundCutRatio, double cutRatio)[n];
        for (var ix = 0; ix < n; ix++)
        {
            var expectedRoundCut = roundedCorners[ix].ExpectedRoundCut + roundedCorners[(ix + 1) % n].ExpectedRoundCut;
            var expectedCut = roundedCorners[ix].ExpectedCut + roundedCorners[(ix + 1) % n].ExpectedCut;

            var vtx = vertices[ix];
            var nextVtx = vertices[(ix + 1) % n];
            var sideSize = (vtx - nextVtx).GetDistance();

            if (expectedRoundCut > sideSize)
                cutAdjusts[ix] = (sideSize / expectedRoundCut, 0);
            else if (expectedCut > sideSize)
                cutAdjusts[ix] = (1, (sideSize - expectedRoundCut) / (expectedCut - expectedRoundCut));
            else
                cutAdjusts[ix] = (1, 1);
        }

        var corners = new ImmutableArray<CubicBezier>[n];
        for (var i = 0; i < n; i++)
        {
            var corner = roundedCorners[i];
            double AllowedCut((double roundCutRatio, double cutRatio) ratios) =>
                corner.ExpectedRoundCut * ratios.roundCutRatio +
                (corner.ExpectedCut - corner.ExpectedRoundCut) * ratios.cutRatio;

            corners[i] = corner.GetCubics(AllowedCut(cutAdjusts[(i + n - 1) % n]), AllowedCut(cutAdjusts[i]));
        }

        var features = ImmutableArray.CreateBuilder<Feature>(n * 2);
        for (var i = 0; i < n; i++)
        {
            var next = (i + 1) % n;
            var convex = Utils.Convex(vertices[(i + n - 1) % n], vertices[i], vertices[next]);
            features.Add(new CornerFeature(corners[i], convex));
            features.Add(Feature.BuildEdge(CubicBezier.StraightLine(corners[i][^1].Anchor1, corners[next][0].Anchor0)));
        }

        return (features.MoveToImmutable(), center ?? CalculateCenter(vertices));
    }

    private static Point CalculateCenter(IEnumerable<Point> vertices)
    {
        double cumulativeX = 0;
        double cumulativeY = 0;
        var count = 0;
        foreach (var vertex in vertices)
        {
            cumulativeX += vertex.X;
            cumulativeY += vertex.Y;
            count++;
        }

        return new Point(cumulativeX / count, cumulativeY / count);
    }

    public RoundedPolygon Transformed(Func<Point, Point> f)
    {
        var center = f(Center);
        var features = Features.Select(x => x.Transformed(f)).ToImmutableArray();
        return new RoundedPolygon(features, center);
    }

    public RoundedPolygon Transformed(Matrix matrix)
    {
        return Transformed(matrix.Transform);
    }

    public RoundedPolygon Normalized()
    {
        var bounds = CalculateBounds();
        var side = Math.Max(bounds.Width, bounds.Height);
        // A collapsed contour is still a valid morph endpoint.
        if (side == 0) return Transformed(static _ => new Point(.5, .5));
        var offsetX = (side - bounds.Width) / 2 - bounds.X;
        var offsetY = (side - bounds.Height) / 2 - bounds.Y;
        return Transformed(p => new Point(
            (p.X + offsetX) / side,
            (p.Y + offsetY) / side
        ));
    }

    public override string ToString()
    {
        var sb = new StringBuilder();
        sb.Append("[RoundedPolygon. Cubics = ");
        sb.Append(String.Join(", ", Cubics));
        sb.Append(" || Features = ");
        sb.Append(String.Join(", ", Features));
        sb.Append(" || Center = (");
        sb.Append(CenterX);
        sb.Append(", ");
        sb.Append(CenterY);
        sb.Append(")]");
        return sb.ToString();
    }


    public Rect CalculateMaxBounds()
    {
        double maxDistSquared = 0;
        for (var i = 0; i < Cubics.Count; i++)
        {
            var cubic = Cubics[i];
            var anchorDistance = (cubic.Anchor0 - Center).GetDistanceSquared();
            var middlePoint = cubic.PointOnCurve(0.5);
            var middleDistance = (middlePoint - Center).GetDistanceSquared();
            maxDistSquared = Math.Max(maxDistSquared, Math.Max(anchorDistance, middleDistance));
        }

        var distance = Math.Sqrt(maxDistSquared);

        return new Rect(
            Center.X - distance,
            Center.Y - distance,
            distance * 2,
            distance * 2);
    }


    public Rect CalculateBounds(bool approximate = true)
    {
        var minX = Double.MaxValue;
        var minY = Double.MaxValue;
        var maxX = Double.MinValue;
        var maxY = Double.MinValue;
        for (var i = 0; i < Cubics.Count; i++)
        {
            var bounds = Cubics[i].CalculateBounds(approximate);
            minX = Math.Min(minX, bounds.Left);
            minY = Math.Min(minY, bounds.Top);
            maxX = Math.Max(maxX, bounds.Right);
            maxY = Math.Max(maxY, bounds.Bottom);
        }

        return new Rect(
            minX,
            minY,
            maxX - minX,
            maxY - minY);
    }

    public bool Equals(RoundedPolygon? other)
    {
        if (ReferenceEquals(null, other))
            return false;
        if (ReferenceEquals(this, other))
            return true;
        return Features.SequenceEqual(other.Features);
    }

    public override bool Equals(object? obj)
    {
        return obj is RoundedPolygon other && Equals(other);
    }

    public override int GetHashCode()
    {
        var hash = new HashCode();
        foreach (var feature in Features)
            hash.Add(feature);
        return hash.ToHashCode();
    }

    private static (ImmutableArray<Feature> features, Point center) BuildFromVertexCount(
        int numVertices,
        double radius,
        Point center,
        CornerRounding rounding,
        IReadOnlyList<CornerRounding>? perVertexRounding
    )
    {
        if (numVertices < 3)
            throw new ArgumentOutOfRangeException(nameof(numVertices), "Polygons must have at least 3 vertices.");

        return BuildFromVertices(
            VerticesFromNumVerts(numVertices, radius, center),
            rounding,
            perVertexRounding,
            center);
    }


    private static Point[] VerticesFromNumVerts(int numVertices, double radius, Point center)
    {
        var result = new Point[numVertices];
        var arrayIndex = 0;
        for (var i = 0; i < numVertices; i++)
        {
            var angle = Math.PI / numVertices * 2 * i;
            var vertex = Utils.RadialToCartesian(radius, angle) + center;
            result[arrayIndex++] = vertex;
        }

        return result;
    }
}

file sealed class RoundedCorner
{
    private readonly Point _p0;
    private readonly Point _p1;
    private readonly Point _p2;

    private readonly Point _d1;
    private readonly Point _d2;
    private readonly double _cornerRadius;
    private readonly double _smoothing;

    internal double ExpectedRoundCut { get; }
    internal double ExpectedCut => (1 + _smoothing) * ExpectedRoundCut;

    internal RoundedCorner(Point p0, Point p1, Point p2, CornerRounding rounding)
    {
        _p0 = p0;
        _p1 = p1;
        _p2 = p2;

        var v01 = p0 - p1;
        var v21 = p2 - p1;
        var d01 = v01.GetDistance();
        var d21 = v21.GetDistance();

        if (d01 > 0 && d21 > 0)
        {
            _d1 = v01 / d01;
            _d2 = v21 / d21;
            _cornerRadius = rounding.Radius;
            _smoothing = rounding.Smoothing;

            var cosAngle = _d1.DotProduct(_d2);
            var sinAngle = Math.Sqrt(Math.Max(0, 1 - Utils.Square(cosAngle)));

            ExpectedRoundCut =
                sinAngle > 1e-3
                    ? _cornerRadius * (cosAngle + 1) / sinAngle
                    : 0;
        }
    }

    internal ImmutableArray<CubicBezier> GetCubics(double allowedCut0, double allowedCut1)
    {
        var allowedCut = Math.Min(allowedCut0, allowedCut1);
        if (ExpectedRoundCut < Utils.DistanceEpsilon ||
            allowedCut < Utils.DistanceEpsilon ||
            _cornerRadius < Utils.DistanceEpsilon)
        {
            return [CubicBezier.StraightLine(_p1, _p1)];
        }

        var actualRoundCut = Math.Min(allowedCut, ExpectedRoundCut);
        var actualSmoothing0 = CalculateActualSmoothingValue(allowedCut0);
        var actualSmoothing1 = CalculateActualSmoothingValue(allowedCut1);

        var actualR = _cornerRadius * actualRoundCut / ExpectedRoundCut;
        var centerDistance = Math.Sqrt(Utils.Square(actualR) + Utils.Square(actualRoundCut));

        var center = _p1 + ((_d1 + _d2) / 2).GetDirection() * centerDistance;

        var circleIntersection0 = _p1 + _d1 * actualRoundCut;
        var circleIntersection2 = _p1 + _d2 * actualRoundCut;

        var flanking0 =
            ComputeFlankingCurve(
                actualRoundCut,
                actualSmoothing0,
                _p1,
                _p0,
                circleIntersection0,
                circleIntersection2,
                center,
                actualR);

        var flanking2 =
            ComputeFlankingCurve(
                    actualRoundCut,
                    actualSmoothing1,
                    _p1,
                    _p2,
                    circleIntersection2,
                    circleIntersection0,
                    center,
                    actualR)
                .Reversed();

        return
        [
            flanking0,
            CubicBezier.CircularArc(center, flanking0.Anchor1, flanking2.Anchor0),
            flanking2
        ];
    }

    private double CalculateActualSmoothingValue(double allowedCut)
    {
        if (allowedCut > ExpectedCut)
            return _smoothing;
        if (allowedCut > ExpectedRoundCut)
            return _smoothing * (allowedCut - ExpectedRoundCut) / (ExpectedCut - ExpectedRoundCut);
        return 0;
    }

    private static CubicBezier ComputeFlankingCurve(
        double actualRoundCut,
        double actualSmoothingValues,
        Point corner,
        Point sideStart,
        Point circleSegmentIntersection,
        Point otherCircleSegmentIntersection,
        Point circleCenter,
        double actualR
    )
    {
        var sideDirection = (sideStart - corner).GetDirection();
        var curveStart = corner + sideDirection * actualRoundCut * (1 + actualSmoothingValues);

        var p =
            Utils.Interpolate(
                circleSegmentIntersection,
                new Point(
                    (circleSegmentIntersection.X + otherCircleSegmentIntersection.X) / 2,
                    (circleSegmentIntersection.Y + otherCircleSegmentIntersection.Y) / 2),
                actualSmoothingValues);

        var curveEnd = circleCenter + (p - circleCenter).GetDirection() * actualR;

        var circleTangent = (curveEnd - circleCenter).Rotate90();
        var anchorEnd = LineIntersection(sideStart, sideDirection, curveEnd, circleTangent) ??
                        circleSegmentIntersection;

        var anchorStart = new Point(
            (curveStart.X + anchorEnd.X * 2) / 3,
            (curveStart.Y + anchorEnd.Y * 2) / 3);

        return new CubicBezier(curveStart, anchorStart, anchorEnd, curveEnd);
    }

    private static Point? LineIntersection(Point p0, Point d0, Point p1, Point d1)
    {
        var rotatedD1 = d1.Rotate90();
        var den = d0.DotProduct(rotatedD1);
        if (Math.Abs(den) < Utils.DistanceEpsilon)
            return null;

        var num = (p1 - p0).DotProduct(rotatedD1);
        if (Math.Abs(den) < Utils.DistanceEpsilon * Math.Abs(num))
            return null;

        var k = num / den;
        return p0 + d0 * k;
    }
}
