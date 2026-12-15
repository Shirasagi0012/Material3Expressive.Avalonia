using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Material3Expressive.Foundation.Rendering;
using Material3Expressive.Foundation.Overlays;

namespace Material3Expressive.Components;

/// <summary>Expands the paired SearchBar into a search surface covering the window's client area.</summary>
/// <remarks>Uses the same application-owned State and content slots as the docked presentation.</remarks>
public class ExpandedFullScreenSearchBar : ExpandedDockedSearchBar, IOverlayBackTarget
{
    public static readonly StyledProperty<bool> DismissOnEscapeProperty = Dialog.DismissOnEscapeProperty.AddOwner<ExpandedFullScreenSearchBar>();
    public static readonly StyledProperty<bool> DismissOnBackProperty = Dialog.DismissOnBackProperty.AddOwner<ExpandedFullScreenSearchBar>();
    /// <summary>Whether an unhandled Escape requests collapse. Defaults to true.</summary>
    public bool DismissOnEscape { get => GetValue(DismissOnEscapeProperty); set => SetValue(DismissOnEscapeProperty, value); }
    /// <summary>Whether a platform Back request collapses the search dialog. Defaults to true.</summary>
    public bool DismissOnBack { get => GetValue(DismissOnBackProperty); set => SetValue(DismissOnBackProperty, value); }
    private protected override bool AllowsDismissal(DismissReason reason) => reason switch
    {
        DismissReason.Escape => DismissOnEscape,
        DismissReason.Back => DismissOnBack,
        _ => base.AllowsDismissal(reason),
    };
    /// <summary>Physical left/top/right/bottom insets inside the dialog. Set zero to draw edge to edge.</summary>
    public static readonly StyledProperty<Thickness> WindowInsetsProperty =
        AvaloniaProperty.Register<ExpandedFullScreenSearchBar, Thickness>(nameof(WindowInsets));
    public Thickness WindowInsets { get => GetValue(WindowInsetsProperty); set => SetValue(WindowInsetsProperty, value); }
    protected override Type StyleKeyOverride => typeof(ExpandedFullScreenSearchBar);
    private FullScreenSearchBarLayout? _layout;
    internal BackPreview Back { get; private set; }
    private bool _backCompleted;

    public ExpandedFullScreenSearchBar() => Popup.SetValue(OverlayBack.TargetProperty, this);

    bool IOverlayBackTarget.HandlesBack => true;
    bool IOverlayBackTarget.CanPreviewBack => IsPresented && DismissOnBack && !_backCompleted &&
        State?.TargetValue == SearchBarValue.Expanded;

    void IOverlayBackTarget.PreviewBack(BackPreview preview)
    {
        Back = preview;
        _layout?.InvalidateMeasure();
    }

    void IOverlayBackTarget.EndBackPreview(bool committed)
    {
        // BackEventProgress.Completed holds both endpoints during collapse.
        // A handled request that never reached the search dialog is a veto.
        _backCompleted = committed && IsPresented && State?.TargetValue == SearchBarValue.Collapsed;
        if (!_backCompleted) Back = default;
        _layout?.InvalidateMeasure();
    }

    internal override void UpdateVariant(SearchBarPopupPresenter presenter, SearchBarState state)
    {
        if (_backCompleted && state.TargetValue == SearchBarValue.Expanded)
        {
            _backCompleted = false;
            Back = default;
        }
        _layout?.InvalidateMeasure();
    }
    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        _layout = e.NameScope.Find<FullScreenSearchBarLayout>("PART_Layout");
        base.OnApplyTemplate(e);
    }
    internal override void ApplyInsets(PlatformWindowInsets? source, bool useBars, bool useKeyboard)
    {
        // BasicEdgeToEdgeDialog creates a new scene and leaves all padding
        // to FullScreenSearchBarLayout. A page's consumption stops there.
        MaterialWindowInsets.SetSceneInsets(this, source is null ? null : default(Thickness));
        SetValue(FullScreenSearchBarLayout.SafeDrawingProperty, source?.Read(useBars, useKeyboard) ?? default);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == DismissOnBackProperty && !DismissOnBack) OverlayBackGesture.CancelFor(Popup);
        if (change.Property == IsPresentedProperty && !IsPresented)
        {
            _backCompleted = false;
            Back = default;
        }
        if (change.Property == WindowInsetsProperty || change.Property == IsPresentedProperty)
            SetValue(MaterialWindowInsets.AppliedInsetsProperty, IsPresented ? WindowInsets : default);
        if (change.Property == CornerRadiusProperty || change.Property == ShapeProperty ||
            change.Property == MaterialWindowInsets.UnconsumedInsetsProperty || change.Property == FlowDirectionProperty)
            _layout?.InvalidateMeasure();
    }
}
