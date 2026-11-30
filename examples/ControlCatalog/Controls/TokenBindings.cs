using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Material3Expressive.Foundation.Tokens;

namespace ControlCatalog.Controls;

internal static class TokenBindings
{
    private static readonly ConditionalWeakTable<Control, Dictionary<AvaloniaProperty, IDisposable>> ActiveBindings = new();

    public static void BindTokenBrush(
        this Control target,
        AvaloniaProperty<IBrush?> property,
        MaterialTokenKey<Color> token)
    {
        var map = ActiveBindings.GetOrCreateValue(target);
        if (map.TryGetValue(property, out var existing))
            existing.Dispose();

        map[property] = target.Bind(
            property,
            target.GetResourceObservable(token, static value => value switch
            {
                IBrush brush => brush,
                Color color => new SolidColorBrush(color),
                _ => null
            }));
    }

    public static void ClearTokenBrush(
        this Control target,
        AvaloniaProperty<IBrush?> property,
        IBrush? fallback = null)
    {
        if (ActiveBindings.TryGetValue(target, out var map) && map.Remove(property, out var existing))
            existing.Dispose();

        target.ClearValue(property);
        if (fallback is not null)
            target.SetValue(property, fallback);
    }
}
