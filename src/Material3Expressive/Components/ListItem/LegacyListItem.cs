// Baseline ListItem(headlineContent, ...) at AndroidX f3ed195f0c9e.
using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.LogicalTree;
using Avalonia.Media;

namespace Material3Expressive.Components;

/// <summary>A passive five-slot row using the baseline Material list specification.</summary>
public sealed class LegacyListItem : ContentControl
{
    public static readonly StyledProperty<object?> LeadingContentProperty = ListItem.LeadingContentProperty.AddOwner<LegacyListItem>();
    public object? LeadingContent { get => GetValue(LeadingContentProperty); set => SetValue(LeadingContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> LeadingContentTemplateProperty = ListItem.LeadingContentTemplateProperty.AddOwner<LegacyListItem>();
    public IDataTemplate? LeadingContentTemplate { get => GetValue(LeadingContentTemplateProperty); set => SetValue(LeadingContentTemplateProperty, value); }
    public static readonly StyledProperty<object?> TrailingContentProperty = ListItem.TrailingContentProperty.AddOwner<LegacyListItem>();
    public object? TrailingContent { get => GetValue(TrailingContentProperty); set => SetValue(TrailingContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> TrailingContentTemplateProperty = ListItem.TrailingContentTemplateProperty.AddOwner<LegacyListItem>();
    public IDataTemplate? TrailingContentTemplate { get => GetValue(TrailingContentTemplateProperty); set => SetValue(TrailingContentTemplateProperty, value); }
    public static readonly StyledProperty<object?> OverlineContentProperty = ListItem.OverlineContentProperty.AddOwner<LegacyListItem>();
    public object? OverlineContent { get => GetValue(OverlineContentProperty); set => SetValue(OverlineContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> OverlineContentTemplateProperty = ListItem.OverlineContentTemplateProperty.AddOwner<LegacyListItem>();
    public IDataTemplate? OverlineContentTemplate { get => GetValue(OverlineContentTemplateProperty); set => SetValue(OverlineContentTemplateProperty, value); }
    public static readonly StyledProperty<object?> SupportingContentProperty = ListItem.SupportingContentProperty.AddOwner<LegacyListItem>();
    public object? SupportingContent { get => GetValue(SupportingContentProperty); set => SetValue(SupportingContentProperty, value); }
    public static readonly StyledProperty<IDataTemplate?> SupportingContentTemplateProperty = ListItem.SupportingContentTemplateProperty.AddOwner<LegacyListItem>();
    public IDataTemplate? SupportingContentTemplate { get => GetValue(SupportingContentTemplateProperty); set => SetValue(SupportingContentTemplateProperty, value); }
    public static readonly StyledProperty<Color> ContainerColorProperty = ListItem.ContainerColorProperty.AddOwner<LegacyListItem>();
    public Color ContainerColor { get => GetValue(ContainerColorProperty); set => SetValue(ContainerColorProperty, value); }
    public static readonly StyledProperty<Color> ContentColorProperty = ListItem.ContentColorProperty.AddOwner<LegacyListItem>();
    public Color ContentColor { get => GetValue(ContentColorProperty); set => SetValue(ContentColorProperty, value); }
    public static readonly StyledProperty<Color> LeadingContentColorProperty = ListItem.LeadingContentColorProperty.AddOwner<LegacyListItem>();
    public Color LeadingContentColor { get => GetValue(LeadingContentColorProperty); set => SetValue(LeadingContentColorProperty, value); }
    public static readonly StyledProperty<Color> TrailingContentColorProperty = ListItem.TrailingContentColorProperty.AddOwner<LegacyListItem>();
    public Color TrailingContentColor { get => GetValue(TrailingContentColorProperty); set => SetValue(TrailingContentColorProperty, value); }
    public static readonly StyledProperty<Color> OverlineContentColorProperty = ListItem.OverlineContentColorProperty.AddOwner<LegacyListItem>();
    public Color OverlineContentColor { get => GetValue(OverlineContentColorProperty); set => SetValue(OverlineContentColorProperty, value); }
    public static readonly StyledProperty<Color> SupportingContentColorProperty = ListItem.SupportingContentColorProperty.AddOwner<LegacyListItem>();
    public Color SupportingContentColor { get => GetValue(SupportingContentColorProperty); set => SetValue(SupportingContentColorProperty, value); }

    public static readonly StyledProperty<double> TonalElevationProperty = MaterialSurface.TonalElevationProperty.AddOwner<LegacyListItem>();
    public double TonalElevation { get => GetValue(TonalElevationProperty); set => SetValue(TonalElevationProperty, value); }
    public static readonly StyledProperty<double> ShadowElevationProperty = MaterialSurface.ShadowElevationProperty.AddOwner<LegacyListItem>();
    public double ShadowElevation { get => GetValue(ShadowElevationProperty); set => SetValue(ShadowElevationProperty, value); }

    private LegacyListItemLayout? _layout;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _layout = e.NameScope.Find<LegacyListItemLayout>("PART_Layout");
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LeadingContentProperty || change.Property == TrailingContentProperty ||
            change.Property == OverlineContentProperty || change.Property == SupportingContentProperty)
        {
            if (change.OldValue is ILogical oldChild) LogicalChildren.Remove(oldChild);
            if (change.NewValue is ILogical newChild) LogicalChildren.Add(newChild);
        }
        if (change.Property.OwnerType == typeof(ListItem)) _layout?.InvalidateMeasure();
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new LegacyPeer(this);

    private sealed class LegacyPeer(LegacyListItem owner) : ContentControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.ListItem;
    }
}
