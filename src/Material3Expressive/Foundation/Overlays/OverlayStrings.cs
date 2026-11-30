// These five accessibility strings are taken from the fixed Compose Multiplatform Core
// material3/l10n tables at a9e47e8aa04c95cfe572ab4297c770f3cbfb234e (Apache-2.0).
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Data.Converters;

namespace Material3Expressive.Foundation.Overlays;

internal static class OverlayStrings
{
    private static readonly MaterialTranslations Translations = new("Material3Expressive.Foundation.Overlays.OverlayStrings.json");

    public static readonly FuncValueConverter<object?, string> LocalizedSnackbarDismiss = new(_ => Get("SnackbarDismiss"));

    internal static string Get(string key) => Translations.Get(key);

    internal static string PaneName(string? presenterName, string? declarationName, string key) =>
        !string.IsNullOrEmpty(presenterName) ? presenterName :
        !string.IsNullOrEmpty(declarationName) ? declarationName : Get(key);

    internal static void NotifyPaneNameChanged(Control presenter, string? oldPresenterName, string? oldDeclarationName, string key)
    {
        if (ControlAutomationPeer.FromElement(presenter) is not { } peer) return;
        // Match ControlAutomationPeer's normal LabeledBy handling before falling back to the declaration.
        if (string.IsNullOrWhiteSpace(oldPresenterName) && peer.GetLabeledBy() is { } label)
            oldPresenterName = label.GetName();
        var previous = PaneName(oldPresenterName, oldDeclarationName, key);
        var current = peer.GetName();
        if (previous != current) peer.RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, previous, current);
    }
}
