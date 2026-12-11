// NavigationSuiteScaffold.kt / NavigationSuite(navigationSuiteType, ..., content). Apache-2.0.
using System.Collections;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Metadata;
using Avalonia.VisualTree;
using SuiteType = Material3Expressive.Components.NavigationSuiteType;

namespace Material3Expressive.Components;

public enum NavigationSuiteVariant
{
    Expressive,
    Classic
}

/// <summary>Optional colors for the five Material surfaces used by the adaptive navigation suite.</summary>
public sealed record NavigationSuiteColors(
    Color? ShortNavigationBarContainerColor = null, Color? ShortNavigationBarContentColor = null,
    Color? WideNavigationRailContainerColor = null, Color? WideNavigationRailContentColor = null,
    Color? NavigationBarContainerColor = null, Color? NavigationBarContentColor = null,
    Color? NavigationRailContainerColor = null, Color? NavigationRailContentColor = null,
    Color? NavigationDrawerContainerColor = null, Color? NavigationDrawerContentColor = null);

/// <summary>Presents one destination collection in the Material navigation component for the current window.</summary>
public sealed class NavigationSuite : Decorator
{
    public static readonly StyledProperty<WindowPosture?> WindowPostureProperty =
        AvaloniaProperty.Register<NavigationSuite, WindowPosture?>(nameof(WindowPosture));
    public WindowPosture? WindowPosture { get => GetValue(WindowPostureProperty); set => SetValue(WindowPostureProperty, value); }

    public static readonly StyledProperty<NavigationSuiteVariant> VariantProperty =
        AvaloniaProperty.Register<NavigationSuite, NavigationSuiteVariant>(nameof(Variant));
    public NavigationSuiteVariant Variant { get => GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

    [Content] public AvaloniaList<object> Items { get; } = [];
    public static readonly StyledProperty<IEnumerable?> ItemsSourceProperty =
        AvaloniaProperty.Register<NavigationSuite, IEnumerable?>(nameof(ItemsSource));
    public IEnumerable? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> ItemTemplateProperty =
        AvaloniaProperty.Register<NavigationSuite, IDataTemplate?>(nameof(ItemTemplate));
    public IDataTemplate? ItemTemplate { get => GetValue(ItemTemplateProperty); set => SetValue(ItemTemplateProperty, value); }
    public static readonly StyledProperty<SuiteType?> NavigationSuiteTypeProperty =
        AvaloniaProperty.Register<NavigationSuite, SuiteType?>(nameof(NavigationSuiteType));
    public SuiteType? NavigationSuiteType { get => GetValue(NavigationSuiteTypeProperty); set => SetValue(NavigationSuiteTypeProperty, value); }

    public static readonly DirectProperty<NavigationSuite, SuiteType> EffectiveNavigationSuiteTypeProperty =
        AvaloniaProperty.RegisterDirect<NavigationSuite, SuiteType>(nameof(EffectiveNavigationSuiteType), suite => suite.EffectiveNavigationSuiteType);
    private SuiteType _effectiveType = SuiteType.None;
    public SuiteType EffectiveNavigationSuiteType => _effectiveType;

    public static readonly StyledProperty<object?> PrimaryActionContentProperty =
        NavigationSuiteScaffoldLayout.PrimaryActionContentProperty.AddOwner<NavigationSuite>();
    public object? PrimaryActionContent { get => GetValue(PrimaryActionContentProperty); set => SetValue(PrimaryActionContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> PrimaryActionContentTemplateProperty =
        NavigationSuiteScaffoldLayout.PrimaryActionContentTemplateProperty.AddOwner<NavigationSuite>();
    public IDataTemplate? PrimaryActionContentTemplate { get => GetValue(PrimaryActionContentTemplateProperty); set => SetValue(PrimaryActionContentTemplateProperty, value); }
    public static readonly StyledProperty<NavigationRailArrangement> VerticalArrangementProperty =
        AvaloniaProperty.Register<NavigationSuite, NavigationRailArrangement>(nameof(VerticalArrangement), NavigationRailArrangement.Top);
    public NavigationRailArrangement VerticalArrangement { get => GetValue(VerticalArrangementProperty); set => SetValue(VerticalArrangementProperty, value); }

    public static readonly StyledProperty<NavigationSuiteColors?> ColorsProperty =
        AvaloniaProperty.Register<NavigationSuite, NavigationSuiteColors?>(nameof(Colors));
    public NavigationSuiteColors? Colors { get => GetValue(ColorsProperty); set => SetValue(ColorsProperty, value); }

    private NavigationSuiteVariant _presentedVariant;
    private ItemsControl? _itemsHost;
    private ContentPresenter? _header;
    private TopLevel? _window;
    private NavigationSuiteScaffoldLayout? _layout;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        _layout = this.FindAncestorOfType<NavigationSuiteScaffoldLayout>();
        if (_layout is not null) _layout.PropertyChanged += HostChanged;
        if (_window is not null) _window.PropertyChanged += HostChanged;
        Present();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null) _window.PropertyChanged -= HostChanged;
        if (_layout is not null) _layout.PropertyChanged -= HostChanged;
        _window = null; _layout = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void HostChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (NavigationSuiteType is null && (e.Property == NavigationSuiteScaffoldLayout.NavigationSuiteTypeProperty ||
            (_layout is null && e.Property == TopLevel.ClientSizeProperty))) Present();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == NavigationSuiteTypeProperty || change.Property == WindowPostureProperty || change.Property == VariantProperty) Present();
        if (_itemsHost is not null && change.Property == ItemsSourceProperty) _itemsHost.ItemsSource = ItemsSource ?? Items;
        if (_itemsHost is not null && change.Property == ItemTemplateProperty) _itemsHost.ItemTemplate = ItemTemplate;
        if (_header is not null && Variant == NavigationSuiteVariant.Expressive && (change.Property == PrimaryActionContentProperty || change.Property == PrimaryActionContentTemplateProperty))
        {
            _header.Content = PrimaryActionContent;
            _header.ContentTemplate = PrimaryActionContentTemplate;
        }
        if (change.Property == ColorsProperty && Child is TemplatedControl surface) ApplyColors(surface);
        if (change.Property == VerticalArrangementProperty && Variant == NavigationSuiteVariant.Expressive)
        {
            if (Child is WideNavigationRail wide) wide.Arrangement = VerticalArrangement;
            if (_itemsHost?.ItemsPanelRoot is NavigationSuiteColumn column) column.InvalidateArrange();
        }
    }

