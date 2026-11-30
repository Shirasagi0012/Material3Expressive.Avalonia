using System.Collections.Specialized;
using System.Runtime.CompilerServices;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Metadata;
using Avalonia.Styling;

namespace Material3Expressive.Foundation.Tokens;

public class MaterialResource : ResourceProvider
{
    private Dictionary<CacheKey, object>? _sourceValues;

    public MaterialResource()
    {
        Children.CollectionChanged += OnChildrenChanged;
    }

    public override bool TryGetResource(object key, ThemeVariant? theme, out object? value)
    {
        if (key is not MaterialTokenKey tokenKey)
        {
            value = null;
            return false;
        }

        var cacheKey = new CacheKey(tokenKey, theme);
        if (_sourceValues is not null && _sourceValues.TryGetValue(cacheKey, out value))
            return true;

        for (var index = Children.Count - 1; index >= 0; index--)
        {
            var source = Children[index];
            if (source.TryGetToken(tokenKey, theme, out var sourceValue))
            {
                _sourceValues ??= new();
                _sourceValues[cacheKey] = sourceValue;
                value = sourceValue;
                return true;
            }
        }

        value = null;
        return false;
    }

    public override bool HasResources => Children.Count != 0;

    [Content]
    public AvaloniaList<ITokenSource> Children { get; } = new()
    {
        ResetBehavior = ResetBehavior.Remove,
    };

    private void OnChildrenChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        UpdateSourceSubscriptions(e);
        InvalidateSourceValues();
    }

    private void UpdateSourceSubscriptions(NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is { })
        {
            foreach (var item in e.OldItems)
            {
                if (item is ITokenSource source)
                    source.Changed -= OnSourceChanged;
            }
        }

        if (e.NewItems is { })
        {
            foreach (var item in e.NewItems)
            {
                if (item is ITokenSource source)
                    source.Changed += OnSourceChanged;
            }
        }
    }

    private void OnSourceChanged(object? sender, EventArgs e) => InvalidateSourceValues();

    private void InvalidateSourceValues()
    {
        _sourceValues?.Clear();
        RaiseResourcesChanged();
    }

    // ThemeVariant equality ignores InheritVariant, which can affect the source's answer.
    private readonly record struct CacheKey(MaterialTokenKey Token, ThemeVariant? Theme)
    {
        public bool Equals(CacheKey other) =>
            ReferenceEquals(Token, other.Token) && ReferenceEquals(Theme, other.Theme);

        public override int GetHashCode() =>
            HashCode.Combine(RuntimeHelpers.GetHashCode(Token), RuntimeHelpers.GetHashCode(Theme));
    }
}
