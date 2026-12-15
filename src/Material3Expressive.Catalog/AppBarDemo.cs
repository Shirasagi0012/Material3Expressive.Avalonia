using Material3Expressive.Foundation;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Rendering;
using MaterialSymbols;
using SmoothScroll.Avalonia.Controls;
using System.Linq;

namespace Material3Expressive.Catalog;

public sealed class AppBarDemo : Window
{
    private readonly Scaffold _screen = new();
    private readonly TopAppBarState _top = new();
    private readonly BottomAppBarState _bottom = new();
    private readonly ScrollViewer _bodyScroll = new()
    {
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
    };
    private readonly ComboBox _variant = new() { ItemsSource = new[] { "TopAppBar", "CenterAlignedTopAppBar", "MediumTopAppBar", "LargeTopAppBar", "MediumFlexibleTopAppBar", "LargeFlexibleTopAppBar", "TwoRowsTopAppBar" }, SelectedIndex = 4 };
    private readonly ComboBox _behavior = new() { ItemsSource = new[] { "pinned", "enterAlways", "exitUntilCollapsed" }, SelectedIndex = 2 };
    private readonly CheckBox _flexible = new() { Content = "Docked toolbar (flexible bottom)" };
    private readonly ComboBox _arrangement = new() { ItemsSource = new[] { "SpaceEvenly", "Centered spacing", "Absolute left", "Absolute spacing", "Overlap" }, SelectedIndex = 0 };
    private readonly CheckBox _custom = new() { Content = "Custom bottom content" };
    private readonly CheckBox _rtl = new() { Content = "RTL" };
    private readonly CheckBox _nested = new() { Content = "Nested scrolling" };
    public AppBarDemo()
    {
        Title = "AppBar"; Width = 820; Height = 680;
        var body = new Border { Child = _bodyScroll };
        body.Bind(Border.WidthProperty, new Avalonia.Data.Binding("Bounds.Width") { Source = _screen });
        body.Bind(Border.HeightProperty, new Avalonia.Data.Binding("Bounds.Height") { Source = _screen });
        body.Bind(Border.PaddingProperty, _screen.GetObservable(Scaffold.ContentPaddingProperty));
        body.Bind(MaterialWindowInsets.ConsumePaddingProperty, _screen.GetObservable(Scaffold.ContentPaddingProperty));
        _screen.Content = body;
        var overscroll = new CheckBox { Content = "Touch overscroll" };
        overscroll.IsCheckedChanged += (_, _) =>
            AppBarScrollScope.SetIsOverscrollEnabled(_bodyScroll, overscroll.IsChecked == true);
        var zoom = new CheckBox { Content = "Zoom (Ctrl + wheel)" };
        zoom.IsCheckedChanged += (_, _) =>
        {
            if (_bodyScroll.Presenter is not ScrollViewerPresenter presenter) return;
            presenter.IsZoomEnabled = zoom.IsChecked == true;
            if (!presenter.IsZoomEnabled) presenter.ZoomTo(1, isAnimated: false);
        };
        var options = new WrapPanel
        {
            Margin = new Thickness(12),
            Children = { _variant, _behavior, _flexible, _arrangement, _custom, _rtl, _nested, overscroll, zoom },
        };
        var viewportDemo = new Button { Content = "Custom scrolling viewport" };
        viewportDemo.Click += (_, _) => new AppBarViewportDemo().Show(this);
        options.Children.Add(viewportDemo);
        Content = new Grid { RowDefinitions = new RowDefinitions("Auto,*"), Children = { options, _screen } };
        Grid.SetRow(_screen, 1);
        _variant.SelectionChanged += (_, _) => UpdateBars(); _behavior.SelectionChanged += (_, _) => UpdateBars();
        _arrangement.SelectionChanged += (_, _) => UpdateBottom();
        _flexible.IsCheckedChanged += (_, _) => UpdateBottom(); _custom.IsCheckedChanged += (_, _) => UpdateBottom();
        _rtl.IsCheckedChanged += (_, _) => _screen.FlowDirection = _rtl.IsChecked == true ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
        _nested.IsCheckedChanged += (_, _) => UpdateContent();
        UpdateContent();
        UpdateBars();
    }
    private void UpdateContent()
    {
        _bodyScroll.Offset = default;
        _top.HeightOffset = _top.ContentOffset = 0;
        _bottom.HeightOffset = _bottom.ContentOffset = 0;
        var content = new StackPanel { Spacing = 12, Margin = new Thickness(24) };
        content.Children.Add(new TextBlock
        {
            Text = "Scroll the content or drag a bar. Actions and FAB remain ordinary controls.",
            TextWrapping = TextWrapping.Wrap,
        });
        content.Children.Add(new TextBlock { Text = "Nested bottom bar Insets — content consumes the same Insets without adding them twice." });
        var requestedInsets = new Thickness(16, 12, 24, 20);
        foreach (var flexible in new[] { false, true })
        {
            BottomAppBar preview = flexible ? new FlexibleBottomAppBar() : new BottomAppBar();
            preview.WindowInsets = requestedInsets;
            preview.Items.Add(new MaterialWindowInsetsPadding { Insets = requestedInsets, Child = Action(MaterialSymbolCodepoint.Search, "Search") });
            preview.Items.Add(Action(MaterialSymbolCodepoint.Favorite, "Favorite"));
            var insetHost = new MaterialWindowInsetsPadding { Insets = new Thickness(8, 6, 12, 10), Child = preview };
            var toggle = new Button { Content = flexible ? "Flexible: toggle parent Insets" : "Bottom: toggle parent Insets" };
            toggle.Click += (_, _) => insetHost.Insets = insetHost.Insets.Top == 6 ? new Thickness(32) : new Thickness(8, 6, 12, 10);
            content.Children.Add(toggle); content.Children.Add(insetHost);
        }
        content.Children.Add(new TextBlock { Text = "Two-row top bar Insets — each title receives the consumption of its own row." });
        Control InsetTitle(string text) => new MaterialWindowInsetsPadding {
            Insets = requestedInsets, Child = new TextBlock { Text = text } };
        var topPreview = new TwoRowsTopAppBar { WindowInsets = requestedInsets,
            Title = InsetTitle("Expanded title"), CollapsedTitle = InsetTitle("Collapsed title"),
            NavigationIcon = new MaterialWindowInsetsPadding { Insets = requestedInsets, Child = Action(MaterialSymbolCodepoint.Menu, "Menu") } };
        var topInsets = new MaterialWindowInsetsPadding { Insets = new Thickness(8, 6, 12, 10), Child = topPreview };
        var topToggle = new Button { Content = "Top: toggle parent Insets" };
        topToggle.Click += (_, _) => topInsets.Insets = topInsets.Insets.Top == 6 ? new Thickness(32) : new Thickness(8, 6, 12, 10);
        content.Children.Add(topToggle); content.Children.Add(topInsets);
        var overflowStatus = new TextBlock { Text = "Use the actions or their overflow menu." };
        var overflowRow = CreateOverflowActions(overflowStatus);
        var overflowColumn = CreateOverflowActions(overflowStatus, vertical: true);
        var weightedBox = new AppBarActionBox { Weight = 1, Child = Action(MaterialSymbolCodepoint.Search, "Search") };
        var weightedBar = new FlexibleBottomAppBar { HorizontalArrangement = MaterialHorizontalArrangement.Start };
        weightedBar.Items.Add(weightedBox);
        weightedBar.Items.Add(Action(MaterialSymbolCodepoint.Favorite, "Favorite"));
        var fillAction = new CheckBox { Content = "Reserve the remaining width for Search", IsChecked = true };
        fillAction.IsCheckedChanged += (_, _) => weightedBox.Fill = fillAction.IsChecked == true;
        content.Children.Add(fillAction);
        content.Children.Add(weightedBar);
        var baselineBar = new BottomAppBar();
        baselineBar.Items.Add(new AppBarActionBox { AlignByBaseline = true, Child = new TextBlock { Text = "Departures", FontSize = 20 } });
        baselineBar.Items.Add(new AppBarActionBox { AlignByBaseline = true, Padding = new Thickness(12, 0), Child = new TextBlock { Text = "Local time", FontSize = 12 } });
        content.Children.Add(baselineBar);
        content.Children.Add(new TextBlock { Text = "Adaptive AppBarRow / AppBarColumn" });
        content.Children.Add(overflowRow);
        content.Children.Add(overflowColumn);
        content.Children.Add(overflowStatus);
        var independentIndicator = new AppBarOverflowIndicator
        {
            MenuState = overflowRow.MenuState, Description = "Open the row's overflow actions",
            Shape = new CutCornerShape(8), ContainerColor = Color.Parse("#E8DEF8"),
            ContentColor = Color.Parse("#1D192B"), DisabledContainerColor = Color.Parse("#E6E0E9"),
            DisabledContentColor = Color.Parse("#79747E"),
            HorizontalAlignment = HorizontalAlignment.Left
        };
        var enableIndicator = new CheckBox { Content = "Enable the independent overflow indicator", IsChecked = true };
        enableIndicator.IsCheckedChanged += (_, _) => independentIndicator.IsEnabled = enableIndicator.IsChecked == true;
        content.Children.Add(new TextBlock { Text = "Independent overflow indicator — shares the row's menu state and has its own shape, colors and tooltip." });
        content.Children.Add(independentIndicator); content.Children.Add(enableIndicator);
        // The default scene has one physical viewport, allowing the bars and body to share
        // compositor scrolling. Keep the existing nested-input demo available explicitly.
        if (_nested.IsChecked == true)
        {
            content.Children.Add(new ListBox { Height = 160,
                ItemsSource = Enumerable.Range(1, 60).Select(n => $"Embedded list item {n}") });
            content.Children.Add(new TextBox { Height = 120, AcceptsReturn = true,
                Text = string.Join('\n', Enumerable.Range(1, 40).Select(n => $"Embedded text line {n}")) });
        }
        for (var index = 1; index <= 10; index++)
            content.Children.Add(new Border
            {
                Height = 120, Padding = new Thickness(24), BorderThickness = new Thickness(1), BorderBrush = Brushes.Gray,
                Child = new TextBlock { Text = $"Scrollable content {index:00}", VerticalAlignment = VerticalAlignment.Center },
            });
        _bodyScroll.Content = content;
    }
    private static IconButton Action(MaterialSymbolCodepoint symbol, string name)
    {
        var button = new IconButton { Symbol = symbol };
        Avalonia.Automation.AutomationProperties.SetName(button, name); return button;
    }

