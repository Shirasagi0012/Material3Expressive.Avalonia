using ControlCatalog.Models;
using ControlCatalog.Pages.Expressive;
using ControlCatalog.Pages.Shared;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private const string TextFieldPageId = "textfield";
    private const string SecureTextFieldPageId = "secure-textfield";
    private const string SliderPageId = "slider";
    private const string ScrollViewportPageId = "scroll-viewport";
    private const string TabRowPageId = "tab-row";
    private const string MenuPageId = "menu";
    private const string TooltipPageId = "tooltip";
    private const string ProgressIndicatorPageId = "progress-indicator";

    private CatalogChapter ExpressiveChapter() =>
        new(
            Id: "expressive",
            RailLabel: "Material 3",
            Title: "Material 3 Controls",
            Subtitle: "Dedicated m3: controls ported from Compose",
            Icon: MaterialSymbolCodepoint.Star,
            ArtworkKind: HeroArtworkKind.Expressive,
            Groups:
            [
                new("m3.actions", "Actions",
                [
                    Page(new("m3.icon-button", "icon-button", "IconButton", "Icon buttons and toggle buttons"),
                        "Use a symbol for a compact action or toggle.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/IconButton/README.md", _ => new IconButtonPage()),
                    Page(new("m3.split-button", "split-button", "SplitButton", "Primary and secondary action pair"),
                        "Pair a frequent action with related options.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/SplitButton/README.md", _ => new SplitButtonPage()),
                    Page(new("m3.button-group", "button-group", "ButtonGroup", "Expressive press-expanding groups"),
                        "Keep related actions together as space changes.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ButtonGroup/README.md", _ => new ButtonGroupPage()),
                    Page(new("m3.segmented-button", "segmented-button", "SegmentedButton", "Single- and multi-select segments"),
                        "Choose from a small set of related options.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/SegmentedButton/README.md", _ => new SegmentedButtonPage()),
                    Page(new("m3.fab", "fab", "FloatingActionButton", "FAB, Extended FAB, and FAB Menu",
                        SearchKeywords: ["fab"]),
                        "Keep a primary action within reach.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/FloatingActionButton/README.md", _ => new FloatingActionButtonPage()),
                    Page(new("m3.floating-toolbar", "floating-toolbar", "FloatingToolbar", "Floating action toolbar"),
                        "Group contextual actions in a floating toolbar.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/FloatingToolbar/README.md", _ => new FloatingToolbarPage()),
                    Page(new("m3.chip", "chip", "Chip", "Assist, suggestion, filter, and input chips"),
                        "Represent a choice or action in a compact label.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Chip/README.md", _ => new ChipPage())
                ]),
                new("m3.inputs", "Inputs & Pickers",
                [
                    Page(new("m3.state-textfield", TextFieldPageId, "StateTextField", "Shared draft, transformations, and undo", AnchorId: "state-textfield", IsSharedEntry: true,
                        SearchKeywords: ["textfield", "state", "transformation"]),
                        "Edit text directly or share a draft between fields.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/TextField/README.md", _ => new TextFieldPage(),
                        title: "TextField",
                        dualEntryGuide: "Use native TextBox for standard bindings. Use m3:StateTextField for shared drafts, input/output transformations, or undo snapshots."),
                    Page(new("m3.secure-textfield", SecureTextFieldPageId, "SecureTextField", "Secure password input", AnchorId: "secure-textfield", IsSharedEntry: true,
                        SearchKeywords: ["password"]),
                        "Choose how password input is displayed and edited.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/SecureTextField/README.md", _ => new SecureTextFieldPage(),
                        dualEntryGuide: "Use TextBox to mask a password. Use m3:SecureTextField to restrict copying and briefly reveal newly typed characters."),
                    Page(new("m3.exposed-dropdown", "exposed-dropdown", "ExposedDropdownMenu", "Field-anchored controlled menu",
                        SearchKeywords: ["dropdown", "combobox"]),
                        "Choose from suggestions anchored to an input field.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ExposedDropdownMenu/README.md", _ => new ExposedDropdownMenuPage()),
                    Page(new("m3.range-slider", SliderPageId, "RangeSlider", "Dual-thumb range slider", AnchorId: "range-slider", IsSharedEntry: true,
                        SearchKeywords: ["slider", "range"]),
                        "Select a value or an interval along a track.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Slider/README.md", _ => new SliderPage(),
                        title: "Slider",
                        dualEntryGuide: "Use native Slider for single values. Use m3:RangeSlider for dual-thumb ranges and state snapshots."),
                    Page(new("m3.scroll-field", "scroll-field", "ScrollField", "Snapping wheel field"),
                        "Scroll through discrete values that snap into place.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ScrollField/README.md", _ => new ScrollFieldPage()),
                    Page(new("m3.date-picker", "m3-date-picker", "DatePicker / DateRangePicker", "Calendar and range pickers"),
                        "Select a date or range for a reservation.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/DatePicker/README.md", _ => new DatePickerPage(),
                        title: "DatePicker"),
                    Page(new("m3.time-picker", "m3-time-picker", "TimePicker", "Dial, input, and wheel time pickers"),
                        "Set a time by pointing, typing or scrolling.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/TimePicker/README.md", _ => new TimePickerPage())
                ]),
                new("m3.content", "Content & Viewports",
                [
                    Page(new("m3.surface", "surface", "MaterialSurface", "Surfaces, shadows, and shapes"),
                        "Give content a shaped surface with adjustable elevation.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Surface/README.md", _ => new SurfacePage()),
                    Page(new("m3.card", "card", "Card", "Filled, elevated, and outlined cards"),
                        "Keep related content and actions together.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Card/README.md", _ => new CardPage()),
                    Page(new("m3.list-item", "list-item", "ListItem", "Standard and segmented list rows"),
                        "Arrange related information into scannable rows.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ListItem/README.md", _ => new ListItemPage()),
                    Page(new("m3.text", "text", "MaterialTextBlock / TextLinkHost", "Auto-sizing text and inline links"),
                        "Fit text to its space and embed actions in prose.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Text/README.md", _ => new TextPage(),
                        title: "Text"),
                    Page(new("m3.icon", "icon", "MaterialIcon / MaterialSymbol", "Tinted icons and variable symbols"),
                        "Use a symbol or a tinted image inside a component.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Icon/README.md", _ => new IconPage(),
                        title: "Icon"),
                    Page(new("m3.badge", "badge", "Badge", "Dot and numeric badges"),
                        "Attach a small status or count to another element.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Badge/README.md", _ => new BadgePage()),
                    Page(new("m3.carousel", "carousel", "Carousel", "Multi-aspect and keyline carousels"),
                        "Browse a collection by moving between items.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Carousel/README.md", _ => new CarouselPage()),
                    Page(new("m3.swipe-to-dismiss", "swipe-to-dismiss", "SwipeToDismissBox", "Directional swipe dismissal"),
                        "Reveal a message action by swiping horizontally.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/SwipeToDismissBox/README.md", _ => new SwipeToDismissPage()),
                    Page(new("m3.pull-to-refresh", "pull-to-refresh", "PullToRefreshBox", "Pull to refresh scrolling content"),
                        "Pull a scrolling view to request fresh content.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/PullToRefresh/README.md", _ => new PullToRefreshPage(),
                        title: "PullToRefresh"),
                    Page(new("m3.drag-handle", "drag-handle", "VerticalDragHandle", "Vertical pane drag handle"),
                        "Give a draggable boundary a visible grip.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/DragHandle/README.md", _ => new DragHandlePage(),
                        title: "DragHandle"),
                    Page(new("m3.scroll-view", ScrollViewportPageId, "ScrollView", "2D zoomable viewport", AnchorId: "scroll-view", IsSharedEntry: true),
                        "Explore content beyond the visible viewport.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ScrollViewer/README.md", _ => new ScrollViewportPage(),
                        title: "Scroll Viewport",
                        dualEntryGuide: "Use ScrollViewer for scrolling content. Use SmoothScroll’s ScrollView when users also need to pan and zoom."),
                    Page(new("m3.tab-row", TabRowPageId, "TabRow", "Primary and secondary tab rows", AnchorId: "material-tab-row", IsSharedEntry: true),
                        "Switch between related views with tabs.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/TabRow/README.md", _ => new TabRowPage(),
                        dualEntryGuide: "Use TabControl to switch content with its tabs. Use m3:TabRow when the application owns the content and selection.")
                ]),
                new("m3.feedback", "Menus & Feedback",
                [
                    Page(new("m3.dropdown-menu", MenuPageId, "DropdownMenuPopup", "Controlled grouped popup menu", AnchorId: "dropdown-menu", IsSharedEntry: true),
                        "Present related commands in a menu.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Menu/README.md", _ => new MenuPage(),
                        title: "Menu",
                        dualEntryGuide: "Use Menu or MenuFlyout for desktop commands. Use m3:DropdownMenuPopup with m3:DropdownMenuGroup for grouped Expressive menus."),
                    Page(new("m3.alert-dialog", "alert-dialog", "AlertDialog", "Modal confirmation dialog"),
                        "Ask for a decision before carrying out an action.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/AlertDialog/README.md", _ => new AlertDialogPage()),
                    Page(new("m3.tooltip-box", TooltipPageId, "TooltipBox / TooltipLabel", "Rich tooltips and interaction labels", AnchorId: "tooltip-box", IsSharedEntry: true),
                        "Give an action a short explanation.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Tooltip/README.md", _ => new TooltipPage(),
                        title: "Tooltip",
                        dualEntryGuide: "Use ToolTip.Tip for a short hint. Use m3:TooltipBox for rich content or m3:TooltipLabel for shared interaction feedback."),
                    Page(new("m3.snackbar", "snackbar", "Snackbar", "Queued transient snackbars"),
                        "Acknowledge an action and offer a brief chance to undo it.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/Snackbar/README.md", _ => new SnackbarPage()),
                    Page(new("m3.progress-indicator", ProgressIndicatorPageId, "ProgressIndicator", "Linear, circular, and wavy progress", AnchorId: "material-indicators", IsSharedEntry: true),
                        "Communicate progress while work is underway.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/ProgressIndicator/README.md", _ => new ProgressIndicatorPage(),
                        dualEntryGuide: "Use ProgressBar for native progress bindings. Use Material indicators for circular tracks or wave motion."),
                    Page(new("m3.loading-indicator", "loading-indicator", "LoadingIndicator", "Morphing polygon loader"),
                        "Signal ongoing work with a shape that changes over time.", HeroArtworkKind.Expressive,
                        "src/Material3Expressive/Components/LoadingIndicator/README.md", _ => new LoadingIndicatorPage())
                ])
            ]);
}
