// NavigationSuiteScaffold.kt / NavigationSuiteScaffold and navigationSuiteScaffoldConsumeWindowInsets. Apache-2.0.
using System.Collections;
using System.ComponentModel;
using Avalonia;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;
using Kind = Material3Expressive.Components.NavigationSuiteType;

namespace Material3Expressive.Components;

/// <summary>Adaptive Material page containing destinations, a primary action and a body.</summary>
public sealed class NavigationSuiteScaffold : ContentControl
{
    public static readonly StyledProperty<WindowPosture?> WindowPostureProperty =
        NavigationSuite.WindowPostureProperty.AddOwner<NavigationSuiteScaffold>();
    public WindowPosture? WindowPosture { get => GetValue(WindowPostureProperty); set => SetValue(WindowPostureProperty, value); }

    public static readonly StyledProperty<NavigationSuiteVariant> VariantProperty =
        NavigationSuite.VariantProperty.AddOwner<NavigationSuiteScaffold>();
    public NavigationSuiteVariant Variant { get => GetValue(VariantProperty); set => SetValue(VariantProperty, value); }

    public AvaloniaList<object> NavigationItems { get; } = [];
    public static readonly StyledProperty<IEnumerable?> NavigationItemsSourceProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffold, IEnumerable?>(nameof(NavigationItemsSource));
    public IEnumerable? NavigationItemsSource { get => GetValue(NavigationItemsSourceProperty); set => SetValue(NavigationItemsSourceProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> NavigationItemTemplateProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffold, IDataTemplate?>(nameof(NavigationItemTemplate));
    public IDataTemplate? NavigationItemTemplate { get => GetValue(NavigationItemTemplateProperty); set => SetValue(NavigationItemTemplateProperty, value); }
    public static readonly StyledProperty<Kind?> NavigationSuiteTypeProperty = NavigationSuite.NavigationSuiteTypeProperty.AddOwner<NavigationSuiteScaffold>();
    public Kind? NavigationSuiteType { get => GetValue(NavigationSuiteTypeProperty); set => SetValue(NavigationSuiteTypeProperty, value); }
    public static readonly StyledProperty<NavigationSuiteColors?> NavigationColorsProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffold, NavigationSuiteColors?>(nameof(NavigationColors));
    public NavigationSuiteColors? NavigationColors { get => GetValue(NavigationColorsProperty); set => SetValue(NavigationColorsProperty, value); }
    public static readonly StyledProperty<NavigationRailArrangement> NavigationItemVerticalArrangementProperty =
        AvaloniaProperty.Register<NavigationSuiteScaffold, NavigationRailArrangement>(nameof(NavigationItemVerticalArrangement), NavigationRailArrangement.Top);
    public NavigationRailArrangement NavigationItemVerticalArrangement { get => GetValue(NavigationItemVerticalArrangementProperty); set => SetValue(NavigationItemVerticalArrangementProperty, value); }
    public static readonly StyledProperty<object?> PrimaryActionContentProperty = NavigationSuite.PrimaryActionContentProperty.AddOwner<NavigationSuiteScaffold>();
    public object? PrimaryActionContent { get => GetValue(PrimaryActionContentProperty); set => SetValue(PrimaryActionContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> PrimaryActionContentTemplateProperty = NavigationSuite.PrimaryActionContentTemplateProperty.AddOwner<NavigationSuiteScaffold>();
    public IDataTemplate? PrimaryActionContentTemplate { get => GetValue(PrimaryActionContentTemplateProperty); set => SetValue(PrimaryActionContentTemplateProperty, value); }
    public static readonly StyledProperty<HorizontalAlignment> PrimaryActionContentHorizontalAlignmentProperty =
        NavigationSuiteScaffoldLayout.PrimaryActionContentHorizontalAlignmentProperty.AddOwner<NavigationSuiteScaffold>();
    public HorizontalAlignment PrimaryActionContentHorizontalAlignment { get => GetValue(PrimaryActionContentHorizontalAlignmentProperty); set => SetValue(PrimaryActionContentHorizontalAlignmentProperty, value); }
    public static readonly StyledProperty<INavigationSuiteScaffoldState> StateProperty = NavigationSuiteScaffoldLayout.StateProperty.AddOwner<NavigationSuiteScaffold>();
    public INavigationSuiteScaffoldState State { get => GetValue(StateProperty); set => SetValue(StateProperty, value ?? throw new ArgumentNullException(nameof(value))); }

    private TopLevel? _window;
    private NavigationSuiteScaffoldLayout? _layout;
    private NavigationSuite? _navigation;
    private ContentPresenter? _body, _side, _bottom, _activeAction;
    private IDisposable? _bodyParent;

    public NavigationSuiteScaffold()
    {
        SetCurrentValue(StateProperty, new NavigationSuiteScaffoldState());
        ResourcesChanged += (_, _) => UpdateInsets();
        ActualThemeVariantChanged += (_, _) => UpdateInsets();
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_body is not null) _body.PropertyChanged -= BodyChanged;
        _bodyParent?.Dispose();
        if (_activeAction is not null)
        {
            _activeAction.Content = null;
            _activeAction.ContentTemplate = null;
            _activeAction.UpdateChild();
        }
        if (_navigation is not null) _navigation.ItemsSource = null;
        _activeAction = null;
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<NavigationSuiteScaffoldLayout>("PART_Layout");
        _navigation = e.NameScope.Find<NavigationSuite>("PART_Navigation");
        _body = e.NameScope.Find<ContentPresenter>("PART_Body");
        _side = e.NameScope.Find<ContentPresenter>("PART_SideAction");
        _bottom = e.NameScope.Find<ContentPresenter>("PART_BottomAction");
        if (_body is not null) { _body.PropertyChanged += BodyChanged; BindBody(); }
        if (_navigation is not null) _navigation.ItemsSource = NavigationItemsSource ?? NavigationItems;
        UpdatePresentation();
    }

    private void BindBody()
    {
        _bodyParent?.Dispose();
        _bodyParent = _body?.Child is { } child ? MaterialWindowInsets.BindConsumptionParent(child, _body) : null;
    }

    private void BodyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == ContentPresenter.ChildProperty) BindBody();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _window = TopLevel.GetTopLevel(this);
        if (_window is not null) _window.PropertyChanged += WindowChanged;
        State.PropertyChanged += StateChanged;
        UpdatePresentation();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (_window is not null) _window.PropertyChanged -= WindowChanged;
        State.PropertyChanged -= StateChanged;
        _window = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void WindowChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (NavigationSuiteType is null && e.Property == TopLevel.ClientSizeProperty) UpdatePresentation();
    }
    private void StateChanged(object? sender, PropertyChangedEventArgs e) => UpdateInsets();

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == StateProperty && _window is not null)
        {
            if (change.OldValue is INavigationSuiteScaffoldState old) old.PropertyChanged -= StateChanged;
            State.PropertyChanged += StateChanged;
            UpdateInsets();
        }
        if (change.Property == FlowDirectionProperty) UpdateInsets();
        if (change.Property == NavigationItemsSourceProperty && _navigation is not null)
            _navigation.ItemsSource = NavigationItemsSource ?? NavigationItems;
        if (change.Property == NavigationSuiteTypeProperty || change.Property == WindowPostureProperty || change.Property == VariantProperty || change.Property == PrimaryActionContentProperty ||
            change.Property == PrimaryActionContentTemplateProperty) UpdatePresentation();
    }

    private void UpdatePresentation()
    {
        if (_layout is null || _window is null) return;
        var kind = NavigationSuiteType ?? NavigationSuiteScaffoldDefaults.SelectType(Variant, _window, WindowPosture);
        var action = Variant == NavigationSuiteVariant.Classic ? null : kind switch
        {
            Kind.None => null,
            Kind.NavigationBar or Kind.ShortNavigationBarCompact or Kind.ShortNavigationBarMedium => _bottom,
            _ => _side
        };
        if (_activeAction != action && _activeAction is not null)
        {
            _activeAction.Content = null;
            _activeAction.ContentTemplate = null;
            _activeAction.UpdateChild();
        }
        _activeAction = action;
        _layout.NavigationSuiteType = kind;
        if (action is not null)
        {
            action.ContentTemplate = PrimaryActionContentTemplate;
            action.Content = PrimaryActionContent;
        }
        UpdateInsets();
    }

    private void UpdateInsets()
    {
        if (_body is null || _layout is null || _window is null) return;
        var kind = _layout.NavigationSuiteType;
        var consumption = default(Thickness);
        if (State.CurrentValue != NavigationSuiteScaffoldValue.Hidden || State.IsAnimating)
        {
            var key = kind switch
            {
                Kind.ShortNavigationBarCompact or Kind.ShortNavigationBarMedium => MaterialTokens.Comp.ShortNavigationBar.WindowInsets,
                Kind.NavigationBar => MaterialTokens.Comp.NavigationBar.WindowInsets,
                Kind.NavigationRail => MaterialTokens.Comp.NavigationRail.WindowInsets,
                Kind.NavigationDrawer => MaterialTokens.Comp.NavigationDrawer.WindowInsets,
                Kind.WideNavigationRailExpanded or Kind.WideNavigationRailCollapsed => MaterialTokens.Comp.WideNavigationRail.WindowInsets,
                _ => null
            };
            var insets = key is not null && TokenResolver.TryResolve(this, key, ActualThemeVariant, out var value)
                && value is Thickness resolved ? resolved : default;
            double BarHeight(MaterialTokenKey<double> heightKey, double fallback) =>
                TokenResolver.TryResolve(this, heightKey, ActualThemeVariant, out var height) && height is double dip ? dip : fallback;
            consumption = kind switch
            {
                Kind.None => default,
                Kind.NavigationBar when Variant == NavigationSuiteVariant.Classic => new Thickness(0, 0, 0, insets.Bottom),
                _ when Variant == NavigationSuiteVariant.Classic && kind is not (Kind.NavigationRail or Kind.NavigationDrawer) => default,
                Kind.ShortNavigationBarCompact or Kind.ShortNavigationBarMedium => new Thickness(0, 0, 0,
                    insets.Bottom + BarHeight(MaterialTokens.Comp.ShortNavigationBar.SuiteContainerHeight, NavigationSuiteScaffoldDefaults.ShortNavigationBarHeight)),
                Kind.NavigationBar => new Thickness(0, 0, 0,
                    insets.Bottom + BarHeight(MaterialTokens.Comp.NavigationBar.SuiteContainerHeight, NavigationSuiteScaffoldDefaults.TallNavigationBarHeight)),
                _ when FlowDirection == Avalonia.Media.FlowDirection.RightToLeft => new Thickness(0, 0, insets.Right, 0),
                _ => new Thickness(insets.Left, 0, 0, 0)
            };
        }
        MaterialWindowInsets.SetConsumeInsets(_body, consumption);
    }
}
