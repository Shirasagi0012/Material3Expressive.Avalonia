// Portions translated from AndroidX TimePicker.kt (f3ed195f0c9e).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).
// Fixed AndroidX TimePicker.kt: ToggleItem uses a controlled ToggleButton.
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Rendering;
using ComposeAnimation;
using Material3Expressive.Foundation.Input;

namespace Material3Expressive.Components;

internal sealed class TimePeriodButton : ToggleButton, ICustomHitTest
{
    private ReservedTouchTarget? _target;
    private Visual? _surface;
    private bool _touchRelease;
    private IDisposable? _selectionFrame;

    public TimePeriodButton()
    {
        Classes.Add("time-period");
        PresentSelection();
    }

    // The control value and selection peer are synchronous. ToggleItem reads
    // zIndex, colours and label weight from one checked value at composition.
    internal void SetSelected(bool selected)
    {
        if (IsChecked == selected) return;
        SetCurrentValue(IsCheckedProperty, selected);
        if (_surface is null || TopLevel.GetTopLevel(this) is null)
            PresentSelection();
        else
            _selectionFrame ??= this.ScheduleFrameCommit(PresentSelection);
    }

    private void PresentSelection()
    {
        _selectionFrame = null;
        Classes.Set("selected", IsChecked == true);
        ZIndex = IsChecked == true ? 0 : 1;
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _surface = e.NameScope.Find<MaterialSurface>("PART_Container");
        UpdateTouchTarget();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        UpdateTouchTarget();
    }

    private void UpdateTouchTarget()
    {
        _target?.Remove(this);
        _target = Parent is TimeSideControlLayout && _surface is not null && TopLevel.GetTopLevel(this) is { } root
            ? ReservedTouchTarget.Register(root, this, _surface) : null;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _target?.Remove(this);
        _target = null;
        _selectionFrame?.Dispose();
        PresentSelection();
        base.OnDetachedFromVisualTree(e);
    }

    bool ICustomHitTest.HitTest(Point point) => (_target?.Testing == true || _touchRelease) &&
        new Rect(Bounds.Size).Contains(point);

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        // Native Button checks its visual tree again at the actual release point.
        _touchRelease = _target is not null && e.Pointer.Type == PointerType.Touch;
        try { base.OnPointerReleased(e); }
        finally { _touchRelease = false; }
    }

    protected override Type StyleKeyOverride => typeof(ToggleButton);
    // The controller owns AM/PM. A second activation of the selected period is a no-op.
    protected override void Toggle() { }
    protected override AutomationPeer OnCreateAutomationPeer() => new PeriodPeer(this);
    private sealed class PeriodPeer : ToggleButtonAutomationPeer, ISelectionItemProvider, IInvokeProvider
    {
        private readonly TimePeriodButton _owner;
        public PeriodPeer(TimePeriodButton owner) : base(owner)
        {
            _owner = owner;
            owner.PropertyChanged += (_, change) =>
            {
                if (change.Property == IsCheckedProperty)
                    RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty,
                        change.OldValue is true, change.NewValue is true);
            };
        }
        public bool IsSelected => _owner.IsChecked == true;
        public ISelectionProvider? SelectionContainer => _owner.Parent is Panel parent
            ? CreatePeerForElement(parent) as ISelectionProvider : null;
        public void Invoke() => ((IToggleProvider)this).Toggle();
        public void Select() => ((IToggleProvider)this).Toggle();
        public void AddToSelection() => ((IToggleProvider)this).Toggle();
        public void RemoveFromSelection() { }
    }
}
