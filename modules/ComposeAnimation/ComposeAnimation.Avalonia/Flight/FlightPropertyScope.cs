using Avalonia;
using Avalonia.Data;
using Avalonia.Layout;
using Avalonia.Media;

namespace ComposeAnimation;

/// <summary>
/// Manages all <see cref="BindingPriority.Animation"/> property contributions for a single
/// <see cref="Flight"/> session. Guarantees one binding per (visual, property) pair (Decision 22),
/// per-frame staging reset for order-independent <see cref="Flight.Seek"/>, and unconditional
/// revocation on disposal or scope termination.
/// </summary>
internal sealed class FlightPropertyScope : IDisposable
{
    private static readonly RelativePoint ZeroOrigin = new(0, 0, RelativeUnit.Absolute);

    private readonly Dictionary<Visual, TransformSlot> _transformSlots = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(AvaloniaObject Target, AvaloniaProperty Property), IPropertySlot> _propertySlots = new();
    private readonly HashSet<Visual> _layoutSizedVisuals = new(ReferenceEqualityComparer.Instance);
    private readonly List<OpacitySlot> _opacityList = [];
    private readonly List<TransformSlot> _transformList = [];
    private readonly List<IPropertySlot> _propertyList = [];
    private bool _disposed;

    internal int TransformCount => _transformList.Count;

    internal bool OwnsTransform(Visual visual) => _transformSlots.ContainsKey(visual);

    internal bool OwnsLayoutSize(Visual visual) => _layoutSizedVisuals.Contains(visual);

    internal OpacitySlot AddOpacity(Visual visual, double defaultFrameValue = 1, FlightAlongsideContext? owner = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var slot = new OpacitySlot(visual, defaultFrameValue, owner);
        _opacityList.Add(slot);
        return slot;
    }

    // Setup only. Every connection layer, including the in-place original of a snapshot,
    // reserves opacity before any Alongside setup can run.
    private OpacitySlot? FindOpacity(Visual visual)
    {
        foreach (var slot in _opacityList)
            if (ReferenceEquals(slot.Visual, visual)) return slot;
        return null;
    }