    private void Present()
    {
        if (_window is null) return;
        var kind = NavigationSuiteType ?? _layout?.NavigationSuiteType ??
            NavigationSuiteScaffoldDefaults.SelectType(Variant, _window, WindowPosture);
        if (kind == _effectiveType && _presentedVariant == Variant) return;
        _presentedVariant = Variant;
        var classic = Variant == NavigationSuiteVariant.Classic;
        if (_itemsHost is not null) _itemsHost.ItemsSource = null;
        if (_header is not null) { _header.Content = null; _header.UpdateChild(); }
        Child = null; _itemsHost = null; _header = null;
        SetAndRaise(EffectiveNavigationSuiteTypeProperty, ref _effectiveType, kind);
        if (kind == SuiteType.None) return;

        TemplatedControl navigation;
        if (classic && kind == SuiteType.NavigationBar)
            navigation = _itemsHost = new NavigationBar();
        else if (classic && kind == SuiteType.NavigationRail)
            navigation = _itemsHost = new NavigationRail();
        else if (classic && kind == SuiteType.NavigationDrawer)
        {
            _itemsHost = new ItemsControl();
            navigation = new PermanentDrawerSheet { Content = _itemsHost, VerticalContentAlignment = VerticalAlignment.Stretch };
        }
        else if (kind is SuiteType.ShortNavigationBarCompact or SuiteType.ShortNavigationBarMedium or SuiteType.NavigationBar)
        {
            var bar = new ShortNavigationBar();
            if (kind == SuiteType.NavigationBar)
            {
                bar.MinHeight = NavigationSuiteScaffoldDefaults.TallNavigationBarHeight;
                bar.Classes.Add("suite-traditional");
            }
            navigation = _itemsHost = bar;
        }
        else
        {
            _header = new ContentPresenter { Content = classic ? null : PrimaryActionContent, ContentTemplate = classic ? null : PrimaryActionContentTemplate,
                HorizontalContentAlignment = HorizontalAlignment.Left, VerticalContentAlignment = VerticalAlignment.Top };
            switch (kind)
            {
                case SuiteType.WideNavigationRailCollapsed:
                case SuiteType.WideNavigationRailExpanded:
                    navigation = _itemsHost = new WideNavigationRail { Header = _header, Arrangement = classic ? NavigationRailArrangement.Top : VerticalArrangement,
                        State = new WideNavigationRailState(kind == SuiteType.WideNavigationRailExpanded ? WideNavigationRailValue.Expanded : WideNavigationRailValue.Collapsed) };
                    break;
                case SuiteType.NavigationRail:
                    navigation = _itemsHost = new NavigationRail { Header = _header, Classes = { "navigation-suite" } };
                    break;
                default:
                    _itemsHost = new ItemsControl { Classes = { "suite-drawer-items" } };
                    DockPanel.SetDock(_header, Dock.Top);
                    var column = new DockPanel { Children = { _header, _itemsHost } };
                    navigation = new PermanentDrawerSheet { Content = column, VerticalContentAlignment = VerticalAlignment.Stretch };
                    break;
            }
        }
        _itemsHost.ItemTemplate = ItemTemplate;
        _itemsHost.ItemsSource = ItemsSource ?? Items;
        ApplyColors(navigation);
        Child = navigation;
    }

