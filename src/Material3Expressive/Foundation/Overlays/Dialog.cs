using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Presenters;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation;
using ComposeAnimation.Runtime;
using Material3Expressive.Foundation.Rendering;

namespace Material3Expressive.Foundation.Overlays;

/// <summary>
/// Window-local modal content. Dismissal requests do not change IsOpen; exit retains a frozen
/// presentation until its animation completes. This primitive supplies no Material dialog surface.
/// </summary>
public class Dialog : ContentControl, IOverlayBackTarget
{
    public static readonly StyledProperty<bool> IsOpenProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(IsOpen), defaultBindingMode: BindingMode.TwoWay);
    public static readonly DirectProperty<Dialog, bool> IsPresentedProperty = AvaloniaProperty.RegisterDirect<Dialog, bool>(nameof(IsPresented), d => d.IsPresented);
    public static readonly StyledProperty<bool> DismissOnEscapeProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(DismissOnEscape), true);
    public static readonly StyledProperty<bool> RequireCaptureProtectionProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(RequireCaptureProtection));
    public static readonly DirectProperty<Dialog, bool> IsCaptureBlockedProperty =
        AvaloniaProperty.RegisterDirect<Dialog, bool>(nameof(IsCaptureBlocked), o => o.IsCaptureBlocked);
    public static readonly StyledProperty<bool> DismissOnBackProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(DismissOnBack), true);
    public static readonly StyledProperty<bool> DismissOnPointerOutsideProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(DismissOnPointerOutside), true);
    public static readonly StyledProperty<bool> AnimateTransitionProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(AnimateTransition), true);
    public static readonly StyledProperty<bool> UsePlatformDefaultWidthProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(UsePlatformDefaultWidth), true);
    public static readonly StyledProperty<bool> UsePlatformInsetsProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(UsePlatformInsets), true);
    public static readonly StyledProperty<bool> UseSoftwareKeyboardInsetProperty = AvaloniaProperty.Register<Dialog, bool>(nameof(UseSoftwareKeyboardInset), true);
    public static readonly StyledProperty<IBrush?> ScrimBrushProperty = AvaloniaProperty.Register<Dialog, IBrush?>(nameof(ScrimBrush), new SolidColorBrush(Color.FromArgb(153, 0, 0, 0)).ToImmutable());

    public bool IsOpen { get => GetValue(IsOpenProperty); set => SetValue(IsOpenProperty, value); }
    public bool IsPresented { get => _isPresented; private set => SetAndRaise(IsPresentedProperty, ref _isPresented, value); }
    public bool DismissOnEscape { get => GetValue(DismissOnEscapeProperty); set => SetValue(DismissOnEscapeProperty, value); }
    /// <summary>Require window-lifetime platform capture protection before showing content. Defaults to false.</summary>
    public bool RequireCaptureProtection { get => GetValue(RequireCaptureProtectionProperty); set => SetValue(RequireCaptureProtectionProperty, value); }
    /// <summary>True while a requested presentation is withheld because protection could not be applied.</summary>
    public bool IsCaptureBlocked { get => _isCaptureBlocked; private set => SetAndRaise(IsCaptureBlockedProperty, ref _isCaptureBlocked, value); }
    public bool DismissOnBack { get => GetValue(DismissOnBackProperty); set => SetValue(DismissOnBackProperty, value); }
    public bool DismissOnPointerOutside { get => GetValue(DismissOnPointerOutsideProperty); set => SetValue(DismissOnPointerOutsideProperty, value); }
    public bool AnimateTransition { get => GetValue(AnimateTransitionProperty); set => SetValue(AnimateTransitionProperty, value); }
    public bool UsePlatformDefaultWidth { get => GetValue(UsePlatformDefaultWidthProperty); set => SetValue(UsePlatformDefaultWidthProperty, value); }
    /// <summary>Constrain and center the dialog within the system safe area.</summary>
    public bool UsePlatformInsets { get => GetValue(UsePlatformInsetsProperty); set => SetValue(UsePlatformInsetsProperty, value); }
    /// <summary>Exclude the docked software keyboard from the dialog viewport.</summary>
    public bool UseSoftwareKeyboardInset { get => GetValue(UseSoftwareKeyboardInsetProperty); set => SetValue(UseSoftwareKeyboardInsetProperty, value); }
    public IBrush? ScrimBrush { get => GetValue(ScrimBrushProperty); set => SetValue(ScrimBrushProperty, value); }
    public event EventHandler<DismissRequestedEventArgs>? DismissRequested;

    private readonly Popup _popup = new();
    private Grid? _templateRoot, _surface;
    private DialogPresenter? _modal;
    private PlatformWindowInsets? _insets;
    private Control? _contentPresenter;
    private DialogScrim? _scrim;
    private AnimationChildScope? _entrance;
    private readonly List<ExitPresentation> _exits = [];
    private float _progress, _backProgress;
    private bool _isCaptureBlocked;
    private bool _isPresented, _closing;

    internal Popup Popup => _popup;
    internal float AppearanceProgress => _progress * (1f - _backProgress);
    internal int ExitingPresentationCount => _exits.Count;

    public Dialog()
    {
        _popup.SetValue(OverlayBack.TargetProperty, this);
        LogicalChildren.Add(_popup);
    }

    bool IOverlayBackTarget.HandlesBack => true;
    bool IOverlayBackTarget.CanPreviewBack => IsOpen && IsPresented && DismissOnBack && AnimateTransition;
    void IOverlayBackTarget.PreviewBack(BackPreview preview)
    {
        _backProgress = preview.Fraction;
        UpdateAppearance(_progress);
    }

    protected override Size MeasureCore(Size availableSize)
    {
        ApplyTemplate();
        return default; // The declaration reserves no space in its parent.
    }

    // TemplatedControl also removes the old root when Template becomes null.
    // That path never calls OnApplyTemplate. A normal detach keeps its parent.
    private void OnRootChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property != TemplatedParentProperty || e.NewValue is not null || _templateRoot is null) return;
        var root = _templateRoot;
        _templateRoot = null;
        root.PropertyChanged -= OnRootChanged;
        _modal?.Close(restoreFocus: false);
        root.Children.Remove(_popup);
        if (_modal is not null)
        {
            // The retired modal lived outside GetTemplateDescendants. Release
            // controls held by its template slots before the new view mounts.
            foreach (var slot in _modal.GetVisualDescendants().OfType<ContentPresenter>()
                         .Where(slot => slot.TemplatedParent == this && slot.Child is not null).ToArray())
                slot.Content = null;
            _modal.DismissRequested -= OnDismissRequested;
            _modal.Closed -= OnPresentationClosed;
            _modal.OutsideReleased = null;
            _modal = null;
        }
        _surface = null;
        _scrim = null;
        _contentPresenter = null;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _templateRoot = e.NameScope.Find<Grid>("PART_Root");
        if (_templateRoot is not null)
        {
            _templateRoot.PropertyChanged += OnRootChanged;
            _templateRoot.Children.Add(_popup);
        }
        _modal = e.NameScope.Find<DialogPresenter>("PART_Modal");
        _surface = e.NameScope.Find<Grid>("PART_Surface");
        // Core animates a GraphicsLayer: opacity applies once to the composited
        // surface and its contents, rather than separately to each primitive.
        // The compositor pushes a visual's opacity before its own render options,
        // so the containing presenter must supply the option to the child layer.
        if (_modal is not null) RenderOptions.SetRequiresFullOpacityHandling(_modal, true);
        _scrim = e.NameScope.Find<DialogScrim>("PART_Scrim");
        _contentPresenter = e.NameScope.Find<Control>("PART_DialogContent") ?? e.NameScope.Find<Control>("PART_ContentPresenter");
        if (_modal is not null)
        {
            // Closed presentations must stay detached. Reattaching under
            // an invisible template host can reopen a nested declaration.
            _templateRoot?.Children.Remove(_modal);
            _modal.Scrim = _scrim;
            _modal.OutsideReleased = () => OnDismissRequested(_modal, new(DismissReason.PointerOutside));
            _modal.DismissRequested += OnDismissRequested;
            _modal.Closed += OnPresentationClosed;
        }
        UpdatePresentation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        // The owner's Window template must have enabled its popup layer first.
        Dispatcher.UIThread.Post(() => { if (this.IsAttachedToVisualTree()) { ApplyTemplate(); UpdatePresentation(); } });
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _modal?.Close(restoreFocus: false);
        IsCaptureBlocked = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void BlockCapture()
    {
        _modal?.Close(restoreFocus: true);
        IsCaptureBlocked = IsOpen;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsOpenProperty && !IsOpen) IsCaptureBlocked = false;
        if (change.Property == RequireCaptureProtectionProperty)
        {
            if (RequireCaptureProtection && _modal?.IsPresented == true && TopLevel.GetTopLevel(this) is { } window)
                WindowCaptureProtection.Require(window, BlockCapture);
            else if (!RequireCaptureProtection && IsCaptureBlocked)
            {
                IsCaptureBlocked = false;
                UpdatePresentation();
            }
        }
        if (change.Property == AutomationProperties.NameProperty && _modal is not null)
            OverlayStrings.NotifyPaneNameChanged(_modal, AutomationProperties.GetName(_modal), change.GetOldValue<string?>(), "Dialog");
        if (change.Property == UsePlatformInsetsProperty || change.Property == UseSoftwareKeyboardInsetProperty) UpdateInsets();
        if (change.Property == IsOpenProperty || change.Property == AnimateTransitionProperty) UpdatePresentation();
        if (change.Property == IsOpenProperty || change.Property == AnimateTransitionProperty || change.Property == DismissOnBackProperty)
            OverlayBackGesture.CancelFor(_popup);
    }

    private void UpdateInsets()
    {
        if (_insets is null || _modal is null) return;
        var padding = _insets.Read(UsePlatformInsets, UseSoftwareKeyboardInset);
        MaterialWindowInsets.SetSceneInsets(this, padding);
        _modal.SetInsets(padding);
    }

    private void UpdatePresentation()
    {
        if (!this.IsAttachedToVisualTree() || _modal is null || _templateRoot is null || _surface is null || _scrim is null) return;
        if (IsOpen && IsPresented && !_closing || !IsOpen && (_closing || !IsPresented)) return;
        if (IsOpen && !IsPresented && OverlayMount.DeferNestedOpen(this, UpdatePresentation)) return;

        if (IsOpen)
        {
            var window = TopLevel.GetTopLevel(this)!;
            if (RequireCaptureProtection)
            {
                if (IsCaptureBlocked || !WindowCaptureProtection.Require(window, BlockCapture)) return;
                // A host callback can withdraw the request or move this declaration.
                if (!IsOpen || IsPresented && !_closing || TopLevel.GetTopLevel(this) != window) return;
            }
            _entrance?.Dispose(); _entrance = null;
            _closing = false;
            _surface.IsVisible = _scrim.IsVisible = true;
            UpdateAppearance(AnimateTransition ? 0 : 1);
            if (!IsPresented)
            {
                _modal.IsVisible = true;
                _insets = new PlatformWindowInsets(window, UpdateInsets, observeKeyboard: true);
                UpdateInsets();
                var modal = _modal;
                modal.Open(_popup, this, focusContent: true);
                // Focus is synchronous. It can withdraw the request, unmount the
                // template or enable protection before IsPresented is published.
                if (modal != _modal || !modal.IsPresented) return;
                if (!IsOpen)
                {
                    modal.Close(restoreFocus: true);
                    return;
                }
                IsPresented = true;
            }
            else if (FocusManager.FindFirstFocusableElement(_surface) is { } first) first.Focus();
            if (!AnimateTransition || !IsPresented || !IsOpen || _entrance is not null) return;
            var entrance = _entrance = AnimationScope.CreateAttachment(this, "Dialog entrance");
            _ = entrance.Launch(async ct =>
            {
                // Install the layer effect on the presentation's first composition
                // frame. AnimateProgress establishes its timestamp on the next frame.
                if (!await entrance.WaitForNextFrameAsync(ct)) return;
                await AnimateProgress(entrance, 200, UpdateAppearance, ct);
            }, "Dialog appearance");
        }
        else
        {
            _closing = true;
            // Never copy a protected layer to a RenderTargetBitmap for its exit.
            if (!AnimateTransition || RequireCaptureProtection ||
                TopLevel.GetTopLevel(this)?.GetValue(WindowCaptureProtection.SuppressSnapshotsProperty) == true)
            {
                _modal?.Close(restoreFocus: true);
                return;
            }
            var entrance = _entrance;
            var backProgress = _backProgress;
            var exit = FreezeContent();
            _surface.IsVisible = _scrim.IsVisible = false;
            _modal.Focus();
            if (exit.Scope.Lifetime.IsCancellationRequested) return;
            _ = exit.Scope.Launch(async ct =>
            {
                // Core disposes the entering composition after its animation has
                // consumed this frame. Freeze that last progress for a partial exit.
                if (!await exit.Scope.WaitForNextFrameAsync(ct)) return;
                var initialProgress = exit.InitialProgress;
                if (ReferenceEquals(_entrance, entrance))
                {
                    initialProgress = _progress * (1f - backProgress);
                    entrance?.Dispose(); _entrance = null;
                }
                ApplyAppearance(exit.Content, exit.Scrim, initialProgress);
                await AnimateProgress(exit.Scope, 100 * initialProgress,
                    value => ApplyAppearance(exit.Content, exit.Scrim, (1f - value) * initialProgress), ct);
                if (ct.IsCancellationRequested) return;
                RemoveExit(exit);
                if (!IsOpen && _exits.Count == 0) _modal?.Close(restoreFocus: true);
            }, "Dialog disappearance");
        }
    }

    private static async Task AnimateProgress(AnimationScope scope, double durationMilliseconds, Action<float> update, CancellationToken ct)
    {
        if (durationMilliseconds == 0 || scope.DurationScale * AnimationScope.GetDurationScale(scope.Host) == 0)
        {
            update(1);
            return;
        }
        await SuspendAnimation.AnimateAsync(scope, new FloatConverter(), 0f, 1f,
            animationSpec: new TweenSpec<float>(TimeSpan.FromMilliseconds(durationMilliseconds), easing: DialogEaseOut.Instance),
            block: (value, _) => update(value), cancellationToken: ct);
    }

    private void UpdateAppearance(float progress)
    {
        _progress = progress;
        if (_surface is null || _scrim is null) return;
        ApplyAppearance(_surface, _scrim, AppearanceProgress);
    }

    private static void ApplyAppearance(Control surface, DialogScrim scrim, float progress)
    {
        var alpha = .2f + .8f * progress;
        surface.Opacity = alpha;
        scrim.PaintOpacity = alpha;
        var scale = 1f - (1f - progress) * .05f;
        surface.RenderTransform = new MatrixTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(0, 10f * (1f - progress)));
    }

    private ExitPresentation FreezeContent()
    {
        var size = _surface!.Bounds.Size;
        RenderTargetBitmap? bitmap = null;
        if (size.Width > 0 && size.Height > 0)
        {
            var scale = TopLevel.GetTopLevel(this)!.RenderScaling;
            bitmap = new RenderTargetBitmap(new PixelSize((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale)), new Vector(96 * scale, 96 * scale));
            if (_contentPresenter is not null) bitmap.Render(_contentPresenter);
        }
        // ImmediateRenderer captures only the content subtree. Preserve the ancestor
        // coordinate orientation when the snapshot becomes a sibling of the live surface.
        var mirrored = _surface.HasMirroredCoordinates();
        var content = new DialogSnapshot(bitmap, size, bypassMirror: !mirrored) { Name = "PART_Snapshot" };
        var scrim = new DialogScrim { Background = ScrimBrush is ISolidColorBrush solid
            ? new ImmutableSolidColorBrush(solid.Color, solid.Opacity) : ScrimBrush };
        scrim.IsHitTestVisible = content.IsHitTestVisible = false;
        var exit = new ExitPresentation(content, scrim, AnimationScope.CreateAttachment(this, "Dialog exit"), AppearanceProgress);
        ApplyAppearance(content, scrim, AppearanceProgress);
        var children = _modal!.Children;
        children.Insert(children.Count - 2, scrim);
        children.Insert(children.Count - 2, content);
        _exits.Add(exit);
        return exit;
    }

    private void RemoveExit(ExitPresentation exit)
    {
        _exits.Remove(exit);
        _modal?.Children.Remove(exit.Scrim);
        _modal?.Children.Remove(exit.Content);
        exit.Scope.Dispose();
        exit.Content.Dispose();
    }

    private void OnPresentationClosed(object? sender, EventArgs e)
    {
        _insets?.Dispose();
        _insets = null;
        MaterialWindowInsets.SetSceneInsets(this, null);
        _entrance?.Dispose(); _entrance = null;
        foreach (var exit in _exits.ToArray()) RemoveExit(exit);
        _closing = false;
        _progress = 0;
        if (_modal is not null) _modal.IsVisible = false;
        // A listener can immediately reopen. Nothing from the old presentation may write after this.
        IsPresented = false;
    }

    private void OnDismissRequested(object? sender, DismissRequestedEventArgs e)
    {
        if (!IsOpen) return;
        if (e.Reason switch
            {
                DismissReason.Escape => DismissOnEscape,
                DismissReason.Back => DismissOnBack,
                DismissReason.PointerOutside => DismissOnPointerOutside,
                _ => false,
            }) DismissRequested?.Invoke(this, e);
    }

    private sealed class DialogEaseOut : Easing
    {
        internal static readonly DialogEaseOut Instance = new();
        public override double Ease(double progress) { var p = (float)progress; return -p * (p - 2f); }
    }

    private sealed record ExitPresentation(DialogSnapshot Content, DialogScrim Scrim,
        AnimationChildScope Scope, float InitialProgress);
}