    internal OpacitySlot AcquireAlongsideOpacity(Visual visual, FlightAlongsideContext owner)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var existing = FindOpacity(visual);
        if (existing is null) return AddOpacity(visual, visual.Opacity, owner);
        if (existing.Owner != owner)
            throw new InvalidOperationException($"Opacity of '{visual.GetType().Name}' is already controlled by this Flight.");
        return existing;
    }

    internal TransformSlot AcquireHostTransform(Visual visual)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_transformSlots.ContainsKey(visual))
            throw new InvalidOperationException(
                $"Visual '{visual.GetType().Name}' already has a Flight transform controller in this session.");

        var slot = new TransformSlot(visual, owner: null, originOverride: ZeroOrigin);
        _transformSlots.Add(visual, slot);
        _transformList.Add(slot);
        return slot;
    }

    internal TransformSlot AcquireRelativeTransform(Visual visual, RelativePoint? originOverride, FlightAlongsideContext owner)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (FindOpacity(visual) is { Owner: null })
            throw new InvalidOperationException("Alongside cannot transform an endpoint or overlay layer.");
        if (_transformSlots.TryGetValue(visual, out var existing))
        {
            if (existing.Owner != owner)
                throw new InvalidOperationException(
                    $"Transform of '{visual.GetType().Name}' is already controlled by this Flight.");
            if (existing.OriginOverride != originOverride)
                throw new InvalidOperationException(
                    $"Visual '{visual.GetType().Name}' already has a RelativeTransform with a different transform origin.");
            return existing;
        }

        var slot = new TransformSlot(visual, owner, originOverride);
        _transformSlots.Add(visual, slot);
        _transformList.Add(slot);
        return slot;
    }

    internal PropertySlot<T> AcquireProperty<T>(AvaloniaObject target, StyledProperty<T> property)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var key = (target, (AvaloniaProperty)property);
        if (_propertySlots.TryGetValue(key, out var existing))
            return (PropertySlot<T>)existing;

        var slot = new PropertySlot<T>(target, property, target.GetValue(property));
        _propertySlots.Add(key, slot);
        _propertyList.Add(slot);

        if (target is Visual visual &&
            (ReferenceEquals(property, Layoutable.WidthProperty) ||
             ReferenceEquals(property, Layoutable.HeightProperty)))
        {
            _layoutSizedVisuals.Add(visual);
        }

        return slot;
    }

    internal void ResetForFrame()
    {
        for (var i = 0; i < _opacityList.Count; i++)
            _opacityList[i].ResetForFrame();
        for (var i = 0; i < _transformList.Count; i++)
            _transformList[i].ResetForFrame();
        for (var i = 0; i < _propertyList.Count; i++)
            _propertyList[i].ResetForFrame();
    }

    internal void CommitFrame()
    {
        if (_disposed) return;
        for (var i = 0; i < _opacityList.Count; i++)
            _opacityList[i].Commit();
        for (var i = 0; i < _transformList.Count; i++)
            _transformList[i].Commit();
        for (var i = 0; i < _propertyList.Count; i++)
            _propertyList[i].Commit();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;

        for (var i = _propertyList.Count - 1; i >= 0; i--)
            _propertyList[i].Dispose();
        for (var i = _transformList.Count - 1; i >= 0; i--)
            _transformList[i].Dispose();
        for (var i = _opacityList.Count - 1; i >= 0; i--)
            _opacityList[i].Dispose();

        _propertyList.Clear();
        _propertySlots.Clear();
        _layoutSizedVisuals.Clear();
        _transformList.Clear();
        _opacityList.Clear();
        _transformSlots.Clear();
    }

    internal static double ClampOpacity(double value)
    {
        if (double.IsNaN(value)) return 0;
        return Math.Clamp(value, 0, 1);
    }

    // Bind can synchronously raise a property notification that disposes the session.
    // Each slot must revoke the returned handle if teardown ran before Bind returned.
    internal sealed class OpacitySlot : IDisposable
    {
        internal Visual Visual { get; }
        internal FlightAlongsideContext? Owner { get; }
        private AnimationSampleObservable<double>? _observable;
        private IDisposable? _binding;
        private double _stagedValue;
        private double _committedValue;
        private bool _disposed;

        internal OpacitySlot(Visual visual, double defaultFrameValue, FlightAlongsideContext? owner)
        {
            Visual = visual;
            Owner = owner;
            DefaultFrameValue = defaultFrameValue;
            _stagedValue = defaultFrameValue;
        }

        private double DefaultFrameValue { get; }

        internal double Value
        {
            get => _stagedValue;
            set => _stagedValue = ClampOpacity(value);
        }

        internal void ResetForFrame() => _stagedValue = DefaultFrameValue;

        internal void Commit()
        {
            if (_disposed) return;
            var value = _stagedValue;
            if (_binding is null)
            {
                _observable = new AnimationSampleObservable<double>(value);
                var binding = Visual.Bind(Visual.OpacityProperty, _observable, BindingPriority.Animation);
                if (_disposed)
                {
                    binding.Dispose();
                    return;
                }
                _binding = binding;
                _committedValue = value;
                return;
            }

            if (BitConverter.DoubleToInt64Bits(_committedValue) != BitConverter.DoubleToInt64Bits(value))
            {
                _committedValue = value;
                _observable!.Publish(value);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _binding?.Dispose();
            _binding = null;
            _observable = null;
        }
    }

    internal sealed class TransformSlot : IDisposable
    {
        private readonly Visual _visual;
        private readonly MatrixTransform _transform = new();
        private AnimationSampleObservable<ITransform?>? _transformObservable;
        private AnimationSampleObservable<RelativePoint>? _originObservable;
        private IDisposable? _transformBinding;
        private IDisposable? _originBinding;
        private Matrix _stagedMatrix = Matrix.Identity;
        private Matrix _committedMatrix = Matrix.Identity;
        private bool _disposed;

        internal TransformSlot(Visual visual, FlightAlongsideContext? owner, RelativePoint? originOverride)
        {
            _visual = visual;
            Owner = owner;
            OriginOverride = originOverride;
        }

        internal FlightAlongsideContext? Owner { get; }
        internal RelativePoint? OriginOverride { get; }

        internal Matrix Matrix
        {
            get => _stagedMatrix;
            set => _stagedMatrix = ValidateMatrix(value);
        }

        internal void ResetForFrame() => _stagedMatrix = Matrix.Identity;

        internal void Commit()
        {
            if (_disposed) return;
            var matrix = _stagedMatrix;
            if (_transformBinding is null)
            {
                _transform.Matrix = matrix;
                _committedMatrix = matrix;

                if (OriginOverride is { } origin)
                {
                    _originObservable = new AnimationSampleObservable<RelativePoint>(origin);
                    var originBinding = _visual.Bind(
                        Visual.RenderTransformOriginProperty,
                        _originObservable,
                        BindingPriority.Animation);
                    if (_disposed)
                    {
                        originBinding.Dispose();
                        return;
                    }
                    _originBinding = originBinding;
                }

                _transformObservable = new AnimationSampleObservable<ITransform?>(_transform);
                var transformBinding = _visual.Bind(
                    Visual.RenderTransformProperty,
                    _transformObservable,
                    BindingPriority.Animation);
                if (_disposed)
                {
                    transformBinding.Dispose();
                    return;
                }
                _transformBinding = transformBinding;
                return;
            }

            if (_committedMatrix != matrix)
            {
                _committedMatrix = matrix;
                // Mutating MatrixTransform.Matrix raises Transform.Changed without allocating per frame.
                _transform.Matrix = matrix;
            }
        }

        public void Dispose()
        {
            _disposed = true;
            try { _transformBinding?.Dispose(); }
            finally
            {
                _transformBinding = null;
                _transformObservable = null;
                _originBinding?.Dispose();
                _originBinding = null;
                _originObservable = null;
            }
        }

        private static Matrix ValidateMatrix(Matrix matrix)
        {
            if (!double.IsFinite(matrix.M11) || !double.IsFinite(matrix.M12) || !double.IsFinite(matrix.M13) ||
                !double.IsFinite(matrix.M21) || !double.IsFinite(matrix.M22) || !double.IsFinite(matrix.M23) ||
                !double.IsFinite(matrix.M31) || !double.IsFinite(matrix.M32) || !double.IsFinite(matrix.M33))
            {
                throw new ArgumentException("Flight transform matrix must contain only finite values.", nameof(matrix));
            }

            return matrix;
        }
    }

    internal interface IPropertySlot : IDisposable
    {
        void ResetForFrame();
        void Commit();
    }

    internal sealed class PropertySlot<T> : IPropertySlot
    {
        private readonly AvaloniaObject _target;
        private readonly StyledProperty<T> _property;
        private readonly T _defaultValue;
        private AnimationSampleObservable<T>? _observable;
        private IDisposable? _binding;
        private T _stagedValue;
        private T _committedValue;
        private bool _disposed;

        internal PropertySlot(AvaloniaObject target, StyledProperty<T> property, T defaultValue)
        {
            _target = target;
            _property = property;
            _defaultValue = defaultValue;
            _stagedValue = defaultValue;
            _committedValue = defaultValue;
        }

        internal T Value
        {
            get => _stagedValue;
            set => _stagedValue = value;
        }

        public void ResetForFrame() => _stagedValue = _defaultValue;

        public void Commit()
        {
            if (_disposed) return;
            var value = _stagedValue;
            if (_binding is null)
            {
                _observable = new AnimationSampleObservable<T>(value);
                var binding = _target.Bind(_property, _observable, BindingPriority.Animation);
                if (_disposed)
                {
                    binding.Dispose();
                    return;
                }
                _binding = binding;
                _committedValue = value;
                return;
            }

            if (!EqualityComparer<T>.Default.Equals(_committedValue, value))
            {
                _committedValue = value;
                _observable!.Publish(value);
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _binding?.Dispose();
            _binding = null;
            _observable = null;
        }
    }
}
