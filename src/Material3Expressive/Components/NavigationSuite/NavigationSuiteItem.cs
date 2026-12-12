// NavigationSuiteScaffold.kt / NavigationSuiteItem and NavigationItemIcon. Apache-2.0.
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Templates;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.VisualTree;
using Material3Expressive.Foundation.Interaction;
using SuiteType = Material3Expressive.Components.NavigationSuiteType;

namespace Material3Expressive.Components;

public sealed record NavigationItemColors(Color SelectedIconColor, Color SelectedTextColorTopIconPosition,
    Color SelectedTextColorStartIconPosition, Color SelectedIndicatorColor, Color UnselectedIconColor,
    Color UnselectedTextColor, Color DisabledIconColor, Color DisabledTextColor);

public sealed record NavigationDrawerItemColors(Color? SelectedContainerColor = null, Color? UnselectedContainerColor = null,
    Color? SelectedIconColor = null, Color? UnselectedIconColor = null, Color? SelectedTextColor = null,
    Color? UnselectedTextColor = null, Color? SelectedBadgeColor = null, Color? UnselectedBadgeColor = null);

/// <summary>Per-component palettes for destinations in the classic navigation suite.</summary>
public sealed record NavigationSuiteItemColors(NavigationItemColors? NavigationBar = null,
    NavigationItemColors? NavigationRail = null, NavigationDrawerItemColors? NavigationDrawer = null);