    private static AppBarRow CreateOverflowActions(TextBlock? status = null, bool vertical = false)
    {
        AppBarRow actions = vertical ? new AppBarColumn { MaxHeight = 144 } : new AppBarRow { MaxWidth = 240, MaxItemCount = 3 };
        foreach (var (symbol, label) in new[] { (MaterialSymbolCodepoint.Search, "Search"), (MaterialSymbolCodepoint.Save, "Save"),
                     (MaterialSymbolCodepoint.Share, "Share") })
        {
            var action = new AppBarAction { Label = label, Icon = new MaterialSymbol { Symbol = symbol } };
            if (status is not null) action.Click += (_, _) => status.Text = $"{label} invoked";
            actions.Items.Add(action);
        }
        var favorite = new AppBarToggleAction { Label = "Favorite", Icon = new MaterialSymbol { Symbol = MaterialSymbolCodepoint.Favorite } };
        favorite.CheckedChangeRequested += (_, e) =>
        {
            favorite.IsChecked = e.Value;
            if (status is not null) status.Text = $"Favorite: {e.Value}";
        };
        actions.Items.Add(favorite);
        return actions;
    }
    private void UpdateBars()
    {
        _top.HeightOffset = 0; _top.ContentOffset = 0;
        TopAppBar bar = _variant.SelectedIndex switch { 1 => new CenterAlignedTopAppBar(), 2 => new MediumTopAppBar(), 3 => new LargeTopAppBar(),
            4 => new MediumFlexibleTopAppBar(), 5 => new LargeFlexibleTopAppBar(), 6 => new TwoRowsTopAppBar(), _ => new TopAppBar() };
        bar.Title = "Material 3 Expressive";
        if (_variant.SelectedIndex >= 4) bar.Subtitle = "Independent expanded and collapsed titles";
        bar.NavigationIcon = Action(MaterialSymbolCodepoint.Menu, "Menu");
        bar.Items.Add(CreateOverflowActions());
        bar.ScrollBehavior = new TopAppBarScrollBehavior((TopAppBarScrollMode)_behavior.SelectedIndex) { State = _top };
        _screen.TopBar = bar; UpdateBottom();
    }
    private void UpdateBottom()
    {
        _bottom.HeightOffset = 0; _bottom.ContentOffset = 0;
        BottomAppBar bar = _flexible.IsChecked == true ? new FlexibleBottomAppBar() : new BottomAppBar();
        if (bar is FlexibleBottomAppBar)
        {
            // Docked toolbar, mirroring Compose's ExitAlwaysBottomAppBarSpacedEvenly sample:
            // SpaceEvenly, no horizontal content padding, IconButtons around an embedded
            // FilledIconButton of width 56 as the primary action.
            bar.HorizontalArrangement = _arrangement.SelectedIndex switch
            {
                1 => MaterialHorizontalArrangement.SpacedBy(12, HorizontalAlignment.Center),
                2 => MaterialHorizontalArrangement.Absolute.Left,
                3 => MaterialHorizontalArrangement.Absolute.SpacedBy(12, HorizontalAlignment.Center),
                4 => MaterialHorizontalArrangement.SpacedBy(-8, HorizontalAlignment.Right),
                _ => MaterialHorizontalArrangement.SpaceEvenly
            };
            bar.ContentPadding = new Thickness(0, bar.ContentPadding.Top, 0, bar.ContentPadding.Bottom);
            var primary = Action(MaterialSymbolCodepoint.Add, "Add");
            primary.Width = 56;
            primary.Theme = (Avalonia.Styling.ControlTheme?)Application.Current?.FindResource("MaterialFilledIconButtonTheme");
            // Square shape from the token, bound like {m3:Token} so it follows token and theme changes.
            // The template draws TemplateBinding CornerRadius; the theme only feeds it at Style
            // priority from its internal ButtonThemeProperties.CornerRadius, so a local binding on the
            // public CornerRadius wins. No press morph applies unless MaterialButton.PressedCornerRadius is set.
            primary.Bind(TemplatedControl.CornerRadiusProperty,
                new Material3Expressive.Foundation.Tokens.TokenExtension(Material3Expressive.Tokens.MaterialTokens.Comp.IconButtonSmall.ContainerShapeSquare)
                    .ProvideValue(NoServices.Instance));
            bar.Items.Add(Action(MaterialSymbolCodepoint.ArrowBack, "Back"));
            bar.Items.Add(Action(MaterialSymbolCodepoint.ArrowForward, "Forward"));
            bar.Items.Add(primary);
            bar.Items.Add(Action(MaterialSymbolCodepoint.Tab, "Tabs"));
            bar.Items.Add(Action(MaterialSymbolCodepoint.MoreVert, "More"));
        }
        else
        {
            bar.Items.Add(Action(MaterialSymbolCodepoint.Favorite, "Favorite")); bar.Items.Add(Action(MaterialSymbolCodepoint.Search, "Search"));
            bar.FloatingActionButton = new FloatingActionButton { Icon = new MaterialSymbol { Symbol = MaterialSymbolCodepoint.Add } };
        }
        if (_custom.IsChecked == true) bar.CustomContent = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center,
            Children = { new TextBlock { Text = "Custom content replaces actions and FAB" }, new Button { Content = "Action" } } };
        bar.ScrollBehavior = new BottomAppBarScrollBehavior { State = _bottom };
        _screen.BottomBar = bar;
    }
    private sealed class NoServices : System.IServiceProvider
    {
        public static readonly NoServices Instance = new();
        public object? GetService(System.Type serviceType) => null;
    }
}
