/*
 * Copyright 2017 Google LLC
 * Use of this source code is governed by a BSD-style license that can be
 * found in the LICENSE.Skia.txt file.
 */
using SkiaSharp;
using static MaterialSkiaShadow.Internal.PolygonGeometry;

namespace MaterialSkiaShadow.Internal;

/// <summary>
/// Scoped managed adaptation of the m150 SkOffsetSimplePolygon support used by shadow
/// tessellation, including the native sweep's contour validation and endpoint comparisons.
/// </summary>
internal static class SimplePolygonOffset
{
    public static bool TryCreate(
        IReadOnlyList<SKPoint> input,
        float offset,
        out List<SKPoint> polygon,
        out List<int> polygonIndices)
    {
        polygon = [];
        polygonIndices = [];
        if (input.Count < 3 || input.Count >= ushort.MaxValue || !float.IsFinite(offset))
            return false;
        if (MathF.Abs(offset) <= NearlyZero)
        {
            polygon.AddRange(input);
            for (var index = 0; index < input.Count; index++)
                polygonIndices.Add(index);
            return true;
        }

        var winding = Winding(input);
        if (winding == 0 || !SimplePolygonSweep.IsSimple(input))
            return false;

        var normals = new SKPoint[input.Count];
        for (var index = 0; index < input.Count; index++)
        {
            if (!TrySetLength(
                    new SKPoint(
                        input[index].Y - input[(index + 1) % input.Count].Y,
                        input[(index + 1) % input.Count].X - input[index].X),
                    offset * winding,
                    out normals[index]))
                return false;
        }

        List<Edge> edges = [];
        for (var current = 0; current < input.Count; current++)
        {
            var previous = (current + input.Count - 1) % input.Count;
            var next = (current + 1) % input.Count;
            if (IsReflex(input, winding, offset, previous, current, next))
            {
                if (!ComputeRadialSteps(normals[previous], normals[current], offset,
                        out var rotationSin, out var rotationCos, out var steps))
                    return false;

                var previousNormal = normals[previous];
                for (var step = 0; step < Math.Max(steps, 1); step++)
                {
                    var currentNormal = step < steps - 1
                        ? new SKPoint(
                            previousNormal.X * rotationCos - previousNormal.Y * rotationSin,
                            previousNormal.Y * rotationCos + previousNormal.X * rotationSin)
                        : normals[current];
                    AddEdge(
                        edges,
                        Add(input[current], previousNormal),
                        Add(input[current], currentNormal),
                        current,
                        current);
                    previousNormal = currentNormal;
                }
            }

            AddEdge(
                edges,
                Add(input[current], normals[current]),
                Add(input[next], normals[current]),
                current,
                next);
        }

        for (var index = 0; index < edges.Count; index++)
        {
            edges[index].Previous = (index + edges.Count - 1) % edges.Count;
            edges[index].Next = (index + 1) % edges.Count;
        }

        var head = 0;
        var currentEdge = head;
        var previousEdge = edges[currentEdge].Previous;
        var remaining = edges.Count;
        ulong iterations = 0;
        var maximumIterations = (ulong)edges.Count * (ulong)edges.Count;
        while (head >= 0 && previousEdge != currentEdge && remaining > 0)
        {
            if (++iterations > maximumIterations)
                return false;

            var previous = edges[previousEdge];
            var current = edges[currentEdge];
            if (TryCheckIntersection(previous, current, out var intersection, out var s, out var t))
            {
                if (s < previous.TValue)
                {
                    var goBack = previous.Previous;
                    Remove(edges, previousEdge, ref head);
                    remaining--;
                    previousEdge = goBack;
                }
                else if (current.TValue > -float.MaxValue &&
                         EqualsWithinTolerance(intersection, current.Intersection, IntersectionTolerance))
                {
                    break;
                }
                else
                {
                    current.Intersection = intersection;
                    current.TValue = t;
                    current.Index = previous.End;
                    previousEdge = currentEdge;
                    currentEdge = current.Next;
                }
            }
            else
            {
                var previousPrevious = previous.Previous;
                var currentNext = current.Next;
                var distance0 = CrossingDistance(current, edges[previousPrevious]);
                var distance1 = CrossingDistance(previous, edges[currentNext]);
                if (distance0 < 0 && distance1 < 0)
                {
                    var previousEnd = Add(edges[previousPrevious].Origin, edges[previousPrevious].Vector);
                    var currentEnd = Add(current.Origin, current.Vector);
                    var previousSameContour = EqualsWithinTolerance(previousEnd, previous.Origin);
                    var currentSameContour = EqualsWithinTolerance(currentEnd, edges[currentNext].Origin);
                    if (currentSameContour && !previousSameContour)
                    {
                        Remove(edges, currentEdge, ref head);
                        currentEdge = currentNext;
                        remaining--;
                        continue;
                    }
                    if (previousSameContour && !currentSameContour)
                    {
                        Remove(edges, previousEdge, ref head);
                        previousEdge = previousPrevious;
                        remaining--;
                        continue;
                    }
                }

                if (distance0 < distance1)
                {
                    Remove(edges, previousEdge, ref head);
                    previousEdge = previousPrevious;
                }
                else
                {
                    Remove(edges, currentEdge, ref head);
                    currentEdge = currentNext;
                }
                remaining--;
            }
        }

        if (head < 0 || remaining == 0 || remaining >= ushort.MaxValue)
            return false;

        polygon.Add(edges[head].Intersection);
        polygonIndices.Add(edges[head].Index);
        currentEdge = edges[head].Next;
        while (currentEdge != head)
        {
            var edge = edges[currentEdge];
            if (!EqualsWithinTolerance(edge.Intersection, polygon[^1], CleanupTolerance))
            {
                polygon.Add(edge.Intersection);
                polygonIndices.Add(edge.Index);
            }
            currentEdge = edge.Next;
        }
        if (polygon.Count > 1 && EqualsWithinTolerance(polygon[0], polygon[^1], CleanupTolerance))
        {
            polygon.RemoveAt(polygon.Count - 1);
            polygonIndices.RemoveAt(polygonIndices.Count - 1);
        }

        return Winding(polygon) * winding > 0 && SimplePolygonSweep.IsSimple(polygon);
    }

