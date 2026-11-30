using ControlCatalog.Models;
using ControlCatalog.Pages.Foundation;
using ControlCatalog.Pages.Native;
using ControlCatalog.Pages.Overview;
using ControlCatalog.Pages.Scaffolds;
using ControlCatalog.Pages.Shared;
using MaterialSymbols;

namespace ControlCatalog.Services;

/// <summary>
/// Five-chapter catalog registry mapping sidebar EntryId -> canonical PageId,
/// allowing Native (Avalonia name) and Material 3 (m3: name) entries to share one page.
/// </summary>
public sealed class CatalogRegistry
{
    private readonly Dictionary<string, CatalogPageDefinition> _pages = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, (CatalogChapter Chapter, CatalogNavEntry Entry)> _entries = new(StringComparer.OrdinalIgnoreCase);

    public IReadOnlyList<CatalogChapter> Chapters { get; }

    public CatalogNavEntry DefaultEntry => _entries["overview.getting-started"].Entry;

    public CatalogRegistry()
    {
        RegisterPages();
        Chapters = BuildChapters();
        IndexEntries();
    }

    public CatalogPageDefinition GetPage(string pageId) =>
        _pages.TryGetValue(pageId, out var page)
            ? page
            : new CatalogPageDefinition(
                pageId,
                pageId,
                "Planned catalog entry.",
                HeroArtworkKind.Overview,
                [],
                null,
                null);

    public CatalogNavEntry? FindEntry(string? idOrPage)
    {
        if (string.IsNullOrWhiteSpace(idOrPage))
            return null;

        if (_entries.TryGetValue(idOrPage, out var exact))
            return exact.Entry;

        return _entries.Values
            .Select(v => v.Entry)
            .FirstOrDefault(e => string.Equals(e.PageId, idOrPage, StringComparison.OrdinalIgnoreCase));
    }

    public (CatalogChapter Chapter, CatalogNavEntry Entry)? FindEntryWithChapter(string entryId) =>
        _entries.TryGetValue(entryId, out var found) ? found : null;

    private void Register(CatalogPageDefinition page) => _pages[page.PageId] = page;

    private void RegisterPlanned(
        string pageId,
        string title,
        string subtitle,
        HeroArtworkKind artwork,
        string? docsPath,
        string? dualEntryGuide = null)
    {
        Register(new CatalogPageDefinition(
            pageId,
            title,
            subtitle,
            artwork,
            [],
            SourcePath: null,
            DocsPath: docsPath,
            CreateContent: null,
            CrossLinks: null,
            DualEntryGuide: dualEntryGuide));
    }

