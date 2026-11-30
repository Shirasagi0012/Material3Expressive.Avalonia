using Avalonia.Styling;

namespace Material3Expressive.Foundation.Tokens;

public interface ITokenSource
{
    bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value);

    /// <summary>
    /// Raise after changing the keys or values supplied for any theme.
    /// Consumers may reuse a successful lookup until this event.
    /// </summary>
    event EventHandler? Changed;
}

public static class TokenSourceExtensions
{
    static bool TryGetToken<TValue>(
        this ITokenSource @this,
        MaterialTokenKey<TValue> key,
        ThemeVariant? theme,
        out TValue value)
    {
        if ( @this.TryGetToken(key, theme, out var raw) && raw is TValue typed)
        {
            value = typed;
            return true;
        }

        value = default!;
        return false;
    }
}