    private static void AddEdge(List<Edge> edges, SKPoint first, SKPoint last, int start, int end) =>
        edges.Add(new Edge
        {
            Origin = first,
            Vector = Subtract(last, first),
            Intersection = first,
            TValue = -float.MaxValue,
            Index = start,
            End = end
        });

    private static bool IsReflex(
        IReadOnlyList<SKPoint> points,
        int winding,
        float offset,
        int previous,
        int current,
        int next) =>
        ComputeSide(points[previous], Subtract(points[current], points[previous]), points[next]) * winding * offset < 0;

    private static bool ComputeRadialSteps(
        SKPoint first,
        SKPoint second,
        float offset,
        out float rotationSin,
        out float rotationCos,
        out int steps)
    {
        var cosine = Dot(first, second);
        var sine = Cross(first, second);
        if (!float.IsFinite(cosine) || !float.IsFinite(sine))
        {
            rotationSin = rotationCos = default;
            steps = default;
            return false;
        }
        var theta = MathF.Atan2(sine, cosine);
        var floatingSteps = MathF.Abs(offset * theta * 0.25f);
        if (floatingSteps >= ushort.MaxValue)
        {
            rotationSin = rotationCos = default;
            steps = default;
            return false;
        }
        steps = (int)MathF.Floor(floatingSteps + 0.5f);
        var delta = steps > 0 ? theta / steps : 0;
        rotationSin = MathF.Sin(delta);
        rotationCos = MathF.Cos(delta);
        return steps <= 0 || (rotationSin != 0 && rotationCos != 1);
    }

    private static bool TryCheckIntersection(
        Edge first,
        Edge second,
        out SKPoint intersection,
        out float firstParameter,
        out float secondParameter)
    {
        if (first.End == second.Index)
        {
            var endpoint = Add(first.Origin, first.Vector);
            if (EqualsWithinTolerance(endpoint, second.Origin))
            {
                intersection = endpoint;
                firstParameter = 1;
                secondParameter = 0;
                return true;
            }
        }
        return TryIntersect(first.Origin, first.Vector, second.Origin, second.Vector,
            out intersection, out firstParameter, out secondParameter);
    }

    private static float CrossingDistance(Edge first, Edge second)
    {
        var denominator = Cross(first.Vector, second.Vector);
        if (MathF.Abs(denominator) <= CrossTolerance)
            return float.MaxValue;
        var parameter = Cross(Subtract(second.Origin, first.Origin), second.Vector) / denominator;
        parameter = parameter < 0 ? -parameter : parameter - 1;
        return parameter * MathF.Abs(parameter) * Dot(first.Vector, first.Vector);
    }

    private static void Remove(List<Edge> edges, int index, ref int head)
    {
        var edge = edges[index];
        edges[edge.Previous].Next = edge.Next;
        edges[edge.Next].Previous = edge.Previous;
        if (index == head)
            head = edge.Next == index ? -1 : edge.Next;
    }

    private sealed class Edge
    {
        public int Previous;
        public int Next;
        public SKPoint Origin;
        public SKPoint Vector;
        public SKPoint Intersection;
        public float TValue;
        public int Index;
        public int End;
    }
}
