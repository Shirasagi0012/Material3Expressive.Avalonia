using ControlCatalog.Models;
using ControlCatalog.Pages.Native;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private const string ButtonPageId = "button";

    private CatalogNavGroup NativeActions() =>
        new("native.actions", "Actions",
        [
            Page(new("native.button", ButtonPageId, "Button", "Theme variants, sizes, and shapes",
                SearchKeywords: ["filled", "tonal", "outlined", "elevated"]),
                "Native Avalonia buttons with Material themes, sizes, shapes, and feedback.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/Button/README.md", _ => new ButtonPage()),
            new("native.repeat-button", ButtonPageId, "RepeatButton", "Press-and-hold repeating button", AnchorId: "native-derived-buttons",
                SearchKeywords: ["repeat"]),
            new("native.hyperlink-button", ButtonPageId, "HyperlinkButton", "Underlined navigation button", AnchorId: "native-derived-buttons",
                SearchKeywords: ["link", "uri"]),
            new("native.dropdown-button", ButtonPageId, "DropDownButton", "Flyout trigger button", AnchorId: "native-derived-buttons",
                SearchKeywords: ["dropdown", "flyout"]),
            new("native.split-button", ButtonPageId, "SplitButton", "Primary action with a flyout", AnchorId: "native-split-button",
                SearchKeywords: ["split", "flyout"]),
            Page(new("native.toggle-button", "toggle-button", "ToggleButton", "Native toggle button"),
                "Keep an action selected between presses.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/ToggleButton/README.md", _ => new ToggleButtonPage()),
            Page(new("native.command-bar", "command-bar", "CommandBar", "Toolbar and overflow commands"),
                "Keep frequent commands within reach as the toolbar narrows.", HeroArtworkKind.Native,
                "src/Material3Expressive/Components/CommandBar/README.md", _ => new CommandBarPage())
        ]);
}
