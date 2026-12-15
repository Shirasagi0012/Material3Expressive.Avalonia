using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia.Controls;

namespace Material3Expressive.Catalog;

internal static class DemoWindows
{
    // Declaration order preserves switch priority. The window list sorts by caption separately.
    internal static readonly IReadOnlyList<(string Caption, string? Option, Func<Window> Create)> Entries =
    [
        ("AppBar demo", "--app-bars", () => new AppBarDemo()),
        ("Modal bottom sheet", "--modal-bottom-sheet", () => new ModalBottomSheetDemo()),
        ("Bottom sheet", "--bottom-sheet", () => new BottomSheetDemo()),
        ("Persistent bottom sheet", "--bottom-sheet-scaffold", () => new BottomSheetScaffoldDemo()),
        ("Swipe to dismiss", "--swipe-to-dismiss", () => new SwipeToDismissDemo()),
        ("Drag handle demo", "--drag-handles", () => new DragHandleDemo()),
        ("Tooltip demo", "--tooltips", () => new TooltipDemo()),
        ("SecureTextField demo", "--secure-text-fields", () => new SecureTextFieldDemo()),
        ("Menu bar demo", "--menu-bar", () => new MenuBarDemo()),
        ("Expander demo", "--expanders", () => new ExpanderDemo()),
        ("GroupBox demo", "--group-boxes", () => new GroupBoxDemo()),
        ("DropDownButton demo", "--drop-down-buttons", () => new DropDownButtonDemo()),
        ("HyperlinkButton demo", "--hyperlink-buttons", () => new HyperlinkButtonDemo()),
        ("RepeatButton demo", "--repeat-buttons", () => new RepeatButtonDemo()),
        ("NumericUpDown demo", "--numeric-up-down", () => new NumericUpDownDemo()),
        ("TextField demo", "--text-fields", () => new TextFieldDemo()),
        ("Date / time pickers", "--date-time-pickers", () => new DateTimePickerDemo()),
        ("ComboBox demo", "--combo-box", () => new ComboBoxDemo()),
        ("Search popup", "--search-popup", () => new ExpandedSearchBarDemo()),
        ("Search popup with gap", "--search-gap", () => new ExpandedSearchBarDemo(SearchPresentation.Gap)),
        ("Full-screen search", "--search-full-screen", () => new ExpandedSearchBarDemo(SearchPresentation.FullScreen)),
        ("Search app bar", "--search-app-bar", () => new SearchAppBarDemo()),
        ("Contained search", "--search-contained", () => new ExpandedSearchBarDemo(SearchPresentation.Contained)),
        ("Scroll fields", "--scroll-fields", () => new ScrollFieldDemo()),
        ("Multi-aspect carousel", "--carousel", () => new CarouselDemo()),
        ("Inset focus ring demo", null, () => new InsetFocusRingDemo()),
        ("Layout density demo", "--density", () => new CompactDensityDemo()),
        ("Docked search", null, () => new SearchBarDemo()),
        ("Navigation drawers", null, () => new NavigationDrawerDemo()),
        ("ButtonGroup demo", null, () => new ButtonGroupDemo()),
        ("Interactive surfaces", null, () => new SurfaceDemo()),
        ("TabRow demo", null, () => new TabRowDemo()),
        ("Progress Indicator demo", null, () => new ProgressIndicatorDemo()),
        ("Loading Indicator demo", null, () => new LoadingIndicatorDemo()),
        ("Pull to refresh indicators", null, () => new PullToRefreshDemo()),
        ("List items demo", null, () => new ListItemDemo()),
        ("FloatingToolbar demo", null, () => new FloatingToolbarDemo()),
        ("ScrollBar demo", null, () => new ScrollBarDemo()),
        ("AlertDialog demo", null, () => new AlertDialogDemo()),
        ("Picker dialogs demo", null, () => new PickerDialogDemo()),
        ("Menu / DropdownMenu demo", null, () => new MenuDemo()),
        ("Bitmap / vector icons", null, () => new IconDemo()),
        ("CommandBar demo", null, () => new CommandBarDemo()),
        ("Adaptive panes", null, () => new PaneScaffoldDemo()),
        ("Adaptive navigation scenes", null, () => new PaneScenesDemo()),
        ("Adaptive navigation", null, () => new AdaptiveNavigationDemo()),
        ("Snackbar demo", null, () => new SnackbarDemo()),
    ];

    internal static IEnumerable<Button> Buttons(Window owner)
    {
        foreach (var entry in Entries.OrderBy(item => item.Caption, StringComparer.OrdinalIgnoreCase))
        {
            var button = new Button { Content = entry.Caption };
            button.Click += (_, _) => entry.Create().Show(owner);
            yield return button;
        }
    }

    internal static Window CreateMainWindow(string[]? args)
    {
        if (args is not null)
        {
            foreach (var (_, option, create) in Entries)
                if (option is not null && Array.IndexOf(args, option) >= 0)
                    return create();
        }
        var window = new MainWindow();
        if (args?.Contains("--trace-rail-layout", StringComparer.Ordinal) == true)
            window.EnableRailTracing();
        return window;
    }
}
