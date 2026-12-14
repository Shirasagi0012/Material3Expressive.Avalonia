using System.Collections.Frozen;
using Avalonia;
using Avalonia.Styling;
using Material3Expressive.Foundation.Tokens;
using static Material3Expressive.Tokens.MaterialTokens;

namespace Material3Expressive.Components;

public sealed class PrimitiveLayoutTokenSource : ITokenSource
{
    private static readonly FrozenDictionary<MaterialTokenKey, object> Values = new Dictionary<MaterialTokenKey, object>
    {
        [Comp.Notification.StackMargin] = new Thickness(16),
        [Comp.Notification.CardSpacing] = 8d,
        [Comp.Notification.CardWidth] = 350d,
        [Comp.Notification.ContentPadding] = new Thickness(14, 10),
        [Comp.Notification.ContentMinHeight] = 60d,
        [Comp.Notification.MessageSpacing] = 4d,
        [Comp.Notification.CloseButtonMargin] = new Thickness(0, 4, 4, 0),
        [Comp.PipsPager.ItemSize] = 24d,
        [Comp.PipsPager.DotSize] = 6d,
        [Comp.PipsPager.SelectedDotSize] = 10d,
        [Comp.NativePage.DrawerLength] = 320d,
        [Comp.NativePage.DrawerToggleSize] = 48d,
        [Comp.NativePage.BackButtonPadding] = new Thickness(8, 0),
        [Comp.NativePage.TitleMargin] = new Thickness(12, 0),
    }.ToFrozenDictionary();

    public bool TryGetToken(MaterialTokenKey key, ThemeVariant? theme, out object value) => Values.TryGetValue(key, out value!);
    public event EventHandler? Changed { add { } remove { } }
}
