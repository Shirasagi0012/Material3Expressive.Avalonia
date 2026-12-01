using ControlCatalog.Models;
using ControlCatalog.Pages.Expressive;
using ControlCatalog.Pages.Foundation;
using ControlCatalog.Pages.Native;
using ControlCatalog.Pages.Overview;
using ControlCatalog.Pages.Scaffolds;
using ControlCatalog.Pages.Shared;
using MaterialSymbols;
using Control = Avalonia.Controls.Control;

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

    private void Register(
        string pageId, string title, string subtitle, HeroArtworkKind artwork,
        string sourcePath, string docsPath, Func<CatalogPageContext, Control> createContent,
        string? dualEntryGuide = null) =>
        _pages.Add(pageId, new CatalogPageDefinition(pageId, title, subtitle, artwork, [],
            SourcePath: $"examples/ControlCatalog/Pages/{sourcePath}", DocsPath: docsPath,
            CreateContent: createContent, DualEntryGuide: dualEntryGuide));

    private void RegisterPages()
    {
        Register("getting-started", "Material 3 Expressive", "Interactive component and capability guide for Avalonia.", HeroArtworkKind.Overview,
            "Overview/GettingStartedPage.axaml", "docs/GETTING_STARTED.md",
            ctx => new GettingStartedPage(ctx));

        // Chapter 2: Native Avalonia themes
        Register("button", "Button", "Native Avalonia buttons with Material themes, sizes, shapes, and feedback.", HeroArtworkKind.Native,
            "Native/ButtonPage.axaml", "src/Material3Expressive/Components/Button/README.md",
            _ => new ButtonPage());
        Register("toggle-button", "ToggleButton", "Keep an action selected between presses.", HeroArtworkKind.Native,
            "Native/ToggleButtonPage.axaml", "src/Material3Expressive/Components/ToggleButton/README.md",
            _ => new ToggleButtonPage());
        Register("command-bar", "CommandBar", "Keep frequent commands within reach as the toolbar narrows.", HeroArtworkKind.Native,
            "Native/CommandBarPage.axaml", "src/Material3Expressive/Components/CommandBar/README.md",
            _ => new CommandBarPage());
        Register("combo-box", "ComboBox", "Choose one item from a dropdown field.", HeroArtworkKind.Native,
            "Native/ComboBoxPage.axaml", "src/Material3Expressive/Components/ComboBox/README.md",
            _ => new ComboBoxPage());
        Register("auto-complete-box", "AutoCompleteBox", "Complete a text entry from matching suggestions.", HeroArtworkKind.Native,
            "Native/AutoCompleteBoxPage.axaml", "src/Material3Expressive/Components/AutoCompleteBox/README.md",
            _ => new AutoCompleteBoxPage());
        Register("numeric-up-down", "NumericUpDown", "Edit a number by typing or stepping through allowed values.", HeroArtworkKind.Native,
            "Native/NumericUpDownPage.axaml", "src/Material3Expressive/Components/NumericUpDown/README.md",
            _ => new NumericUpDownPage());
        Register("checkbox", "CheckBox", "Mark independent choices or represent a mixed selection.", HeroArtworkKind.Native,
            "Native/CheckBoxPage.axaml", "src/Material3Expressive/Components/CheckBox/README.md",
            _ => new CheckBoxPage());
        Register("radio-button", "RadioButton", "Choose one option within a group.", HeroArtworkKind.Native,
            "Native/RadioButtonPage.axaml", "src/Material3Expressive/Components/RadioButton/README.md",
            _ => new RadioButtonPage());
        Register("switch", "ToggleSwitch", "Turn a setting on or off.", HeroArtworkKind.Native,
            "Native/ToggleSwitchPage.axaml", "src/Material3Expressive/Components/Switch/README.md",
            _ => new ToggleSwitchPage());
        Register("native-datetime-picker", "Native Pickers", "Collect dates and times with native Avalonia pickers.", HeroArtworkKind.Native,
            "Native/NativePickersPage.axaml", "src/Material3Expressive/Components/DateTimePicker/README.md",
            _ => new NativePickersPage());
        Register("expander", "Expander", "Reveal details while keeping their heading visible.", HeroArtworkKind.Native,
            "Native/ExpanderPage.axaml", "src/Material3Expressive/Components/Expander/README.md",
            _ => new ExpanderPage());
        Register("group-box", "GroupBox", "Group related settings under one heading.", HeroArtworkKind.Native,
            "Native/GroupBoxPage.axaml", "src/Material3Expressive/Components/GroupBox/README.md",
            _ => new GroupBoxPage());
        Register("divider", "Separator", "Separate neighboring sections or actions.", HeroArtworkKind.Native,
            "Native/SeparatorPage.axaml", "src/Material3Expressive/Components/Divider/README.md",
            _ => new SeparatorPage());
        Register("content-page", "ContentPage", "Host page content with optional top and bottom command bars.", HeroArtworkKind.Native,
            "Native/ContentPageDemo.axaml", "src/Material3Expressive/Components/Primitives/README.md",
            _ => new ContentPageDemo());
        Register("page-navigation", "Page Navigation", "Cedar Creek trail guide.", HeroArtworkKind.Native,
            "Native/PageNavigationDemo.axaml", "src/Material3Expressive/Components/Primitives/README.md",
            _ => new PageNavigationDemo());
        Register("selecting-pages", "CarouselPage & TabbedPage", "", HeroArtworkKind.Native,
            "Native/SelectingPagesDemo.axaml", "src/Material3Expressive/Components/Primitives/README.md",
            _ => new SelectingPagesDemo());
        Register("notifications", "WindowNotificationManager", "", HeroArtworkKind.Native,
            "Native/NotificationsDemo.axaml", "src/Material3Expressive/Components/Primitives/README.md",
            _ => new NotificationsDemo());
        Register("primitives", "Primitives", "Resize panes, present tables, and browse folders using native controls.", HeroArtworkKind.Native,
            "Native/PrimitivesPage.axaml", "src/Material3Expressive/Components/Primitives/README.md",
            _ => new PrimitivesPage());

        // Shared dual-entry pages
        Register("textfield", "TextField", "Edit text directly or share a draft between fields.", HeroArtworkKind.Expressive,
            "Shared/TextFieldPage.axaml", "src/Material3Expressive/Components/TextField/README.md",
            _ => new TextFieldPage(),
            "Use native TextBox for standard bindings. Use m3:StateTextField for shared drafts, input/output transformations, or undo snapshots.");
        Register("secure-textfield", "SecureTextField", "Choose how password input is displayed and edited.", HeroArtworkKind.Expressive,
            "Shared/SecureTextFieldPage.axaml", "src/Material3Expressive/Components/SecureTextField/README.md",
            _ => new SecureTextFieldPage(),
            "Use TextBox to mask a password. Use m3:SecureTextField to restrict copying and briefly reveal newly typed characters.");
        Register("slider", "Slider", "Select a value or an interval along a track.", HeroArtworkKind.Expressive,
            "Shared/SliderPage.axaml", "src/Material3Expressive/Components/Slider/README.md",
            _ => new SliderPage(),
            "Use native Slider for single values. Use m3:RangeSlider for dual-thumb ranges and state snapshots.");
        Register("menu", "Menu", "Present related commands in a menu.", HeroArtworkKind.Expressive,
            "Shared/MenuPage.axaml", "src/Material3Expressive/Components/Menu/README.md",
            _ => new MenuPage(),
            "Use Menu or MenuFlyout for desktop commands. Use m3:DropdownMenuPopup with m3:DropdownMenuGroup for grouped Expressive menus.");
        Register("tab-row", "TabRow", "Switch between related views with tabs.", HeroArtworkKind.Expressive,
            "Shared/TabRowPage.axaml", "src/Material3Expressive/Components/TabRow/README.md",
            _ => new TabRowPage(),
            "Use TabControl to switch content with its tabs. Use m3:TabRow when the application owns the content and selection.");
        Register("tooltip", "Tooltip", "Give an action a short explanation.", HeroArtworkKind.Expressive,
            "Shared/TooltipPage.axaml", "src/Material3Expressive/Components/Tooltip/README.md",
            _ => new TooltipPage(),
            "Use ToolTip.Tip for a short hint. Use m3:TooltipBox for rich content or m3:TooltipLabel for shared interaction feedback.");
        Register("progress-indicator", "ProgressIndicator", "Communicate progress while work is underway.", HeroArtworkKind.Expressive,
            "Shared/ProgressIndicatorPage.axaml", "src/Material3Expressive/Components/ProgressIndicator/README.md",
            _ => new ProgressIndicatorPage(),
            "Use ProgressBar for native progress bindings. Use Material indicators for circular tracks or wave motion.");
        Register("scroll-viewport", "Scroll Viewport", "Explore content beyond the visible viewport.", HeroArtworkKind.Expressive,
            "Shared/ScrollViewportPage.axaml", "src/Material3Expressive/Components/ScrollViewer/README.md",
            _ => new ScrollViewportPage(),
            "Use ScrollViewer for scrolling content. Use SmoothScroll’s ScrollView when users also need to pan and zoom.");

        // Chapter 3: Material 3 dedicated components
        Register("icon-button", "IconButton", "Use a symbol for a compact action or toggle.", HeroArtworkKind.Expressive,
            "Expressive/IconButtonPage.axaml", "src/Material3Expressive/Components/IconButton/README.md",
            _ => new IconButtonPage());
        Register("split-button", "SplitButton", "Pair a frequent action with related options.", HeroArtworkKind.Expressive,
            "Expressive/SplitButtonPage.axaml", "src/Material3Expressive/Components/SplitButton/README.md",
            _ => new SplitButtonPage());
        Register("button-group", "ButtonGroup", "Keep related actions together as space changes.", HeroArtworkKind.Expressive,
            "Expressive/ButtonGroupPage.axaml", "src/Material3Expressive/Components/ButtonGroup/README.md",
            _ => new ButtonGroupPage());
        Register("segmented-button", "SegmentedButton", "Choose from a small set of related options.", HeroArtworkKind.Expressive,
            "Expressive/SegmentedButtonPage.axaml", "src/Material3Expressive/Components/SegmentedButton/README.md",
            _ => new SegmentedButtonPage());
        Register("fab", "FloatingActionButton", "Keep a primary action within reach.", HeroArtworkKind.Expressive,
            "Expressive/FloatingActionButtonPage.axaml", "src/Material3Expressive/Components/FloatingActionButton/README.md",
            _ => new FloatingActionButtonPage());
        Register("floating-toolbar", "FloatingToolbar", "Group contextual actions in a floating toolbar.", HeroArtworkKind.Expressive,
            "Expressive/FloatingToolbarPage.axaml", "src/Material3Expressive/Components/FloatingToolbar/README.md",
            _ => new FloatingToolbarPage());
        Register("chip", "Chip", "Represent a choice or action in a compact label.", HeroArtworkKind.Expressive,
            "Expressive/ChipPage.axaml", "src/Material3Expressive/Components/Chip/README.md",
            _ => new ChipPage());
        Register("exposed-dropdown", "ExposedDropdownMenu", "Choose from suggestions anchored to an input field.", HeroArtworkKind.Expressive,
            "Expressive/ExposedDropdownMenuPage.axaml", "src/Material3Expressive/Components/ExposedDropdownMenu/README.md",
            _ => new ExposedDropdownMenuPage());
        Register("scroll-field", "ScrollField", "Scroll through discrete values that snap into place.", HeroArtworkKind.Expressive,
            "Expressive/ScrollFieldPage.axaml", "src/Material3Expressive/Components/ScrollField/README.md",
            _ => new ScrollFieldPage());
        Register("m3-date-picker", "DatePicker", "Select a date or range for a reservation.", HeroArtworkKind.Expressive,
            "Expressive/DatePickerPage.axaml", "src/Material3Expressive/Components/DatePicker/README.md",
            _ => new DatePickerPage());
        Register("m3-time-picker", "TimePicker", "Set a time by pointing, typing or scrolling.", HeroArtworkKind.Expressive,
            "Expressive/TimePickerPage.axaml", "src/Material3Expressive/Components/TimePicker/README.md",
            _ => new TimePickerPage());
        Register("surface", "MaterialSurface", "Give content a shaped surface with adjustable elevation.", HeroArtworkKind.Expressive,
            "Expressive/SurfacePage.axaml", "src/Material3Expressive/Components/Surface/README.md",
            _ => new SurfacePage());
        Register("card", "Card", "Keep related content and actions together.", HeroArtworkKind.Expressive,
            "Expressive/CardPage.axaml", "src/Material3Expressive/Components/Card/README.md",
            _ => new CardPage());
        Register("list-item", "ListItem", "Arrange related information into scannable rows.", HeroArtworkKind.Expressive,
            "Expressive/ListItemPage.axaml", "src/Material3Expressive/Components/ListItem/README.md",
            _ => new ListItemPage());
        Register("text", "Text", "Fit text to its space and embed actions in prose.", HeroArtworkKind.Expressive,
            "Expressive/TextPage.axaml", "src/Material3Expressive/Components/Text/README.md",
            _ => new TextPage());
        Register("icon", "Icon", "Use a symbol or a tinted image inside a component.", HeroArtworkKind.Expressive,
            "Expressive/IconPage.axaml", "src/Material3Expressive/Components/Icon/README.md",
            _ => new IconPage());
        Register("badge", "Badge", "Attach a small status or count to another element.", HeroArtworkKind.Expressive,
            "Expressive/BadgePage.axaml", "src/Material3Expressive/Components/Badge/README.md",
            _ => new BadgePage());
        Register("carousel", "Carousel", "Browse a collection by moving between items.", HeroArtworkKind.Expressive,
            "Expressive/CarouselPage.axaml", "src/Material3Expressive/Components/Carousel/README.md",
            _ => new CarouselPage());
        Register("swipe-to-dismiss", "SwipeToDismissBox", "Reveal a message action by swiping horizontally.", HeroArtworkKind.Expressive,
            "Expressive/SwipeToDismissPage.axaml", "src/Material3Expressive/Components/SwipeToDismissBox/README.md",
            _ => new SwipeToDismissPage());
        Register("pull-to-refresh", "PullToRefresh", "Pull a scrolling view to request fresh content.", HeroArtworkKind.Expressive,
            "Expressive/PullToRefreshPage.axaml", "src/Material3Expressive/Components/PullToRefresh/README.md",
            _ => new PullToRefreshPage());
        Register("drag-handle", "DragHandle", "Give a draggable boundary a visible grip.", HeroArtworkKind.Expressive,
            "Expressive/DragHandlePage.axaml", "src/Material3Expressive/Components/DragHandle/README.md",
            _ => new DragHandlePage());
        Register("alert-dialog", "AlertDialog", "Ask for a decision before carrying out an action.", HeroArtworkKind.Expressive,
            "Expressive/AlertDialogPage.axaml", "src/Material3Expressive/Components/AlertDialog/README.md",
            _ => new AlertDialogPage());
        Register("snackbar", "Snackbar", "Acknowledge an action and offer a brief chance to undo it.", HeroArtworkKind.Expressive,
            "Expressive/SnackbarPage.axaml", "src/Material3Expressive/Components/Snackbar/README.md",
            _ => new SnackbarPage());
        Register("loading-indicator", "LoadingIndicator", "Signal ongoing work with a shape that changes over time.", HeroArtworkKind.Expressive,
            "Expressive/LoadingIndicatorPage.axaml", "src/Material3Expressive/Components/LoadingIndicator/README.md",
            _ => new LoadingIndicatorPage());

        // Chapter 4: Scaffolds & adaptive layouts
        Register("navigation-suite", "NavigationSuite", "Adaptive navigation that switches layouts across window breakpoints.", HeroArtworkKind.Scaffold,
            "Scaffolds/NavigationSuitePage.axaml", "src/Material3Expressive/Components/NavigationSuite/README.md",
            ctx => new NavigationSuitePage(ctx));
        Register("window-size-class", "WindowSizeClass", "Adapt a layout to the available window size.", HeroArtworkKind.Scaffold,
            "Scaffolds/WindowSizeClassPage.axaml", "src/Material3Expressive/Components/WindowSizeClass/README.md",
            ctx => new WindowSizeClassPage(ctx));
        Register("pane-scaffold", "PaneScaffold", "Keep list and detail views usable as space changes.", HeroArtworkKind.Scaffold,
            "Scaffolds/PaneScaffoldPage.axaml", "src/Material3Expressive/Components/PaneScaffold/README.md",
            ctx => new PaneScaffoldPage(ctx));
        Register("navigation-bar", "NavigationBar", "Place primary destinations along the bottom edge.", HeroArtworkKind.Scaffold,
            "Scaffolds/NavigationBarPage.axaml", "src/Material3Expressive/Components/NavigationBar/README.md",
            _ => new NavigationBarPage());
        Register("navigation-rail", "NavigationRail", "Place navigation beside the current destination.", HeroArtworkKind.Scaffold,
            "Scaffolds/NavigationRailPage.axaml", "src/Material3Expressive/Components/WideNavigationRail/README.md",
            ctx => new NavigationRailPage(ctx));
        Register("navigation-drawer", "NavigationDrawer", "Give destinations a labeled navigation panel.", HeroArtworkKind.Scaffold,
            "Scaffolds/NavigationDrawerPage.axaml", "src/Material3Expressive/Components/NavigationDrawer/README.md",
            ctx => new NavigationDrawerPage(ctx));
        Register("scaffold", "Scaffold", "Position page content around bars and floating actions.", HeroArtworkKind.Scaffold,
            "Scaffolds/ScaffoldPage.axaml", "src/Material3Expressive/Components/Scaffold/README.md",
            ctx => new ScaffoldPage(ctx));
        Register("app-bar", "AppBar", "Keep screen titles and actions alongside scrolling content.", HeroArtworkKind.Scaffold,
            "Scaffolds/AppBarPage.axaml", "src/Material3Expressive/Components/AppBar/README.md",
            ctx => new AppBarPage(ctx));
        Register("bottom-sheet", "BottomSheet", "Present supporting content from the bottom edge.", HeroArtworkKind.Scaffold,
            "Scaffolds/BottomSheetPage.axaml", "src/Material3Expressive/Components/BottomSheet/README.md",
            ctx => new BottomSheetPage(ctx));
        Register("search-bar", "SearchBar", "Collect a search query and present matching results.", HeroArtworkKind.Scaffold,
            "Scaffolds/SearchBarPage.axaml", "src/Material3Expressive/Components/SearchBar/README.md",
            ctx => new SearchBarPage(ctx));
        Register("scrim", "Scrim", "Draw attention to a layer above the current view.", HeroArtworkKind.Scaffold,
            "Scaffolds/ScrimPage.axaml", "src/Material3Expressive/Components/Scrim/README.md",
            _ => new ScrimPage());

        // Chapter 5: Foundations
        Register("theme-color", "Color & Density", "Set colors and spacing across the catalog.", HeroArtworkKind.Foundation,
            "Foundation/ThemeAndColorPage.axaml", "docs/ARCHITECTURE.md",
            ctx => new ThemeAndColorPage(ctx));
        Register("foundation-typography", "Typography", "Give text a role and inherit its metrics across a layout.", HeroArtworkKind.Foundation,
            "Foundation/TypographyPage.axaml", "src/Material3Expressive/Foundation/Typography/README.md",
            _ => new TypographyPage());
        Register("foundation-symbols", "Symbols & Icons", "Size and tune symbols for their place in a control.", HeroArtworkKind.Foundation,
            "Foundation/SymbolsPage.axaml", "docs/ARCHITECTURE.md",
            _ => new SymbolsPage());
        Register("foundation-shapes", "Shapes", "Apply a shared outline to a component’s surface.", HeroArtworkKind.Foundation,
            "Foundation/ShapesPage.axaml", "src/Material3Expressive/Components/Surface/README.md",
            _ => new ShapesPage());
        Register("foundation-elevation", "Elevation", "Use tone and shadow to distinguish layers.", HeroArtworkKind.Foundation,
            "Foundation/ElevationPage.axaml", "docs/ARCHITECTURE.md",
            _ => new ElevationPage());
        Register("foundation-interaction", "Interaction", "Coordinate press and keyboard feedback across controls.", HeroArtworkKind.Foundation,
            "Foundation/InteractionPage.axaml", "src/Material3Expressive/Foundation/Interaction/README.md",
            _ => new InteractionPage());
        Register("foundation-min-size", "Touch Targets", "Reserve interactive space around a smaller visual.", HeroArtworkKind.Foundation,
            "Foundation/TouchTargetsPage.axaml", "docs/ARCHITECTURE.md",
            _ => new TouchTargetsPage());
        Register("foundation-motion", "Motion", "Redirect running animations with Material spring specifications.", HeroArtworkKind.Foundation,
            "Foundation/MotionPage.axaml", "docs/ARCHITECTURE.md",
            _ => new MotionPage());
        Register("foundation-insets", "Window Insets", "Apply the safe area once across nested layouts.", HeroArtworkKind.Foundation,
            "Foundation/WindowInsetsPage.axaml", "docs/ARCHITECTURE.md",
            _ => new WindowInsetsPage());
        Register("foundation-arrangement", "Arrangement & RTL", "Choose how items align when the reading direction changes.", HeroArtworkKind.Foundation,
            "Foundation/ArrangementPage.axaml", "docs/ARCHITECTURE.md",
            _ => new ArrangementPage());
        Register("foundation-scroll", "Scroll Physics", "Explore inertia, nested scrolling and snapping.", HeroArtworkKind.Foundation,
            "Foundation/ScrollPhysicsPage.axaml", "modules/SmoothScroll.Avalonia/README.md",
            _ => new ScrollPhysicsPage());
        Register("foundation-overlays", "Overlay Hosting", "Manage focus and dismissal in a window’s modal layer.", HeroArtworkKind.Foundation,
            "Foundation/OverlayHostingPage.axaml", "src/Material3Expressive/Foundation/Overlays/README.md",
            _ => new OverlayHostingPage());
        Register("foundation-localization", "Localization", "Adapt date entry and clock formats to regional preferences.", HeroArtworkKind.Foundation,
            "Foundation/LocalizationPage.axaml", "docs/ARCHITECTURE.md",
            _ => new LocalizationPage());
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
                    new("native.split-button", "button", "SplitButton", "Primary action with a flyout", AnchorId: "native-split-button",
                        SearchKeywords: ["split", "flyout"]),
                    new("native.toggle-button", "toggle-button", "ToggleButton", "Native toggle button"),
                    new("native.command-bar", "command-bar", "CommandBar", "Toolbar and overflow commands")
                ]),
                new("native.inputs", "Inputs & Selection",
                [
                    new("native.textbox", "textfield", "TextBox", "Filled and Outlined text fields", AnchorId: "native-textbox", IsSharedEntry: true,
                        SearchKeywords: ["textfield", "input"]),
                    new("native.password-textbox", "secure-textfield", "TextBox (Password)", "Native password field theme", AnchorId: "password-textbox", IsSharedEntry: true,
                        SearchKeywords: ["password", "secure"]),
                    new("native.combo-box", "combo-box", "ComboBox", "Native dropdown selection",
                        SearchKeywords: ["select", "dropdown"]),
                    new("native.auto-complete-box", "auto-complete-box", "AutoCompleteBox", "Text entry with suggestions",
                        SearchKeywords: ["autocomplete", "suggestions", "filter"]),
                    new("native.numeric-up-down", "numeric-up-down", "NumericUpDown", "Numeric input and ButtonSpinner",
                        SearchKeywords: ["spinner", "number"]),
                    new("native.checkbox", "checkbox", "CheckBox", "Tri-state check box"),
                    new("native.radio-button", "radio-button", "RadioButton", "Single-choice radio button"),
                    new("native.switch", "switch", "ToggleSwitch", "On/off switch"),
                    new("native.slider", "slider", "Slider", "Single-thumb slider", AnchorId: "native-slider", IsSharedEntry: true),
                    new("native.datetime-picker", "native-datetime-picker", "DatePicker / TimePicker", "Native wheel and calendar pickers",
                        SearchKeywords: ["calendar", "date", "time"])
                ]),
                new("native.layout", "Containers & Layout",
                [
                    new("native.expander", "expander", "Expander", "Collapsible content container"),
                    new("native.group-box", "group-box", "GroupBox", "Titled section container"),
                    new("native.separator", "divider", "Separator", "Horizontal and vertical dividers",
                        SearchKeywords: ["divider"]),
                    new("native.tab-control", "tab-row", "TabControl", "Native tabbed pages", AnchorId: "tab-control", IsSharedEntry: true,
                        SearchKeywords: ["tabs"]),
                    new("native.scroll-viewer", "scroll-viewport", "ScrollViewer / ScrollBar", "Scrolling viewport and bars", AnchorId: "scroll-viewer", IsSharedEntry: true,
                        SearchKeywords: ["scroll"]),
                    new("native.content-page", "content-page", "ContentPage", "Page content and command bars"),
                    new("native.page-navigation", "page-navigation", "DrawerPage & NavigationPage", "Trail guide"),
                    new("native.selecting-pages", "selecting-pages", "CarouselPage & TabbedPage", "",
                        SearchKeywords: ["carousel", "tabs", "pages"]),
                    new("native.primitives", "primitives", "Primitives", "GridSplitter, SplitView, TableView, TreeView, PipsPager, Window, and RefreshContainer",
                        SearchKeywords: ["gridsplitter", "splitview", "tableview", "treeview", "pips pager", "window", "refreshcontainer", "refreshvisualizer"])
                ]),
                new("native.feedback", "Menus & Feedback",
                [
                    new("native.menu", "menu", "MenuFlyout / Menu", "Context menus and menu bar", AnchorId: "native-menu", IsSharedEntry: true,
                        SearchKeywords: ["contextmenu", "menubar"]),
                    new("native.tooltip", "tooltip", "ToolTip", "Native hover tooltip", AnchorId: "native-tooltip", IsSharedEntry: true),
                    new("native.notifications", "notifications", "WindowNotificationManager", "",
                        SearchKeywords: ["notification", "notification card", "toast"]),
                    new("native.progress-bar", "progress-indicator", "ProgressBar", "Native linear progress bar", AnchorId: "progress-bar", IsSharedEntry: true,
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
                    new("m3.secure-textfield", "secure-textfield", "SecureTextField", "Secure password input", AnchorId: "secure-textfield", IsSharedEntry: true,
                        SearchKeywords: ["password"]),
                    new("m3.exposed-dropdown", "exposed-dropdown", "ExposedDropdownMenu", "Field-anchored controlled menu",
                        SearchKeywords: ["dropdown", "combobox"]),
                    new("m3.range-slider", "slider", "RangeSlider", "Dual-thumb range slider", AnchorId: "range-slider", IsSharedEntry: true,
                        SearchKeywords: ["slider", "range"]),
                    new("m3.scroll-field", "scroll-field", "ScrollField", "Snapping wheel field"),
                    new("m3.date-picker", "m3-date-picker", "DatePicker / DateRangePicker", "Calendar and range pickers"),
                    new("m3.time-picker", "m3-time-picker", "TimePicker", "Dial, input, and wheel time pickers")
                ]),
                new("m3.content", "Content & Viewports",
                [
                    new("m3.surface", "surface", "MaterialSurface", "Surfaces, shadows, and shapes"),
                    new("m3.card", "card", "Card", "Filled, elevated, and outlined cards"),
                    new("m3.list-item", "list-item", "ListItem", "Standard and segmented list rows"),
                    new("m3.text", "text", "MaterialTextBlock / TextLinkHost", "Auto-sizing text and inline links"),
                    new("m3.icon", "icon", "MaterialIcon / MaterialSymbol", "Tinted icons and variable symbols"),
                    new("m3.badge", "badge", "Badge", "Dot and numeric badges"),
                    new("m3.carousel", "carousel", "Carousel", "Multi-aspect and keyline carousels"),
                    new("m3.swipe-to-dismiss", "swipe-to-dismiss", "SwipeToDismissBox", "Directional swipe dismissal"),
                    new("m3.pull-to-refresh", "pull-to-refresh", "PullToRefreshBox", "Pull to refresh scrolling content"),
                    new("m3.drag-handle", "drag-handle", "VerticalDragHandle", "Vertical pane drag handle"),
                    new("m3.scroll-view", "scroll-viewport", "ScrollView", "2D zoomable viewport", AnchorId: "scroll-view", IsSharedEntry: true),
                    new("m3.tab-row", "tab-row", "TabRow", "Primary and secondary tab rows", AnchorId: "material-tab-row", IsSharedEntry: true)
                ]),
                new("m3.feedback", "Menus & Feedback",
                [
                    new("m3.dropdown-menu", "menu", "DropdownMenuPopup", "Controlled grouped popup menu", AnchorId: "dropdown-menu", IsSharedEntry: true),
                    new("m3.alert-dialog", "alert-dialog", "AlertDialog", "Modal confirmation dialog"),
                    new("m3.tooltip-box", "tooltip", "TooltipBox / TooltipLabel", "Rich tooltips and interaction labels", AnchorId: "tooltip-box", IsSharedEntry: true),
                    new("m3.snackbar", "snackbar", "Snackbar", "Queued transient snackbars"),
                    new("m3.progress-indicator", "progress-indicator", "ProgressIndicator", "Linear, circular, and wavy progress", AnchorId: "material-indicators", IsSharedEntry: true),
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
                    new("scaffold.window-size-class", "window-size-class", "WindowSizeClass", "Breakpoint calculation API", OpensSandboxWindow: true),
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