internal sealed class DialogPresenter : ModalPresenter
{
    private string? DeclarationName => TemplatedParent is Dialog dialog ? AutomationProperties.GetName(dialog) : null;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == AutomationProperties.NameProperty)
            OverlayStrings.NotifyPaneNameChanged(this, change.GetOldValue<string?>(), DeclarationName, "Dialog");
    }

    private Thickness _insets;

    internal void SetInsets(Thickness value)
    {
        if (_insets == value) return;
        _insets = value;
        InvalidateMeasure();
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var contentSize = availableSize.Deflate(_insets);
        var desired = default(Size);
        foreach (var child in Children)
        {
            child.Measure(child is DialogScrim ? availableSize : contentSize);
            desired = new Size(Math.Max(desired.Width, child.DesiredSize.Width), Math.Max(desired.Height, child.DesiredSize.Height));
        }
        return desired;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var viewport = new Rect(finalSize).Deflate(_insets);
        var scale = TopLevel.GetTopLevel(this)?.RenderScaling ?? 1;
        var mirrored = this.HasMirroredCoordinates();
        foreach (var child in Children)
        {
            if (child is DialogScrim)
            {
                child.Arrange(new Rect(finalSize));
                continue;
            }
            // Dialog.skiko.kt subtracts the two IntSize centers, each
            // truncated independently, including for the frozen exit layer.
            var size = child.DesiredSize.Constrain(viewport.Size);
            var x = viewport.X + Center(viewport.Width, size.Width);
            var y = viewport.Y + Center(viewport.Height, size.Height);
            child.Arrange(new Rect(mirrored ? finalSize.Width - x - size.Width : x, y, size.Width, size.Height));
        }
        return finalSize;

        double Center(double space, double content) =>
            (MathUtils.DipToPx(space, scale) / 2 - MathUtils.DipToPx(content, scale) / 2) / scale;
    }

    public DialogPresenter() => EscapeOnKeyDown = true;
    internal Control? Scrim;
    internal Action? OutsideReleased;
    private IPointer? _outsidePointer;

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (ReferenceEquals(e.Source, Scrim) && e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _outsidePointer = e.Pointer;
            e.Handled = true;
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        var outside = _outsidePointer == e.Pointer;
        _outsidePointer = null;
        if (outside && ReferenceEquals(e.Source, Scrim) && e.InitialPressMouseButton == MouseButton.Left)
        {
            e.Handled = true;
            OutsideReleased?.Invoke();
        }
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        _outsidePointer = null;
        base.OnPointerCaptureLost(e);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new DialogPeer(this);
    private sealed class DialogPeer(DialogPresenter owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
        protected override string GetNameCore() => OverlayStrings.PaneName(base.GetNameCore(), owner.DeclarationName, "Dialog");
    }
}
