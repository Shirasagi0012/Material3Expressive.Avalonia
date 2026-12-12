/*
 * Copyright 2017 Google LLC
 * Use of this source code is governed by a BSD-style license that can be
 * found in the LICENSE.Skia.txt file.
 * Managed adaptation of the shared SkPolyUtils.cpp geometry in Skia m150.
 */

using SkiaSharp;

namespace MaterialSkiaShadow.Internal;

internal static class PolygonGeometry
{
    internal const float NearlyZero = 1f / 4096f;
    internal const float CrossTolerance = NearlyZero * NearlyZero;
    internal const float IntersectionTolerance = 1e-6f;
    internal const float CleanupTolerance = 0.01f;

    internal static float Dot(SKPoint first, SKPoint second) => first.X * second.X + first.Y * second.Y;
    internal static float Cross(SKPoint first, SKPoint second) => first.X * second.Y - first.Y * second.X;
    internal static SKPoint Add(SKPoint first, SKPoint second) => new(first.X + second.X, first.Y + second.Y);
    internal static SKPoint Subtract(SKPoint first, SKPoint second) => new(first.X - second.X, first.Y - second.Y);
    internal static SKPoint Multiply(SKPoint point, float value) => new(point.X * value, point.Y * value);

    private static bool CanNormalize(SKPoint vector) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && (vector.X != 0 || vector.Y != 0);

    // Despite its name, the no-tolerance SkPointPriv overload tests CanNormalize, which in
    // the pinned version only rejects non-finite or exactly zero vectors. An epsilon here
    // changes edge removal and whether low-elevation contours fall back to blur.
    internal static bool EqualsWithinTolerance(SKPoint first, SKPoint second) =>
        !CanNormalize(Subtract(first, second));

    internal static bool EqualsWithinTolerance(SKPoint first, SKPoint second, float tolerance) =>
        MathF.Abs(first.X - second.X) <= tolerance && MathF.Abs(first.Y - second.Y) <= tolerance;

    // SkPoint::setLength deliberately performs its magnitude and scale calculations in double
    // even for ordinary finite float inputs. Keeping this behavior matters because the
    // resulting float normals are used directly as shadow-mesh vertex positions.
    internal static bool TrySetLength(SKPoint point, float length, out SKPoint result)
    {
        var x = (double)point.X;
        var y = (double)point.Y;
        var magnitude = Math.Sqrt(x * x + y * y);
        var scale = length / magnitude;
        result = new SKPoint((float)(x * scale), (float)(y * scale));
        if (CanNormalize(result))
            return true;
        result = default;
        return false;
    }

    internal static int ComputeSide(SKPoint origin, SKPoint vector, SKPoint point) =>
        CrossSign(Cross(vector, Subtract(point, origin)));

    internal static int Winding(IReadOnlyList<SKPoint> points)
    {
        if (points.Count < 3)
            return 0;
        var area = 0f;
        var previous = Subtract(points[1], points[0]);
        for (var index = 2; index < points.Count; index++)
        {
            var current = Subtract(points[index], points[0]);
            area += Cross(previous, current);
            previous = current;
        }
        return CrossSign(area);
    }

    private static int CrossSign(float value) =>
        MathF.Abs(value) <= CrossTolerance ? 0 : value > 0 ? 1 : -1;

    internal static bool TryIntersect(
        SKPoint firstOrigin,
        SKPoint firstVector,
        SKPoint secondOrigin,
        SKPoint secondVector,
        out SKPoint intersection,
        out float firstParameter,
        out float secondParameter)
    {
        intersection = default;
        firstParameter = secondParameter = 0;

        var delta = Subtract(secondOrigin, firstOrigin);
        var denominator = Cross(firstVector, secondVector);
        var denominatorPositive = denominator > 0;
        float firstNumerator;
        float secondNumerator;

        if (MathF.Abs(denominator) <= CrossTolerance)
        {
            if (MathF.Abs(Cross(delta, firstVector)) > CrossTolerance ||
                MathF.Abs(Cross(delta, secondVector)) > CrossTolerance)
                return false;

            var firstLengthSquared = Dot(firstVector, firstVector);
            if (!IsUsableVector(firstVector, firstLengthSquared))
            {
                var secondLengthSquared = Dot(secondVector, secondVector);
                if (!IsUsableVector(secondVector, secondLengthSquared))
                {
                    if (CanNormalize(delta))
                        return false;
                    intersection = firstOrigin;
                    return true;
                }

                secondNumerator = Dot(secondVector, Multiply(delta, -1));
                denominator = secondLengthSquared;
                if (OutsideInterval(secondNumerator, denominator, true))
                    return false;
                firstNumerator = 0;
            }
            else
            {
                firstNumerator = Dot(firstVector, delta);
                denominator = firstLengthSquared;
                secondNumerator = 0;
                if (OutsideInterval(firstNumerator, denominator, true))
                {
                    var secondLengthSquared = Dot(secondVector, secondVector);
                    if (!IsUsableVector(secondVector, secondLengthSquared))
                        return false;

                    var oldFirstNumerator = firstNumerator;
                    firstNumerator = Dot(firstVector, Add(delta, secondVector));
                    secondNumerator = denominator;
                    if (OutsideInterval(firstNumerator, denominator, true))
                    {
                        if (firstNumerator * oldFirstNumerator > 0)
                            return false;
                        firstNumerator = 0;
                        secondNumerator = Dot(secondVector, Multiply(delta, -1));
                        denominator = secondLengthSquared;
                    }
                }
            }
        }
        else
        {
            firstNumerator = Cross(delta, secondVector);
            if (OutsideInterval(firstNumerator, denominator, denominatorPositive))
                return false;
            secondNumerator = Cross(delta, firstVector);
            if (OutsideInterval(secondNumerator, denominator, denominatorPositive))
                return false;
        }

        firstParameter = firstNumerator / denominator;
        secondParameter = secondNumerator / denominator;
        intersection = Add(firstOrigin, Multiply(firstVector, firstParameter));
        return true;
    }

    private static bool OutsideInterval(float numerator, float denominator, bool denominatorPositive) =>
        denominatorPositive
            ? numerator < 0 || numerator > denominator
            : numerator > 0 || numerator < denominator;

    // Intersection uses the squared length, which can underflow even when CanNormalize is true.
    private static bool IsUsableVector(SKPoint vector, float lengthSquared) =>
        float.IsFinite(vector.X) && float.IsFinite(vector.Y) && lengthSquared != 0;
}