    private void RegisterPages()
    {
        // --- Implemented chapter sample pages ---

        Register(new CatalogPageDefinition(
            PageId: "getting-started",
            Title: "Material 3 Expressive",
            Subtitle: "Interactive component and capability guide for Avalonia.",
            ArtworkKind: HeroArtworkKind.Overview,
            KindBadges: [],
            SourcePath: "examples/ControlCatalog/Pages/Overview/GettingStartedPage.axaml",
            DocsPath: "docs/GETTING_STARTED.md",
            CreateContent: ctx => new GettingStartedPage(ctx)));

        Register(new CatalogPageDefinition(
            PageId: "button",
            Title: "Button",
            Subtitle: "Native Avalonia buttons with Material themes, sizes, shapes, and feedback.",
            ArtworkKind: HeroArtworkKind.Native,
            KindBadges: [],
            SourcePath: "examples/ControlCatalog/Pages/Native/ButtonPage.axaml",
            DocsPath: "src/Material3Expressive/Components/Button/README.md",
            CreateContent: _ => new ButtonPage()));

        Register(new CatalogPageDefinition(
            PageId: "textfield",
            Title: "TextField",
            Subtitle: "Native TextBox themes and stateful StateTextField editing.",
            ArtworkKind: HeroArtworkKind.Expressive,
            KindBadges: [],
            SourcePath: "examples/ControlCatalog/Pages/Shared/TextFieldPage.axaml",
            DocsPath: "src/Material3Expressive/Components/TextField/README.md",
            CreateContent: _ => new TextFieldPage(),
            DualEntryGuide: "Use native TextBox for standard bindings. Use m3:StateTextField for shared drafts, input/output transformations, or undo snapshots."));

        Register(new CatalogPageDefinition(
            PageId: "navigation-suite",
            Title: "NavigationSuite",
            Subtitle: "Adaptive navigation that switches layouts across window breakpoints.",
            ArtworkKind: HeroArtworkKind.Scaffold,
            KindBadges: [],
            SourcePath: "examples/ControlCatalog/Pages/Scaffolds/NavigationSuitePage.axaml",
            DocsPath: "src/Material3Expressive/Components/NavigationSuite/README.md",
            CreateContent: ctx => new NavigationSuitePage(ctx)));

        Register(new CatalogPageDefinition(
            PageId: "theme-color",
            Title: "Color & Density",
            Subtitle: "Dynamic ColorScheme generation and Compact density tokens.",
            ArtworkKind: HeroArtworkKind.Foundation,
            KindBadges: [],
            SourcePath: "examples/ControlCatalog/Pages/Foundation/ThemeAndColorPage.axaml",
            DocsPath: "docs/ARCHITECTURE.md",
            CreateContent: ctx => new ThemeAndColorPage(ctx)));

        // --- Planned skeleton entries ---

        // Chapter 2: Native Avalonia themes
        RegisterPlanned("toggle-button", "ToggleButton", "Native ToggleButton themes, sizes, and shape morphing.", HeroArtworkKind.Native, "src/Material3Expressive/Components/ToggleButton/README.md");
        RegisterPlanned("command-bar", "CommandBar", "Material theme for native toolbar and overflow commands.", HeroArtworkKind.Native, "src/Material3Expressive/Components/CommandBar/README.md");
        RegisterPlanned("combo-box", "ComboBox", "Native ComboBox with Material fields and Expressive dropdown menus.", HeroArtworkKind.Native, "src/Material3Expressive/Components/ComboBox/README.md");
        RegisterPlanned("numeric-up-down", "NumericUpDown", "Material themes for NumericUpDown and ButtonSpinner.", HeroArtworkKind.Native, "src/Material3Expressive/Components/NumericUpDown/README.md");
        RegisterPlanned("checkbox", "CheckBox", "Native CheckBox with tri-state and animated checkmarks.", HeroArtworkKind.Native, "src/Material3Expressive/Components/CheckBox/README.md");
        RegisterPlanned("radio-button", "RadioButton", "Native RadioButton with Material state layers and selection motion.", HeroArtworkKind.Native, "src/Material3Expressive/Components/RadioButton/README.md");
        RegisterPlanned("switch", "ToggleSwitch", "Native ToggleSwitch with thumb scaling and icon slots.", HeroArtworkKind.Native, "src/Material3Expressive/Components/Switch/README.md");
        RegisterPlanned("native-datetime-picker", "Native Pickers", "Material themes for native DatePicker, TimePicker, and CalendarDatePicker.", HeroArtworkKind.Native, "src/Material3Expressive/Components/DateTimePicker/README.md");
        RegisterPlanned("expander", "Expander", "Native Expander with Material container and collapse motion.", HeroArtworkKind.Native, "src/Material3Expressive/Components/Expander/README.md");
        RegisterPlanned("group-box", "GroupBox", "Material surface and header theme for native GroupBox.", HeroArtworkKind.Native, "src/Material3Expressive/Components/GroupBox/README.md");
        RegisterPlanned("divider", "Separator", "Material horizontal and vertical divider themes for native Separator.", HeroArtworkKind.Native, "src/Material3Expressive/Components/Divider/README.md");
        RegisterPlanned("primitives", "Primitives", "Material template overrides for GridSplitter, TableViewCell, and Window.", HeroArtworkKind.Native, "src/Material3Expressive/Components/Primitives/README.md");

        // Shared dual-entry pages
        RegisterPlanned("secure-textfield", "SecureTextField", "Password input with obfuscation modes and security boundaries.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/SecureTextField/README.md",
            "Use native TextBox for basic password styling. Use m3:SecureTextField for last-character reveal and clipboard/selection restrictions.");
        RegisterPlanned("slider", "Slider", "Native single-thumb Slider and dual-thumb RangeSlider.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Slider/README.md",
            "Use native Slider for single values. Use m3:RangeSlider for dual-thumb ranges and state snapshots.");
        RegisterPlanned("menu", "Menu", "Native MenuFlyout/MenuBar themes and controlled DropdownMenu.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Menu/README.md",
            "Use native MenuFlyout or MenuBar for standard desktop menus. Use m3:DropdownMenu for controlled expansion and Expressive group styling.");
        RegisterPlanned("tab-row", "TabRow", "Native TabControl theme and standalone Primary/Secondary TabRow.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/TabRow/README.md",
            "Use native TabControl for standard page switching. Use m3:PrimaryTabRow or SecondaryTabRow for custom indicators and scroll state.");
        RegisterPlanned("tooltip", "Tooltip", "Native ToolTip theme, TooltipBox overlays, and interactive TooltipLabel.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Tooltip/README.md",
            "Use native ToolTip.Tip for plain text hints. Use m3:TooltipBox or TooltipLabel for rich actions, carets, or shared interaction sources.");
        RegisterPlanned("progress-indicator", "ProgressIndicator", "Native ProgressBar theme and linear, circular, and wavy indicators.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ProgressIndicator/README.md",
            "Use native ProgressBar for standard horizontal bars. Use m3:ProgressIndicator for circular or Expressive wavy progress.");
        RegisterPlanned("scroll-viewport", "Scroll Viewport", "Native ScrollViewer/ScrollBar themes and zoomable ScrollView.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ScrollViewer/README.md",
            "Use native ScrollViewer for standard lists and pages. Use m3:ScrollView for 2D panning and zoom.");

        // Chapter 3: Material 3 dedicated components
        RegisterPlanned("icon-button", "IconButton", "Icon actions and controlled IconToggleButton variants.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/IconButton/README.md");
        RegisterPlanned("split-button", "SplitButton", "Primary action paired with a trailing menu or toggle button.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/SplitButton/README.md");
        RegisterPlanned("button-group", "ButtonGroup", "Expressive button groups with press expansion and overflow.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ButtonGroup/README.md");
        RegisterPlanned("segmented-button", "SegmentedButton", "Single- and multi-select segmented button rows.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/SegmentedButton/README.md");
        RegisterPlanned("fab", "FloatingActionButton", "Standard, extended, toggle, and menu FAB variants.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/FloatingActionButton/README.md");
        RegisterPlanned("floating-toolbar", "FloatingToolbar", "Horizontal and vertical floating toolbars with scroll collapse.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/FloatingToolbar/README.md");
        RegisterPlanned("chip", "Chip", "Assist, suggestion, filter, and input chips with shape morphing.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Chip/README.md");
        RegisterPlanned("exposed-dropdown", "ExposedDropdownMenu", "Controlled dropdown menu anchored to a text field.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ExposedDropdownMenu/README.md");
        RegisterPlanned("scroll-field", "ScrollField", "Snapping wheel picker for discrete values.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ScrollField/README.md");
        RegisterPlanned("m3-date-picker", "DatePicker", "Material calendar, range picker, input mode, and dialogs.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/DatePicker/README.md");
        RegisterPlanned("m3-time-picker", "TimePicker", "Clock dial, numeric input, wheel picker, and dialogs.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/TimePicker/README.md");
        RegisterPlanned("surface", "MaterialSurface", "Container with tonal elevation, shadows, shapes, and interactive variants.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Surface/README.md");
        RegisterPlanned("card", "Card", "Filled, elevated, and outlined cards with weighted column layouts.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Card/README.md");
        RegisterPlanned("list-item", "ListItem", "Standard list rows and Expressive segmented list items.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/ListItem/README.md");
        RegisterPlanned("text", "Text", "Auto-sizing MaterialTextBlock and inline TextLinkHost.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Text/README.md");
        RegisterPlanned("icon", "Icon", "Tinted image icons and variable-font MaterialSymbol.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Icon/README.md");
        RegisterPlanned("badge", "Badge", "Dot and counter badges anchored with BadgedBox.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Badge/README.md");
        RegisterPlanned("carousel", "Carousel", "Multi-aspect and keyline carousels with item masking.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Carousel/README.md");
        RegisterPlanned("swipe-to-dismiss", "SwipeToDismissBox", "Directional swipe gestures with background slots and confirmation.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/SwipeToDismissBox/README.md");
        RegisterPlanned("pull-to-refresh", "PullToRefresh", "Physics-driven pull-to-refresh container and morphing indicator.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/PullToRefresh/README.md");
        RegisterPlanned("drag-handle", "DragHandle", "Vertical pane handle with hover, press, and drag morphing.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/DragHandle/README.md");
        RegisterPlanned("alert-dialog", "AlertDialog", "In-window modal dialogs with controlled dismissal.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/AlertDialog/README.md");
        RegisterPlanned("snackbar", "Snackbar", "Queued transient messages with optional actions.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/Snackbar/README.md");
        RegisterPlanned("loading-indicator", "LoadingIndicator", "Morphing polygon loading indicator.", HeroArtworkKind.Expressive, "src/Material3Expressive/Components/LoadingIndicator/README.md");

        // Chapter 4: Scaffolds & adaptive layouts
        RegisterPlanned("window-size-class", "WindowSizeClass", "Breakpoint classification and adaptive posture info.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/WindowSizeClass/README.md");
        RegisterPlanned("pane-scaffold", "PaneScaffold", "Adaptive list-detail and supporting pane layouts.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/PaneScaffold/README.md");
        RegisterPlanned("navigation-bar", "NavigationBar", "Standard and short bottom navigation bars.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/NavigationBar/README.md");
        RegisterPlanned("navigation-rail", "NavigationRail", "Compact, expandable wide, and modal navigation rails.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/WideNavigationRail/README.md");
        RegisterPlanned("navigation-drawer", "NavigationDrawer", "Permanent, dismissible, and modal drawers with predictive back.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/NavigationDrawer/README.md");
        RegisterPlanned("scaffold", "Scaffold", "Top bar, bottom bar, FAB, snackbar, and insets coordination.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/Scaffold/README.md");
        RegisterPlanned("app-bar", "AppBar", "Top and bottom app bars with scroll collapse behaviors.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/AppBar/README.md");
        RegisterPlanned("bottom-sheet", "BottomSheet", "Modal, standard, and scaffold-hosted bottom sheets.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/BottomSheet/README.md");
        RegisterPlanned("search-bar", "SearchBar", "Docked, popup, full-screen, and app-bar search flows.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/SearchBar/README.md");
        RegisterPlanned("scrim", "Scrim", "Animated backdrop overlay for modal layers.", HeroArtworkKind.Scaffold, "src/Material3Expressive/Components/Scrim/README.md");

        // Chapter 5: Foundations
        RegisterPlanned("foundation-typography", "Typography", "Type roles, inheritance, and emphasized styles.", HeroArtworkKind.Foundation, "src/Material3Expressive/Foundation/Typography/README.md");
        RegisterPlanned("foundation-symbols", "Symbols & Icons", "Variable-font axes and icon slot sizing.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-shapes", "Shapes", "Rounded corners, cut corners, and polygon outlines.", HeroArtworkKind.Foundation, "src/Material3Expressive/Components/Surface/README.md");
        RegisterPlanned("foundation-elevation", "Elevation", "Tonal elevation accumulation and Skia shadows.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-interaction", "Interaction", "Shared MaterialInteractionSource, ripples, and inset focus rings.", HeroArtworkKind.Foundation, "src/Material3Expressive/Foundation/Interaction/README.md");
        RegisterPlanned("foundation-min-size", "Touch Targets", "Minimum interactive sizing separate from visual bounds.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-motion", "Motion", "Expressive spring specs, shared clock, and interruption.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-insets", "Window Insets", "Nested inset consumption and padding propagation.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-arrangement", "Arrangement & RTL", "Logical and absolute horizontal layout arrangement.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
        RegisterPlanned("foundation-scroll", "Scroll Physics", "SmoothScroll inertia, nested consumption, and fling snapping.", HeroArtworkKind.Foundation, "modules/SmoothScroll.Avalonia/README.md");
        RegisterPlanned("foundation-overlays", "Overlay Hosting", "TopLevel modal layers, focus traps, and dismissal.", HeroArtworkKind.Foundation, "src/Material3Expressive/Foundation/Overlays/README.md");
        RegisterPlanned("foundation-localization", "Localization", "Translations, date/time formatting, and bidirectional layout.", HeroArtworkKind.Foundation, "docs/ARCHITECTURE.md");
    }

    private IReadOnlyList<CatalogChapter> BuildChapters() =>
    [
        new(
            Id: "overview",
            RailLabel: "Overview",
            Title: "Overview",
            Subtitle: "Setup and live samples",
            Icon: MaterialSymbolCodepoint.Home,
            ArtworkKind: HeroArtworkKind.Overview,
            Groups:
            [
                new("overview.start", "Overview",
                [
                    new("overview.getting-started", "getting-started", "Getting Started", "Setup checklist and sample tour",
                        SearchKeywords: ["home", "setup", "install", "overview"])
                ])
            ]),

        new(
            Id: "native",
            RailLabel: "Native",
            Title: "Native Controls",
            Subtitle: "Avalonia controls themed with Material 3",
            Icon: MaterialSymbolCodepoint.GridView,
            ArtworkKind: HeroArtworkKind.Native,
            Groups:
            [
                new("native.actions", "Actions",
                [
                    new("native.button", "button", "Button", "Theme variants, sizes, and shapes",
                        SearchKeywords: ["filled", "tonal", "outlined", "elevated"]),
                    new("native.repeat-button", "button", "RepeatButton", "Press-and-hold repeating button", AnchorId: "native-derived-buttons",
                        SearchKeywords: ["repeat"]),
                    new("native.hyperlink-button", "button", "HyperlinkButton", "Underlined navigation button", AnchorId: "native-derived-buttons",
                        SearchKeywords: ["link", "uri"]),
                    new("native.dropdown-button", "button", "DropDownButton", "Flyout trigger button", AnchorId: "native-derived-buttons",
                        SearchKeywords: ["dropdown", "flyout"]),
                    new("native.toggle-button", "toggle-button", "ToggleButton", "Native toggle button"),
                    new("native.command-bar", "command-bar", "CommandBar", "Toolbar and overflow commands")
                ]),
                new("native.inputs", "Inputs & Selection",
                [
                    new("native.textbox", "textfield", "TextBox", "Filled and Outlined text fields", AnchorId: "native-textbox", IsSharedEntry: true,
                        SearchKeywords: ["textfield", "input"]),
                    new("native.password-textbox", "secure-textfield", "TextBox (Password)", "Native password field theme", IsSharedEntry: true,
                        SearchKeywords: ["password", "secure"]),
                    new("native.combo-box", "combo-box", "ComboBox", "Native dropdown selection",
                        SearchKeywords: ["select", "dropdown"]),
                    new("native.numeric-up-down", "numeric-up-down", "NumericUpDown", "Numeric input and ButtonSpinner",
                        SearchKeywords: ["spinner", "number"]),
                    new("native.checkbox", "checkbox", "CheckBox", "Tri-state check box"),
                    new("native.radio-button", "radio-button", "RadioButton", "Single-choice radio button"),
                    new("native.switch", "switch", "ToggleSwitch", "On/off switch"),
                    new("native.slider", "slider", "Slider", "Single-thumb slider", IsSharedEntry: true),
                    new("native.datetime-picker", "native-datetime-picker", "DatePicker / TimePicker", "Native wheel and calendar pickers",
                        SearchKeywords: ["calendar", "date", "time"])
                ]),
                new("native.layout", "Containers & Layout",
                [
                    new("native.expander", "expander", "Expander", "Collapsible content container"),
                    new("native.group-box", "group-box", "GroupBox", "Titled section container"),
                    new("native.separator", "divider", "Separator", "Horizontal and vertical dividers",
                        SearchKeywords: ["divider"]),
                    new("native.tab-control", "tab-row", "TabControl", "Native tabbed pages", IsSharedEntry: true,
                        SearchKeywords: ["tabs"]),
                    new("native.scroll-viewer", "scroll-viewport", "ScrollViewer / ScrollBar", "Scrolling viewport and bars", IsSharedEntry: true,
                        SearchKeywords: ["scroll"]),
                    new("native.primitives", "primitives", "Primitives", "GridSplitter, TableViewCell, and Window",
                        SearchKeywords: ["gridsplitter", "tableview", "window"])
                ]),
                new("native.feedback", "Menus & Feedback",
                [
                    new("native.menu", "menu", "MenuFlyout / MenuBar", "Context menus and menu bar", IsSharedEntry: true,
                        SearchKeywords: ["contextmenu", "menubar"]),
                    new("native.tooltip", "tooltip", "ToolTip", "Native hover tooltip", IsSharedEntry: true),
                    new("native.progress-bar", "progress-indicator", "ProgressBar", "Native linear progress bar", IsSharedEntry: true,
                        SearchKeywords: ["progress"])
                ])
            ]),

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
                    new("m3.icon-button", "icon-button", "IconButton", "Icon buttons and toggle buttons"),
                    new("m3.split-button", "split-button", "SplitButton", "Primary and secondary action pair"),
                    new("m3.button-group", "button-group", "ButtonGroup", "Expressive press-expanding groups"),
                    new("m3.segmented-button", "segmented-button", "SegmentedButton", "Single- and multi-select segments"),
                    new("m3.fab", "fab", "FloatingActionButton", "FAB, Extended FAB, and FAB Menu",
                        SearchKeywords: ["fab"]),
                    new("m3.floating-toolbar", "floating-toolbar", "FloatingToolbar", "Floating action toolbar"),
                    new("m3.chip", "chip", "Chip", "Assist, suggestion, filter, and input chips")
                ]),
                new("m3.inputs", "Inputs & Pickers",
                [
                    new("m3.state-textfield", "textfield", "StateTextField", "Shared draft, transformations, and undo", AnchorId: "state-textfield", IsSharedEntry: true,
                        SearchKeywords: ["textfield", "state", "transformation"]),
                    new("m3.secure-textfield", "secure-textfield", "SecureTextField", "Secure password input", IsSharedEntry: true,
                        SearchKeywords: ["password"]),
                    new("m3.exposed-dropdown", "exposed-dropdown", "ExposedDropdownMenu", "Field-anchored controlled menu",
                        SearchKeywords: ["dropdown", "combobox"]),
                    new("m3.range-slider", "slider", "RangeSlider", "Dual-thumb range slider", IsSharedEntry: true,
                        SearchKeywords: ["slider", "range"]),
                    new("m3.scroll-field", "scroll-field", "ScrollField", "Snapping wheel field"),
                    new("m3.date-picker", "m3-date-picker", "DatePicker / RangePicker", "Calendar and range pickers"),
                    new("m3.time-picker", "m3-time-picker", "TimePicker", "Dial, input, and wheel time pickers")
                ]),
                new("m3.content", "Content & Viewports",
                [
                    new("m3.surface", "surface", "MaterialSurface", "Surfaces, shadows, and shapes"),
                    new("m3.card", "card", "Card", "Filled, elevated, and outlined cards"),
                    new("m3.list-item", "list-item", "ListItem", "Standard and segmented list rows"),
                    new("m3.text", "text", "Text & TextLink", "Auto-sizing text and inline links"),
                    new("m3.icon", "icon", "Icon & MaterialSymbol", "Tinted icons and variable symbols"),
                    new("m3.badge", "badge", "Badge", "Dot and numeric badges"),
                    new("m3.carousel", "carousel", "Carousel", "Multi-aspect and keyline carousels"),
                    new("m3.swipe-to-dismiss", "swipe-to-dismiss", "SwipeToDismissBox", "Directional swipe dismissal"),
                    new("m3.pull-to-refresh", "pull-to-refresh", "PullToRefresh", "Physics pull-to-refresh"),
                    new("m3.drag-handle", "drag-handle", "DragHandle", "Vertical pane drag handle"),
                    new("m3.scroll-view", "scroll-viewport", "ScrollView", "2D zoomable viewport", IsSharedEntry: true),
                    new("m3.tab-row", "tab-row", "TabRow", "Primary and secondary tab rows", IsSharedEntry: true)
                ]),
                new("m3.feedback", "Menus & Feedback",
                [
                    new("m3.dropdown-menu", "menu", "DropdownMenu", "Controlled grouped popup menu", IsSharedEntry: true),
                    new("m3.alert-dialog", "alert-dialog", "AlertDialog", "Modal confirmation dialog"),
                    new("m3.tooltip-box", "tooltip", "TooltipBox / TooltipLabel", "Rich tooltips and interaction labels", IsSharedEntry: true),
                    new("m3.snackbar", "snackbar", "Snackbar", "Queued transient snackbars"),
                    new("m3.progress-indicator", "progress-indicator", "ProgressIndicator", "Linear, circular, and wavy progress", IsSharedEntry: true),
                    new("m3.loading-indicator", "loading-indicator", "LoadingIndicator", "Morphing polygon loader")
                ])
            ]),

        new(
            Id: "scaffolds",
            RailLabel: "Scaffolds",
            Title: "Scaffolds & Adaptive",
            Subtitle: "Window-level layouts and sandbox demos",
            Icon: MaterialSymbolCodepoint.Folder,
            ArtworkKind: HeroArtworkKind.Scaffold,
            Groups:
            [
                new("scaffold.adaptive", "Adaptive",
                [
                    new("scaffold.navigation-suite", "navigation-suite", "NavigationSuite", "Adaptive navigation scaffold", OpensSandboxWindow: true,
                        SearchKeywords: ["adaptive", "navigation", "suite"]),
                    new("scaffold.window-size-class", "window-size-class", "WindowSizeClass", "Breakpoint calculation API"),
                    new("scaffold.pane-scaffold", "pane-scaffold", "PaneScaffold", "Adaptive multi-pane layouts", OpensSandboxWindow: true)
                ]),
                new("scaffold.navigation", "Navigation",
                [
                    new("scaffold.navigation-bar", "navigation-bar", "NavigationBar", "Standard and short bottom bars"),
                    new("scaffold.navigation-rail", "navigation-rail", "NavigationRail", "Compact, wide, and modal rails", OpensSandboxWindow: true),
                    new("scaffold.navigation-drawer", "navigation-drawer", "NavigationDrawer", "Permanent, dismissible, and modal drawers", OpensSandboxWindow: true)
                ]),
                new("scaffold.chrome", "App Chrome & Sheets",
                [
                    new("scaffold.page-scaffold", "scaffold", "Scaffold", "Page chrome and insets layout", OpensSandboxWindow: true),
                    new("scaffold.app-bar", "app-bar", "AppBar", "Top and bottom app bars", OpensSandboxWindow: true),
                    new("scaffold.bottom-sheet", "bottom-sheet", "BottomSheet", "Modal, standard, and scaffold sheets", OpensSandboxWindow: true),
                    new("scaffold.search-bar", "search-bar", "SearchBar", "Docked, expanded, and full-screen search", OpensSandboxWindow: true),
                    new("scaffold.scrim", "scrim", "Scrim", "Modal backdrop overlay")
                ])
            ]),

        new(
            Id: "foundation",
            RailLabel: "Foundations",
            Title: "Foundations",
            Subtitle: "Cross-cutting theme, motion, and host systems",
            Icon: MaterialSymbolCodepoint.Palette,
            ArtworkKind: HeroArtworkKind.Foundation,
            Groups:
            [
                new("foundation.visual", "Visual System",
                [
                    new("foundation.theme-color", "theme-color", "Color & Density", "Seed colors, variants, contrast, and Compact density",
                        SearchKeywords: ["color", "seed", "theme", "token", "compact", "density"]),
                    new("foundation.typography", "foundation-typography", "Typography", "Type scale and inheritance"),
                    new("foundation.symbols", "foundation-symbols", "Symbols & Icons", "Variable font axes and default sizing"),
                    new("foundation.shapes", "foundation-shapes", "Shapes", "Rounded, cut, and polygon outlines"),
                    new("foundation.elevation", "foundation-elevation", "Elevation", "Tonal elevation and shadows")
                ]),
                new("foundation.runtime", "Interaction & Runtime",
                [
                    new("foundation.interaction", "foundation-interaction", "Interaction", "Shared sources, ripples, and focus rings"),
                    new("foundation.min-size", "foundation-min-size", "Touch Targets", "Minimum interactive layout sizing"),
                    new("foundation.motion", "foundation-motion", "Motion", "Spring specs and interruption"),
                    new("foundation.insets", "foundation-insets", "Window Insets", "Nested inset consumption"),
                    new("foundation.arrangement", "foundation-arrangement", "Arrangement & RTL", "Logical and physical layout order"),
                    new("foundation.scroll", "foundation-scroll", "Scroll Physics", "SmoothScroll and nested coordination"),
                    new("foundation.overlays", "foundation-overlays", "Overlay Hosting", "Modal layers and focus return"),
                    new("foundation.localization", "foundation-localization", "Localization", "Translations and formatting")
                ])
            ])
    ];

    private void IndexEntries()
    {
        foreach (var chapter in Chapters)
        {
            foreach (var group in chapter.Groups)
            {
                foreach (var entry in group.Entries)
                    _entries[entry.EntryId] = (chapter, entry);
            }
        }
    }
}
