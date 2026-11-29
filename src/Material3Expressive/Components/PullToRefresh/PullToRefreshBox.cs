using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;

namespace Material3Expressive.Components;

/// <summary>Overlays the default or supplied refresh indicator on the scrollable content.</summary>
public sealed class PullToRefreshBox : PullToRefreshHost
{
    public static readonly StyledProperty<Control?> IndicatorProperty =
        AvaloniaProperty.Register<PullToRefreshBox, Control?>(nameof(Indicator));
    public static readonly DirectProperty<PullToRefreshBox, Control> ActualIndicatorProperty =
        AvaloniaProperty.RegisterDirect<PullToRefreshBox, Control>(nameof(ActualIndicator), owner => owner.ActualIndicator);

    private readonly PullToRefreshIndicator _defaultIndicator = new();

    /// <summary>Custom overlay content. Null uses the circular indicator bound to this box's state.</summary>
    public Control? Indicator { get => GetValue(IndicatorProperty); set => SetValue(IndicatorProperty, value); }
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Control ActualIndicator => Indicator ?? _defaultIndicator;

    public PullToRefreshBox()
    {
        _defaultIndicator.Bind(PullToRefreshIndicatorBox.StateProperty, this.GetObservable(ActualStateProperty));
        _defaultIndicator.Bind(PullToRefreshIndicatorBox.IsRefreshingProperty, this.GetObservable(IsRefreshingProperty));
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IndicatorProperty)
            RaisePropertyChanged(ActualIndicatorProperty,
                change.GetOldValue<Control?>() ?? _defaultIndicator, ActualIndicator);
    }
}
