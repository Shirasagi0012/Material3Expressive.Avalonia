using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Chrome;
using Avalonia.Controls.Embedding;
using Avalonia.Controls.Notifications;
using Avalonia.Controls.Primitives;
using Avalonia.Dialogs;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Material3Expressive.Styles;
using Xunit;

namespace Material3Expressive.Tests;

public sealed class MaterialThemeCoverageTests
{
    // Type keys from Avalonia 12.1.5 FluentTheme.xaml and its default include/merge closure,
    // rooted at Controls/FluentControls.xaml for controls. Review this list on Avalonia upgrades.
    private static readonly Type[] NativeThemeKeys =
    [
        typeof(AdornerLayer), typeof(AutoCompleteBox), typeof(Button), typeof(ButtonSpinner),
        typeof(Calendar), typeof(CalendarButton), typeof(CalendarDatePicker), typeof(CalendarDayButton),
        typeof(CalendarItem), typeof(Carousel), typeof(CarouselPage), typeof(CheckBox),
        typeof(ComboBox), typeof(ComboBoxItem), typeof(CommandBar), typeof(CommandBarButton),
        typeof(CommandBarSeparator), typeof(CommandBarToggleButton), typeof(ContentPage), typeof(ContextMenu),
        typeof(DataValidationErrors), typeof(DatePicker), typeof(DatePickerPresenter), typeof(DrawerPage),
        typeof(DropDownButton), typeof(EmbeddableControlRoot), typeof(Expander), typeof(FlyoutPresenter),
        typeof(GridSplitter), typeof(GroupBox), typeof(HeaderedContentControl), typeof(HyperlinkButton),
        typeof(ItemsControl), typeof(Label), typeof(ListBox), typeof(ListBoxItem),
        typeof(ManagedFileChooser), typeof(ManagedFileChooserOverwritePrompt), typeof(Menu), typeof(MenuFlyoutPresenter),
        typeof(MenuItem), typeof(NavigationPage), typeof(NotificationCard), typeof(NumericUpDown),
        typeof(OverlayPopupHost), typeof(PathIcon), typeof(PipsPager), typeof(PopupRoot),
        typeof(ProgressBar), typeof(RadioButton), typeof(RefreshContainer), typeof(RefreshVisualizer),
        typeof(RepeatButton), typeof(ScrollBar), typeof(ScrollViewer), typeof(SelectableTextBlock),
        typeof(Separator), typeof(Slider), typeof(SplitButton), typeof(SplitView),
        typeof(TabControl), typeof(TabItem), typeof(TabStrip), typeof(TabStripItem),
        typeof(TabbedPage), typeof(TableView), typeof(TableViewCell), typeof(TableViewColumnHeader),
        typeof(TableViewRow), typeof(TextBox), typeof(TextSelectionHandle), typeof(ThemeVariantScope),
        typeof(TimePicker), typeof(TimePickerPresenter), typeof(ToggleButton), typeof(ToggleSwitch),
        typeof(ToolTip), typeof(TransitioningContentControl), typeof(TreeView), typeof(TreeViewItem),
        typeof(Window), typeof(WindowDrawnDecorations), typeof(WindowNotificationManager),
    ];

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void MaterialThemeAloneResolvesNativeThemesAndResources(bool dark)
    {
        var app = Application.Current!;
        var material = new MaterialTheme();
        var variant = dark ? ThemeVariant.Dark : ThemeVariant.Light;
        var originalVariant = app.RequestedThemeVariant;
        Assert.Empty(app.Styles);
        app.Styles.Add(material);
        try
        {
            app.RequestedThemeVariant = variant;
            Assert.Equal(variant, app.ActualThemeVariant);
            foreach (var key in NativeThemeKeys)
            {
                var theme = Resolve<ControlTheme>(key);
                Assert.Equal(key, theme.TargetType);
            }

            // NavigationPage looks up the menu icon by name. The Material templates also
            // reference the other navigation glyphs, the copy flyout, and the overridable labels.
            Resolve<StreamGeometry>("NavigationPageMenuIcon");
            Resolve<StreamGeometry>("NavigationPageBackIcon");
            Resolve<StreamGeometry>("DrawerPaneButtonIcon");
            Resolve<MenuFlyout>("SelectableTextBlockContextFlyout");
            foreach (var suffix in new[]
                     {
                         "ScrollHere", "Top", "Bottom", "PageUp", "PageDown", "ScrollUp", "ScrollDown",
                         "LeftEdge", "RightEdge", "PageLeft", "PageRight", "ScrollLeft", "ScrollRight", "Position",
                     })
                Assert.False(string.IsNullOrWhiteSpace(Resolve<string>("StringScrollBar" + suffix)), suffix);
            foreach (var suffix in new[]
                     {
                         "FileNamePlaceholder", "ShowHiddenFilesText", "OkText", "CancelText",
                         "NameColumn", "DateModifiedColumn", "TypeColumn", "SizeColumn", "GoUpText", "RefreshText",
                         "OverwritePromptFileAlreadyExistsText", "OverwritePromptConfirmText", "OverwritePromptCancelText",
                     })
                Assert.False(string.IsNullOrWhiteSpace(Resolve<string>("StringManagedFileChooser" + suffix)), suffix);
        }
        finally
        {
            app.RequestedThemeVariant = originalVariant;
            app.Styles.Remove(material);
        }

        T Resolve<T>(object key)
        {
            Assert.True(app.TryFindResource(key, variant, out var resource) && resource is T,
                $"{variant}: {key} did not resolve to {typeof(T).Name}.");
            Assert.True(material.TryGetResource(key, variant, out var expected) && ReferenceEquals(resource, expected),
                $"{variant}: {key} was not resolved from MaterialTheme.");
            return (T)resource!;
        }
    }
}
