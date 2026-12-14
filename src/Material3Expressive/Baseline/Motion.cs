using System.Collections.Frozen;
using Avalonia.Styling;
using Material3Expressive.Foundation.Motion;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;
using Expressive = Material3Expressive.Foundation.Motion.MotionScheme.Expressive;
using Spring = Material3Expressive.Tokens.MaterialTokens.Sys.Motion.Spring;

namespace Material3Expressive.Baseline;

/// <summary>
/// Material durations and springs. Each composed spec reads both scalar tokens at the
/// consumer so a nearer override can replace either input without replacing the other.
/// </summary>
public class MotionTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Defaults = Build(standard: false);
    private readonly FrozenDictionary<MaterialTokenKey, object> _values;

    /// <summary>Uses the Expressive motion scheme.</summary>
    public MotionTokenSource() : this(Defaults) { }

    /// <summary>Immutable source for the Standard motion scheme. Can be shared by resource scopes.</summary>
    public static MotionTokenSource Standard { get; } = new(Build(standard: true));

    private MotionTokenSource(FrozenDictionary<MaterialTokenKey, object> values) => _values = values;

    private static FrozenDictionary<MaterialTokenKey, object> Build(bool standard)
    {
        var values = new Dictionary<MaterialTokenKey, object>
        {
            [Sys.Motion.Duration.Short1] = TimeSpan.FromMilliseconds(50),
            [Sys.Motion.Duration.Short2] = TimeSpan.FromMilliseconds(100),
            [Sys.Motion.Duration.Short3] = TimeSpan.FromMilliseconds(150),
            [Sys.Motion.Duration.Short4] = TimeSpan.FromMilliseconds(200),
            [Sys.Motion.Duration.Medium1] = TimeSpan.FromMilliseconds(250),
            [Sys.Motion.Duration.Medium2] = TimeSpan.FromMilliseconds(300),
            [Sys.Motion.Duration.Medium3] = TimeSpan.FromMilliseconds(350),
            [Sys.Motion.Duration.Medium4] = TimeSpan.FromMilliseconds(400),
            [Sys.Motion.Duration.Long1] = TimeSpan.FromMilliseconds(450),
            [Sys.Motion.Duration.Long2] = TimeSpan.FromMilliseconds(500),
            [Sys.Motion.Duration.Long3] = TimeSpan.FromMilliseconds(550),
            [Sys.Motion.Duration.Long4] = TimeSpan.FromMilliseconds(600),
            [Sys.Motion.Duration.ExtraLong1] = TimeSpan.FromMilliseconds(700),
            [Sys.Motion.Duration.ExtraLong2] = TimeSpan.FromMilliseconds(800),
            [Sys.Motion.Duration.ExtraLong3] = TimeSpan.FromMilliseconds(900),
            [Sys.Motion.Duration.ExtraLong4] = TimeSpan.FromMilliseconds(1000),
        };

        Add(Spring.SpatialDefault, Spring.SpatialDefaultDamping, Spring.SpatialDefaultStiffness,
            standard ? MotionScheme.Standard.DefaultSpatial : Expressive.DefaultSpatial);
        Add(Spring.SpatialFast, Spring.SpatialFastDamping, Spring.SpatialFastStiffness,
            standard ? MotionScheme.Standard.FastSpatial : Expressive.FastSpatial);
        Add(Spring.SpatialSlow, Spring.SpatialSlowDamping, Spring.SpatialSlowStiffness,
            standard ? MotionScheme.Standard.SlowSpatial : Expressive.SlowSpatial);
        Add(Spring.EffectsDefault, Spring.EffectsDefaultDamping, Spring.EffectsDefaultStiffness,
            standard ? MotionScheme.Standard.DefaultEffects : Expressive.DefaultEffects);
        Add(Spring.EffectsFast, Spring.EffectsFastDamping, Spring.EffectsFastStiffness,
            standard ? MotionScheme.Standard.FastEffects : Expressive.FastEffects);
        Add(Spring.EffectsSlow, Spring.EffectsSlowDamping, Spring.EffectsSlowStiffness,
            standard ? MotionScheme.Standard.SlowEffects : Expressive.SlowEffects);
        return values.ToFrozenDictionary();

        void Add(MaterialTokenKey<SpringSpec> key, MaterialTokenKey<double> damping,
            MaterialTokenKey<double> stiffness, SpringSpec spec)
        {
            values.Add(damping, spec.DampingRatio);
            values.Add(stiffness, spec.Stiffness);
            values.Add(key, new SpringSpecRef(damping, stiffness));
        }
    }

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) =>
        _values.TryGetValue(key, out value!);

    // Immutable baseline: the table never changes, so the event is a documented no-op.
    public event EventHandler? Changed { add { } remove { } }
}