    private void ApplyColors(TemplatedControl surface)
    {
        var colors = Colors;
        var (background, foreground) = _effectiveType switch
        {
            SuiteType.NavigationBar => (colors?.NavigationBarContainerColor, colors?.NavigationBarContentColor),
            SuiteType.NavigationRail => (colors?.NavigationRailContainerColor, colors?.NavigationRailContentColor),
            SuiteType.NavigationDrawer => (colors?.NavigationDrawerContainerColor, colors?.NavigationDrawerContentColor),
            SuiteType.WideNavigationRailCollapsed or SuiteType.WideNavigationRailExpanded =>
                (colors?.WideNavigationRailContainerColor, colors?.WideNavigationRailContentColor),
            _ => (colors?.ShortNavigationBarContainerColor, colors?.ShortNavigationBarContentColor)
        };
        if (background is { } bg) surface.Background = new SolidColorBrush(bg);
        else surface.ClearValue(TemplatedControl.BackgroundProperty);
        if (foreground is { } fg) surface.Foreground = new SolidColorBrush(fg);
        else surface.ClearValue(TemplatedControl.ForegroundProperty);
    }
}

// The regular rail and drawer insert weighted spacers for Center and Bottom only.
internal sealed class NavigationSuiteColumn : StackPanel
{
    protected override Size ArrangeOverride(Size finalSize)
    {
        var arrangement = this.FindAncestorOfType<NavigationSuite>()?.VerticalArrangement;
        if (arrangement != NavigationRailArrangement.Center && arrangement != NavigationRailArrangement.Bottom)
            return base.ArrangeOverride(finalSize);

        var scale = LayoutHelper.GetLayoutScale(this);
        int Px(double value) => Foundation.MathUtils.DipToPx(value, scale);
        var spacing = Px(Spacing);
        var total = Children.Sum(c => Px(c.DesiredSize.Height)) + Math.Max(0, Children.Count - 1) * spacing;
        var extra = Px(finalSize.Height) - total;
        var center = arrangement == NavigationRailArrangement.Center;
        var space = Math.Max(0, extra - (center ? 2 : 1) * spacing);
        // The first weighted spacer receives the signed rounding correction.
        var y = spacing + (center ? space / 2 : space);
        foreach (var child in Children)
        {
            var height = Px(child.DesiredSize.Height);
            child.Arrange(new Rect(0, y / scale, finalSize.Width, height / scale));
            y += height + spacing;
        }
        return finalSize;
    }
}
