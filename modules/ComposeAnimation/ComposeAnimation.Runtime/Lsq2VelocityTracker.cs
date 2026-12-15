// Fixed Compose Desktop PlatformVelocityTracker.kt and VelocityTracker.kt. Apache-2.0.
namespace ComposeAnimation.Runtime;

/// <summary>
/// Estimates velocity along one axis from absolute positions, in caller units per second.
/// Provide monotonic millisecond timestamps. Wheel deltas require a differential tracker.
/// </summary>
public sealed class Lsq2VelocityTracker
{
    private const int HistorySize = 20;
    private const int HorizonMillis = 100;
    private const int StoppedMillis = 40;
    private readonly (ulong Time, float Position)?[] _samples = new (ulong, float)?[HistorySize];
    private int _index;

    public void Reset()
    {
        Array.Clear(_samples);
        _index = 0;
    }

    public void Add(ulong time, float position)
    {
        _index = (_index + 1) % HistorySize;
        _samples[_index] = (time, position);
    }

    /// <summary>Repeats a stationary event without advancing its timestamp.</summary>
    public void RepeatLast()
    {
        if (_samples[_index] is { } last) Add(last.Time, last.Position);
    }

    /// <summary>
    /// Estimates at the last sample. For a pointer release, supply the up timestamp
    /// to apply the extra stopped-pointer check from PlatformVelocityTracker.kt.
    /// </summary>
    public float Calculate(ulong? releaseTime = null)
    {
        if (_samples[_index] is not { } newest ||
            releaseTime is { } up && up - newest.Time > StoppedMillis) return 0;

        Span<float> time = stackalloc float[HistorySize];
        Span<float> position = stackalloc float[HistorySize];
        var count = 0;
        var previous = newest.Time;
        for (var i = 0; i < HistorySize; i++)
        {
            if (_samples[(_index - i + HistorySize) % HistorySize] is not { } sample) break;
            var age = newest.Time - sample.Time;
            if (age > HorizonMillis || previous - sample.Time > StoppedMillis) break;
            time[count] = -(float)age;
            position[count] = sample.Position;
            count++;
            previous = sample.Time;
        }

        // isVelocityTrackerMinSampleSizeFixEnabled permits a linear fit to two samples.
        if (count < 2) return 0;
        var velocity = FitSlope(time[..count], position[..count]) * 1000;
        return float.IsNaN(velocity) ? 0 : Math.Clamp(velocity, -float.MaxValue, float.MaxValue);
    }

    // polyFitLeastSquares, degree 2, unit weights. Keep the Float operation order.
    private static float FitSlope(ReadOnlySpan<float> time, ReadOnlySpan<float> position)
    {
        var m = time.Length;
        var n = Math.Min(3, m);
        Span<float> a = stackalloc float[n * m];
        Span<float> q = stackalloc float[n * m];
        Span<float> r = stackalloc float[n * n];
        Span<float> coefficients = stackalloc float[n];

        a[..m].Fill(1);
        for (var i = 1; i < n; i++)
            for (var h = 0; h < m; h++)
                a[i * m + h] = a[(i - 1) * m + h] * time[h];

        // Columns of A and Q are contiguous. R is upper triangular, in row order.
        for (var j = 0; j < n; j++)
        {
            var w = q.Slice(j * m, m);
            a.Slice(j * m, m).CopyTo(w);
            for (var i = 0; i < j; i++)
            {
                var z = q.Slice(i * m, m);
                var projection = Dot(w, z);
                for (var h = 0; h < m; h++) w[h] -= projection * z[h];
            }
            var inverseNorm = 1f / Math.Max(MathF.Sqrt(Dot(w, w)), 1e-6f);
            for (var h = 0; h < m; h++) w[h] *= inverseNorm;
            for (var i = j; i < n; i++) r[j * n + i] = Dot(w, a.Slice(i * m, m));
        }

        // Solve R B = Qt Y. The first derivative at the newest sample (time 0) is B[1].
        for (var i = n - 1; i >= 0; i--)
        {
            var value = Dot(q.Slice(i * m, m), position);
            for (var j = n - 1; j > i; j--) value -= r[i * n + j] * coefficients[j];
            coefficients[i] = value / r[i * n + i];
        }
        return coefficients[1];

        static float Dot(ReadOnlySpan<float> left, ReadOnlySpan<float> right)
        {
            var sum = 0f;
            for (var h = 0; h < left.Length; h++) sum += left[h] * right[h];
            return sum;
        }
    }
}
