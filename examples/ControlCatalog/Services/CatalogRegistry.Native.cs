using ControlCatalog.Models;
using ControlCatalog.Pages.Native;
using MaterialSymbols;

namespace ControlCatalog.Services;

public sealed partial class CatalogRegistry
{
    private const string ButtonPageId = "button";

    private CatalogChapter NativeChapter() =>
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
                ]),
                new("native.inputs", "Inputs & Selection",
                [
                    new("native.textbox", TextFieldPageId, "TextBox", "Filled and Outlined text fields", AnchorId: "native-textbox", IsSharedEntry: true,
                        SearchKeywords: ["textfield", "input"]),
                    new("native.password-textbox", SecureTextFieldPageId, "TextBox (Password)", "Native password field theme", AnchorId: "password-textbox", IsSharedEntry: true,
                        SearchKeywords: ["password", "secure"]),
                    Page(new("native.combo-box", "combo-box", "ComboBox", "Native dropdown selection",
                        SearchKeywords: ["select", "dropdown"]),
                        "Choose one item from a dropdown field.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/ComboBox/README.md", _ => new ComboBoxPage()),
                    Page(new("native.auto-complete-box", "auto-complete-box", "AutoCompleteBox", "Text entry with suggestions",
                        SearchKeywords: ["autocomplete", "suggestions", "filter"]),
                        "Complete a text entry from matching suggestions.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/AutoCompleteBox/README.md", _ => new AutoCompleteBoxPage()),
                    Page(new("native.numeric-up-down", "numeric-up-down", "NumericUpDown", "Numeric input and ButtonSpinner",
                        SearchKeywords: ["spinner", "number"]),
                        "Edit a number by typing or stepping through allowed values.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/NumericUpDown/README.md", _ => new NumericUpDownPage()),
                    Page(new("native.checkbox", "checkbox", "CheckBox", "Tri-state check box"),
                        "Mark independent choices or represent a mixed selection.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/CheckBox/README.md", _ => new CheckBoxPage()),
                    Page(new("native.radio-button", "radio-button", "RadioButton", "Single-choice radio button"),
                        "Choose one option within a group.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/RadioButton/README.md", _ => new RadioButtonPage()),
                    Page(new("native.switch", "switch", "ToggleSwitch", "On/off switch"),
                        "Turn a setting on or off.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Switch/README.md", _ => new ToggleSwitchPage()),
                    new("native.slider", SliderPageId, "Slider", "Single-thumb slider", AnchorId: "native-slider", IsSharedEntry: true),
                    Page(new("native.datetime-picker", "native-datetime-picker", "DatePicker / TimePicker", "Native wheel and calendar pickers",
                        SearchKeywords: ["calendar", "date", "time"]),
                        "Collect dates and times with native Avalonia pickers.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/DateTimePicker/README.md", _ => new NativePickersPage(),
                        title: "Native Pickers")
                ]),
                new("native.layout", "Containers & Layout",
                [
                    Page(new("native.expander", "expander", "Expander", "Collapsible content container"),
                        "Reveal details while keeping their heading visible.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Expander/README.md", _ => new ExpanderPage()),
                    Page(new("native.group-box", "group-box", "GroupBox", "Titled section container"),
                        "Group related settings under one heading.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/GroupBox/README.md", _ => new GroupBoxPage()),
                    Page(new("native.separator", "divider", "Separator", "Horizontal and vertical dividers",
                        SearchKeywords: ["divider"]),
                        "Separate neighboring sections or actions.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Divider/README.md", _ => new SeparatorPage()),
                    new("native.tab-control", TabRowPageId, "TabControl", "Native tabbed pages", AnchorId: "tab-control", IsSharedEntry: true,
                        SearchKeywords: ["tabs"]),
                    new("native.scroll-viewer", ScrollViewportPageId, "ScrollViewer / ScrollBar", "Scrolling viewport and bars", AnchorId: "scroll-viewer", IsSharedEntry: true,
                        SearchKeywords: ["scroll"]),
                    Page(new("native.content-page", "content-page", "ContentPage", "Page content and command bars"),
                        "Host page content with optional top and bottom command bars.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Primitives/README.md", _ => new ContentPageDemo()),
                    Page(new("native.page-navigation", "page-navigation", "DrawerPage & NavigationPage", "Trail guide"),
                        "Cedar Creek trail guide.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Primitives/README.md", _ => new PageNavigationDemo(),
                        title: "Page Navigation"),
                    Page(new("native.selecting-pages", "selecting-pages", "CarouselPage & TabbedPage", "",
                        SearchKeywords: ["carousel", "tabs", "pages"]),
                        "", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Primitives/README.md", _ => new SelectingPagesDemo()),
                    Page(new("native.primitives", "primitives", "Primitives", "GridSplitter, SplitView, TableView, TreeView, PipsPager, Window, and RefreshContainer",
                        SearchKeywords: ["gridsplitter", "splitview", "tableview", "treeview", "pips pager", "window", "refreshcontainer", "refreshvisualizer"]),
                        "Resize panes, present tables, and browse folders using native controls.", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Primitives/README.md", _ => new PrimitivesPage())
                ]),
                new("native.feedback", "Menus & Feedback",
                [
                    new("native.menu", MenuPageId, "MenuFlyout / Menu", "Context menus and menu bar", AnchorId: "native-menu", IsSharedEntry: true,
                        SearchKeywords: ["contextmenu", "menubar"]),
                    new("native.tooltip", TooltipPageId, "ToolTip", "Native hover tooltip", AnchorId: "native-tooltip", IsSharedEntry: true),
                    Page(new("native.notifications", "notifications", "WindowNotificationManager", "",
                        SearchKeywords: ["notification", "notification card", "toast"]),
                        "", HeroArtworkKind.Native,
                        "src/Material3Expressive/Components/Primitives/README.md", _ => new NotificationsDemo()),
                    new("native.progress-bar", ProgressIndicatorPageId, "ProgressBar", "Native linear progress bar", AnchorId: "progress-bar", IsSharedEntry: true,
                        SearchKeywords: ["progress"])
                ])
            ]);
}