/// <summary>A controlled Material navigation destination which presents the actual button for its navigation type.</summary>
public sealed class NavigationSuiteItem : Decorator, IShortNavigationBarItemHost
{
    public static readonly StyledProperty<object?> IconProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, object?>(nameof(Icon));
    public object? Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }

    public static readonly StyledProperty<object?> LabelProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, object?>(nameof(Label));
    public object? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }

    public static readonly StyledProperty<object?> BadgeProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, object?>(nameof(Badge));
    public object? Badge { get => GetValue(BadgeProperty); set => SetValue(BadgeProperty, value); }

    public static readonly StyledProperty<IDataTemplate?> IconTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, IDataTemplate?>(nameof(IconTemplate));
    public IDataTemplate? IconTemplate { get => GetValue(IconTemplateProperty); set => SetValue(IconTemplateProperty, value); }

    public static readonly StyledProperty<IDataTemplate?> LabelTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, IDataTemplate?>(nameof(LabelTemplate));
    public IDataTemplate? LabelTemplate { get => GetValue(LabelTemplateProperty); set => SetValue(LabelTemplateProperty, value); }

    public static readonly StyledProperty<IDataTemplate?> BadgeTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, IDataTemplate?>(nameof(BadgeTemplate));
    public IDataTemplate? BadgeTemplate { get => GetValue(BadgeTemplateProperty); set => SetValue(BadgeTemplateProperty, value); }

    public static readonly StyledProperty<bool> IsSelectedProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, bool>(nameof(IsSelected));
    public bool IsSelected { get => GetValue(IsSelectedProperty); set => SetValue(IsSelectedProperty, value); }

    public static readonly StyledProperty<bool> ItemEnabledProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, bool>(nameof(ItemEnabled), true);
    public bool ItemEnabled { get => GetValue(ItemEnabledProperty); set => SetValue(ItemEnabledProperty, value); }

    public static readonly StyledProperty<MaterialInteractionSource?> InteractionSourceProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, MaterialInteractionSource?>(nameof(InteractionSource));
    public MaterialInteractionSource? InteractionSource { get => GetValue(InteractionSourceProperty); set => SetValue(InteractionSourceProperty, value); }

    public static readonly StyledProperty<NavigationItemColors?> ColorsProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, NavigationItemColors?>(nameof(Colors));
    public NavigationItemColors? Colors { get => GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }

    public static readonly StyledProperty<NavigationSuiteType?> NavigationSuiteTypeProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, NavigationSuiteType?>(nameof(NavigationSuiteType));
    public NavigationSuiteType? NavigationSuiteType { get => GetValue(NavigationSuiteTypeProperty); set => SetValue(NavigationSuiteTypeProperty, value); }

    public static readonly StyledProperty<bool> AlwaysShowLabelProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, bool>(nameof(AlwaysShowLabel), true);
    public bool AlwaysShowLabel { get => GetValue(AlwaysShowLabelProperty); set => SetValue(AlwaysShowLabelProperty, value); }

    public static readonly StyledProperty<NavigationSuiteItemColors?> ClassicColorsProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, NavigationSuiteItemColors?>(nameof(ClassicColors));
    public NavigationSuiteItemColors? ClassicColors { get => GetValue(ClassicColorsProperty); set => SetValue(ClassicColorsProperty, value); }

    public static readonly StyledProperty<ICommand?> CommandProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, ICommand?>(nameof(Command));
    public ICommand? Command { get => GetValue(CommandProperty); set => SetValue(CommandProperty, value); }

    public static readonly StyledProperty<object?> CommandParameterProperty =
        AvaloniaProperty.Register<NavigationSuiteItem, object?>(nameof(CommandParameter));
    public object? CommandParameter { get => GetValue(CommandParameterProperty); set => SetValue(CommandParameterProperty, value); }

    public event EventHandler<RoutedEventArgs> Click { add => AddHandler(Button.ClickEvent, value); remove => RemoveHandler(Button.ClickEvent, value); }

    private TopLevel? _window;
    private NavigationSuiteScaffoldLayout? _layout;
    private NavigationSuite? _suite;
    private BadgedBox? _badgedIcon;
    private SuiteType _kind;
    private bool _classic;
    private readonly TextBlock _emptyLabel = new() { Text = "" };

    private const double TallBarItemTopPadding = 8;

    (ShortNavigationBarItem? Item, int Top) IShortNavigationBarItemHost.GetItemForMeasure(double scale) =>
        (Child as ShortNavigationBarItem, _kind == SuiteType.NavigationBar
            ? Foundation.MathUtils.DipToPx(TallBarItemTopPadding, scale) : 0);

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _layout = this.FindAncestorOfType<NavigationSuiteScaffoldLayout>();
        _suite = this.FindAncestorOfType<NavigationSuite>();
        if (_suite is not null) _suite.PropertyChanged += LayoutChanged;
        if (_layout is not null) _layout.PropertyChanged += LayoutChanged;
        if (_window is not null) _window.PropertyChanged += WindowChanged;
        Present();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_suite is not null) _suite.PropertyChanged -= LayoutChanged;
        _suite = null;
        if (_layout is not null) _layout.PropertyChanged -= LayoutChanged;
        if (_window is not null) _window.PropertyChanged -= WindowChanged;
        _layout = null;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void LayoutChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (NavigationSuiteType is null && (e.Property == NavigationSuiteScaffoldLayout.NavigationSuiteTypeProperty || e.Property == NavigationSuite.EffectiveNavigationSuiteTypeProperty)) Present();
    }
    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (_layout is null && NavigationSuiteType is null && e.Property == TopLevel.ClientSizeProperty) Present();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NavigationSuiteTypeProperty) Present();
        else if (Child is Button item && change.Property.OwnerType == typeof(NavigationSuiteItem))
        {
            if (change.Property == ColorsProperty || change.Property == ClassicColorsProperty) ApplyColors(item);
            else Configure(item);
        }
    }

    private void Present()
    {
        if (_window is null) return;
        var kind = NavigationSuiteType ?? _suite?.EffectiveNavigationSuiteType ?? _layout?.NavigationSuiteType ??
            NavigationSuiteScaffoldDefaults.NavigationSuiteTypeFor(WindowSizeClass.Calculate(_window));
        var classic = _suite?.Variant == NavigationSuiteVariant.Classic;
        if (Child is Button && kind == _kind && classic == _classic) return;
        _classic = classic;
        var previous = _kind;
        _kind = kind;
        if (Child is Button current &&
            ((kind is SuiteType.ShortNavigationBarCompact or SuiteType.ShortNavigationBarMedium &&
              previous is SuiteType.ShortNavigationBarCompact or SuiteType.ShortNavigationBarMedium) ||
             (kind is SuiteType.WideNavigationRailCollapsed or SuiteType.WideNavigationRailExpanded &&
              previous is SuiteType.WideNavigationRailCollapsed or SuiteType.WideNavigationRailExpanded)))
        {
            Configure(current);
            return;
        }
        if (Child is Button old)
        {
            // Release the actual slot controls before inserting them into a different template.
            switch (old)
            {
                case NavigationBarItem b: b.Icon = b.Label = null; break;
                case ShortNavigationBarItem s: s.Icon = s.Label = null; break;
                case WideNavigationRailItem w: w.Icon = w.Label = null; break;
                case NavigationRailItem r: r.Icon = r.Label = null; break;
                case NavigationDrawerItem d: d.Icon = d.Badge = d.Content = null; break;
            }
            foreach (var presenter in old.GetVisualDescendants().OfType<ContentPresenter>().ToArray()) presenter.UpdateChild();
            Child = null;
        }
        Button? button = kind switch
        {
            SuiteType.ShortNavigationBarCompact or SuiteType.ShortNavigationBarMedium => new ShortNavigationBarItem(),
            SuiteType.NavigationBar when classic => new NavigationBarItem(),
            SuiteType.NavigationBar => new ShortNavigationBarItem { Margin = new Thickness(0, TallBarItemTopPadding, 0, 0), Classes = { "suite-traditional" } },
            SuiteType.WideNavigationRailCollapsed or SuiteType.WideNavigationRailExpanded => new WideNavigationRailItem(),
            SuiteType.NavigationRail => new NavigationRailItem(),
            SuiteType.NavigationDrawer => new NavigationDrawerItem(),
            _ => null
        };
        if (button is null)
        {
            ReleaseBadgedIcon();
            return;
        }
        // The public slot owns the modifier bounds, including an explicit width.
        button.HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Stretch;
        Configure(button);
        ApplyColors(button);
        Child = button;
    }

    private void Configure(Button button)
    {
        var useBadge = button is not NavigationDrawerItem && (Badge is not null || BadgeTemplate is not null);
        if (useBadge && _badgedIcon is null)
        {
            // A direct icon may already belong to the active button's presenter.
            // Detach it before BadgedBox takes logical ownership.
            switch (button)
            {
                case NavigationBarItem b: b.Icon = null; break;
                case ShortNavigationBarItem s: s.Icon = null; break;
                case WideNavigationRailItem w: w.Icon = null; break;
                case NavigationRailItem r: r.Icon = null; break;
            }
            foreach (var presenter in button.GetVisualDescendants().OfType<ContentPresenter>().ToArray()) presenter.UpdateChild();
        }
        object? icon = Icon;
        if (useBadge)
        {
            _badgedIcon ??= new BadgedBox();
            _badgedIcon.Content = Icon;
            _badgedIcon.ContentTemplate = IconTemplate;
            _badgedIcon.Badge = Badge;
            _badgedIcon.BadgeTemplate = BadgeTemplate;
            icon = _badgedIcon;
        }
        else ReleaseBadgedIcon();
        var iconTemplate = useBadge ? null : IconTemplate;
        button.Command = Command;
        button.CommandParameter = CommandParameter;
        button.IsEnabled = button is NavigationDrawerItem || ItemEnabled;
        switch (button)
        {
            case NavigationBarItem b:
                b.Icon = icon; b.IconTemplate = iconTemplate; b.Label = Label; b.LabelTemplate = LabelTemplate;
                b.IsSelected = IsSelected; b.InteractionSource = InteractionSource; b.AlwaysShowLabel = AlwaysShowLabel;
                break;
            case ShortNavigationBarItem s:
                s.Icon = icon; s.IconTemplate = iconTemplate; s.Label = Label; s.LabelTemplate = LabelTemplate;
                s.IsSelected = IsSelected; s.InteractionSource = InteractionSource;
                s.IconPosition = _kind == SuiteType.ShortNavigationBarMedium ? NavigationItemIconPosition.Start : NavigationItemIconPosition.Top;
                break;
            case WideNavigationRailItem w:
                w.Icon = icon; w.IconTemplate = iconTemplate; w.Label = Label; w.LabelTemplate = LabelTemplate;
                w.IsSelected = IsSelected; w.InteractionSource = InteractionSource;
                w.RailExpanded = _kind == SuiteType.WideNavigationRailExpanded;
                break;
            case NavigationRailItem r:
                r.Icon = icon; r.IconTemplate = iconTemplate; r.Label = Label; r.LabelTemplate = LabelTemplate;
                r.IsSelected = IsSelected; r.InteractionSource = InteractionSource; r.AlwaysShowLabel = !_classic || AlwaysShowLabel;
                break;
            case NavigationDrawerItem d:
                d.Icon = Icon; d.IconTemplate = IconTemplate; d.Badge = Badge; d.BadgeTemplate = BadgeTemplate;
                d.Content = Label ?? (LabelTemplate is null ? _emptyLabel : null); d.ContentTemplate = LabelTemplate;
                d.IsSelected = IsSelected; d.InteractionSource = InteractionSource;
                break;
        }
    }

    private void ReleaseBadgedIcon()
    {
        if (_badgedIcon is null) return;
        _badgedIcon.Content = _badgedIcon.Badge = null;
        foreach (var presenter in _badgedIcon.GetVisualDescendants().OfType<ContentPresenter>().ToArray()) presenter.UpdateChild();
        _badgedIcon = null;
    }

    private void ApplyColors(Button item)
    {
        var colors = !_classic ? Colors : _kind switch
        {
            SuiteType.NavigationBar => ClassicColors?.NavigationBar,
            SuiteType.NavigationRail => ClassicColors?.NavigationRail,
            _ => null
        };
        void Apply(StyledProperty<Color> property, Color? color)
        {
            if (color is { } value) item.SetValue(property, value);
            else item.ClearValue(property);
        }
        switch (item)
        {
            case NavigationBarItem:
                Apply(NavigationBarItem.SelectedIconColorProperty, colors?.SelectedIconColor);
                Apply(NavigationBarItem.SelectedTextColorProperty, colors?.SelectedTextColorTopIconPosition);
                Apply(NavigationBarItem.IndicatorColorProperty, colors?.SelectedIndicatorColor);
                Apply(NavigationBarItem.UnselectedIconColorProperty, colors?.UnselectedIconColor);
                Apply(NavigationBarItem.UnselectedTextColorProperty, colors?.UnselectedTextColor);
                Apply(NavigationBarItem.DisabledIconColorProperty, colors?.DisabledIconColor);
                Apply(NavigationBarItem.DisabledTextColorProperty, colors?.DisabledTextColor);
                break;
            case ShortNavigationBarItem:
                Apply(ShortNavigationBarItem.SelectedIconColorProperty, colors?.SelectedIconColor);
                Apply(ShortNavigationBarItem.SelectedTextColorTopIconPositionProperty, colors?.SelectedTextColorTopIconPosition);
                Apply(ShortNavigationBarItem.SelectedTextColorStartIconPositionProperty, colors?.SelectedTextColorStartIconPosition);
                Apply(ShortNavigationBarItem.IndicatorColorProperty, colors?.SelectedIndicatorColor);
                Apply(ShortNavigationBarItem.UnselectedIconColorProperty, colors?.UnselectedIconColor);
                Apply(ShortNavigationBarItem.UnselectedTextColorProperty, colors?.UnselectedTextColor);
                Apply(ShortNavigationBarItem.DisabledIconColorProperty, colors?.DisabledIconColor);
                Apply(ShortNavigationBarItem.DisabledTextColorProperty, colors?.DisabledTextColor);
                break;
            case WideNavigationRailItem:
                Apply(WideNavigationRailItem.SelectedIconColorProperty, colors?.SelectedIconColor);
                Apply(WideNavigationRailItem.SelectedTextColorTopIconPositionProperty, colors?.SelectedTextColorTopIconPosition);
                Apply(WideNavigationRailItem.SelectedTextColorStartIconPositionProperty, colors?.SelectedTextColorStartIconPosition);
                Apply(WideNavigationRailItem.IndicatorColorProperty, colors?.SelectedIndicatorColor);
                Apply(WideNavigationRailItem.UnselectedIconColorProperty, colors?.UnselectedIconColor);
                Apply(WideNavigationRailItem.UnselectedTextColorProperty, colors?.UnselectedTextColor);
                Apply(WideNavigationRailItem.DisabledIconColorProperty, colors?.DisabledIconColor);
                Apply(WideNavigationRailItem.DisabledTextColorProperty, colors?.DisabledTextColor);
                break;
            case NavigationRailItem:
                Apply(NavigationRailItem.SelectedIconColorProperty, colors?.SelectedIconColor);
                Apply(NavigationRailItem.SelectedTextColorProperty, colors?.SelectedTextColorTopIconPosition);
                Apply(NavigationRailItem.IndicatorColorProperty, colors?.SelectedIndicatorColor);
                Apply(NavigationRailItem.UnselectedIconColorProperty, colors?.UnselectedIconColor);
                Apply(NavigationRailItem.UnselectedTextColorProperty, colors?.UnselectedTextColor);
                Apply(NavigationRailItem.DisabledIconColorProperty, colors?.DisabledIconColor);
                Apply(NavigationRailItem.DisabledTextColorProperty, colors?.DisabledTextColor);
                break;
            case NavigationDrawerItem:
                var drawer = _classic ? ClassicColors?.NavigationDrawer : null;
                Apply(NavigationDrawerItem.UnselectedContainerColorProperty, drawer?.UnselectedContainerColor);
                Apply(NavigationDrawerItem.SelectedBadgeColorProperty, drawer?.SelectedBadgeColor ?? drawer?.SelectedTextColor);
                Apply(NavigationDrawerItem.UnselectedBadgeColorProperty, drawer?.UnselectedBadgeColor ?? drawer?.UnselectedTextColor);
                Apply(NavigationDrawerItem.SelectedIconColorProperty, drawer?.SelectedIconColor ?? colors?.SelectedIconColor);
                Apply(NavigationDrawerItem.SelectedTextColorProperty, drawer?.SelectedTextColor ?? colors?.SelectedTextColorStartIconPosition);
                Apply(NavigationDrawerItem.SelectedContainerColorProperty, drawer?.SelectedContainerColor ?? colors?.SelectedIndicatorColor);
                Apply(NavigationDrawerItem.UnselectedIconColorProperty, drawer?.UnselectedIconColor ?? colors?.UnselectedIconColor);
                Apply(NavigationDrawerItem.UnselectedTextColorProperty, drawer?.UnselectedTextColor ?? colors?.UnselectedTextColor);
                break;
        }
    }
}
