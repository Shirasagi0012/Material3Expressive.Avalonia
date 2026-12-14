using System;
using System.Collections.Generic;
using Avalonia.Controls;
using ClickHandler = System.EventHandler<Avalonia.Interactivity.RoutedEventArgs>;

namespace Material3Expressive.Catalog;

internal static class DemoWindows
{
    private static readonly OrderedDictionary<string, Func<Window>> Startup = new(StringComparer.Ordinal);

    // Declaration order preserves the original precedence when several switches are supplied.
    public static readonly ClickHandler AppBar = Register("--app-bars", () => new AppBarDemo());
    public static readonly ClickHandler ModalBottomSheet = Register("--modal-bottom-sheet", () => new ModalBottomSheetDemo());
    public static readonly ClickHandler BottomSheet = Register("--bottom-sheet", () => new BottomSheetDemo());
    public static readonly ClickHandler BottomSheetScaffold = Register("--bottom-sheet-scaffold", () => new BottomSheetScaffoldDemo());
    public static readonly ClickHandler SwipeToDismiss = Register("--swipe-to-dismiss", () => new SwipeToDismissDemo());
    public static readonly ClickHandler DragHandle = Register("--drag-handles", () => new DragHandleDemo());
    public static readonly ClickHandler Tooltip = Register("--tooltips", () => new TooltipDemo());
    public static readonly ClickHandler SecureTextField = Register("--secure-text-fields", () => new SecureTextFieldDemo());
    public static readonly ClickHandler MenuBar = Register("--menu-bar", () => new MenuBarDemo());
    public static readonly ClickHandler Expander = Register("--expanders", () => new ExpanderDemo());
    public static readonly ClickHandler GroupBox = Register("--group-boxes", () => new GroupBoxDemo());
    public static readonly ClickHandler DropDownButton = Register("--drop-down-buttons", () => new DropDownButtonDemo());
    public static readonly ClickHandler HyperlinkButton = Register("--hyperlink-buttons", () => new HyperlinkButtonDemo());
    public static readonly ClickHandler RepeatButton = Register("--repeat-buttons", () => new RepeatButtonDemo());
    public static readonly ClickHandler NumericUpDown = Register("--numeric-up-down", () => new NumericUpDownDemo());
    public static readonly ClickHandler TextField = Register("--text-fields", () => new TextFieldDemo());
    public static readonly ClickHandler DateTimePicker = Register("--date-time-pickers", () => new DateTimePickerDemo());
    public static readonly ClickHandler ComboBox = Register("--combo-box", () => new ComboBoxDemo());
    public static readonly ClickHandler ExpandedSearchBar = Register("--search-popup", () => new ExpandedSearchBarDemo());
    public static readonly ClickHandler SearchBarGap = Register("--search-gap", () => new ExpandedSearchBarDemo(SearchPresentation.Gap));
    public static readonly ClickHandler FullScreenSearch = Register("--search-full-screen", () => new ExpandedSearchBarDemo(SearchPresentation.FullScreen));
    public static readonly ClickHandler SearchAppBar = Register("--search-app-bar", () => new SearchAppBarDemo());
    public static readonly ClickHandler ContainedSearch = Register("--search-contained", () => new ExpandedSearchBarDemo(SearchPresentation.Contained));
    public static readonly ClickHandler ScrollField = Register("--scroll-fields", () => new ScrollFieldDemo());
    public static readonly ClickHandler Carousel = Register("--carousel", () => new CarouselDemo());

    public static readonly ClickHandler InsetFocusRing = Show(() => new InsetFocusRingDemo());
    public static readonly ClickHandler CompactDensity = Register("--density", () => new CompactDensityDemo());
    public static readonly ClickHandler SearchBar = Show(() => new SearchBarDemo());
    public static readonly ClickHandler NavigationDrawer = Show(() => new NavigationDrawerDemo());
    public static readonly ClickHandler ButtonGroup = Show(() => new ButtonGroupDemo());
    public static readonly ClickHandler Surface = Show(() => new SurfaceDemo());
    public static readonly ClickHandler TabRow = Show(() => new TabRowDemo());
    public static readonly ClickHandler ProgressIndicator = Show(() => new ProgressIndicatorDemo());
    public static readonly ClickHandler LoadingIndicator = Show(() => new LoadingIndicatorDemo());
    public static readonly ClickHandler PullToRefresh = Show(() => new PullToRefreshDemo());
    public static readonly ClickHandler ListItem = Show(() => new ListItemDemo());
    public static readonly ClickHandler FloatingToolbar = Show(() => new FloatingToolbarDemo());
    public static readonly ClickHandler ScrollBar = Show(() => new ScrollBarDemo());
    public static readonly ClickHandler AlertDialog = Show(() => new AlertDialogDemo());
    public static readonly ClickHandler PickerDialog = Show(() => new PickerDialogDemo());
    public static readonly ClickHandler Menu = Show(() => new MenuDemo());
    public static readonly ClickHandler Icon = Show(() => new IconDemo());
    public static readonly ClickHandler CommandBar = Show(() => new CommandBarDemo());
    public static readonly ClickHandler AdaptivePanes = Show(() => new PaneScaffoldDemo());
    public static readonly ClickHandler PaneScenes = Show(() => new PaneScenesDemo());
    public static readonly ClickHandler AdaptiveNavigation = Show(() => new AdaptiveNavigationDemo());
    public static readonly ClickHandler Snackbar = Show(() => new SnackbarDemo());
    public static readonly ClickHandler CheckBoxStroke = Show(() => new CheckBoxStrokeDemo());

    private static ClickHandler Register(string option, Func<Window> create)
    {
        Startup.Add(option, create);
        return Show(create);
    }

    private static ClickHandler Show(Func<Window> create) => (sender, _) =>
        create().Show((Window)TopLevel.GetTopLevel((Button)sender!)!);

    internal static Window CreateMainWindow(string[]? args)
    {
        if (args is not null)
        {
            foreach (var (option, create) in Startup)
                if (Array.IndexOf(args, option) >= 0)
                    return create();
        }
        return new MainWindow();
    }
}
