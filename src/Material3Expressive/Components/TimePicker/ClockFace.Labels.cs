// Portions translated from AndroidX TimePicker.kt (919e948eaa35).
// Copyright 2023 The Android Open Source Project. Licensed under Apache-2.0 (LICENSE.txt).
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.VisualTree;
using ComposeAnimation;
using Material3Expressive.Foundation.Interaction;
using static Material3Expressive.Foundation.Tokens.LocalTokenBinding;
using static Material3Expressive.Tokens.MaterialTokens;
using Spring = Material3Expressive.Foundation.Motion.SpringSpec;

namespace Material3Expressive.Components;

internal sealed partial class ClockFace
{
    internal static readonly StyledProperty<Spring?> EffectsMotionProperty =
        AvaloniaProperty.Register<ClockFace, Spring?>(nameof(EffectsMotion));
    public Spring? EffectsMotion { get => GetValue(EffectsMotionProperty); set => SetValue(EffectsMotionProperty, value); }
    private static readonly object HourScreen = TimeSelection.Hour, MinuteScreen = TimeSelection.Minute;
    private Crossfade? _crossfade;
    private readonly ClockLabels?[] _screens = new ClockLabels?[2];

    private void UpdateLabels()
    {
        if (EffectsMotion is not { IsReady: true } effects)
        {
            _controller.PresentDialSelection(_controller.Selection);
            return;
        }
        var target = _controller.Selection == TimeSelection.Hour ? HourScreen : MinuteScreen;
        if (_crossfade is null)
        {
            _crossfade = new Crossfade
            {
                ClipToBounds = false, Label = "Clock labels",
                Content = target, TargetCommitPhase = AnimationCommitPhase.AfterFrame,
                Spec = effects.ToAnimationSpec(useFloatPrecision: true),
                ContentTemplate = new FuncDataTemplate<TimeSelection>((screen, _) => Screen(screen)),
            };
            _crossfade.PropertyChanged += OnLabelTargetChanged;
            LogicalChildren.Add(_crossfade);
            VisualChildren.Insert(0, _crossfade);
        }
        else _crossfade.Content = target;
        if (!_crossfade.IsAttachedToVisualTree() || Equals(_crossfade.TargetContent, target))
            RefreshScreens(_controller.Selection);
    }

    private ClockLabels Screen(TimeSelection screen) =>
        _screens[(int)screen] ??= new ClockLabels(this, screen) { Tag = screen };

    private void OnLabelTargetChanged(object? sender, AvaloniaPropertyChangedEventArgs change)
    {
        if (change.Property == AnimatedContent.TargetContentProperty && change.NewValue is TimeSelection selection)
            RefreshScreens(selection);
    }

    private void RefreshScreens(TimeSelection selection)
    {
        if (_dialFocusable && IsKeyboardFocusWithin && _lastSelection != selection)
            _focusOnArrange = () =>
            {
                if (IsKeyboardFocusWithin || TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement() is null)
                    Activate();
            };
        var previous = _lastSelection;
        var count = _labels.Count;
        _labels = Screen(selection).Labels;
        foreach (var screen in _screens.OfType<ClockLabels>()) screen.Refresh(selection);
        _controller.PresentDialSelection(selection);
        _lastSelection = selection;
        if ((previous != selection || count != _labels.Count) && ControlAutomationPeer.FromElement(this) is DialPeer peer)
            peer.LabelsChanged(previous);
        InvalidateMeasure();
    }

    private void ReleaseLabels()
    {
        if (_crossfade is { } crossfade)
        {
            crossfade.PropertyChanged -= OnLabelTargetChanged;
            crossfade.IsVisible = false;
            VisualChildren.Remove(crossfade);
            LogicalChildren.Remove(crossfade);
            _crossfade = null;
        }
        var previous = _lastSelection;
        Array.Clear(_screens); _labels = []; _lastSelection = null;
        if (ControlAutomationPeer.FromElement(this) is DialPeer peer) peer.LabelsChanged(previous);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new DialPeer(this);

    // The dial is a selectableGroup. The outgoing Crossfade content can remain
    // visible while its labels are no longer available for interaction.
    private sealed class DialPeer(ClockFace owner) : ControlAutomationPeer(owner), ISelectionProvider
    {
        public bool CanSelectMultiple => false;
        public bool IsSelectionRequired => false; // The moving handle may be between labels.
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Group;
        protected override string GetNameCore() => NameFor(owner._lastSelection);
        private string NameFor(TimeSelection? selection) => base.GetNameCore() is { Length: > 0 } name ? name
            : DateTimeStrings.Get((selection ?? owner._controller.Selection) == TimeSelection.Hour
                ? "TimePickerHourSelection" : "TimePickerMinuteSelection");
        protected override IReadOnlyList<AutomationPeer> GetChildrenCore() => owner._labels.Select(CreatePeerForElement).ToArray();
        public IReadOnlyList<AutomationPeer> GetSelection() => owner._labels.OfType<ClockLabel>()
            .Where(label => label.SelectorSelected).Select(CreatePeerForElement).ToArray();

        internal void LabelsChanged(TimeSelection? previous)
        {
            InvalidateChildren();
            var before = NameFor(previous);
            var after = GetNameCore();
            if (before != after) RaisePropertyChangedEvent(AutomationElementIdentifiers.NameProperty, before, after);
        }
    }

    private void UpdateLabelSelection()
    {
        foreach (var screen in _screens.OfType<ClockLabels>())
        foreach (var label in screen.Labels.OfType<ClockLabel>())
            label.SelectorSelected = label.Bounds.Contains(SelectorPosition);
    }

    // Compose's selected semantics follows the moving selector, independently from
    // the discrete value used to choose the keyboard focus target.
    private sealed class ClockLabel : Button
    {
        public static readonly DirectProperty<ClockLabel, bool> SelectorSelectedProperty =
            AvaloniaProperty.RegisterDirect<ClockLabel, bool>(nameof(SelectorSelected), x => x.SelectorSelected);
        private bool _selectorSelected;
        public bool SelectorSelected { get => _selectorSelected; set => SetAndRaise(SelectorSelectedProperty, ref _selectorSelected, value); }
        protected override Type StyleKeyOverride => typeof(Button);
        protected override AutomationPeer OnCreateAutomationPeer() => new ClockLabelPeer(this);
        private sealed class ClockLabelPeer : ButtonAutomationPeer, ISelectionItemProvider
        {
            private readonly ClockLabel _label;
            public ClockLabelPeer(ClockLabel label) : base(label)
            {
                _label = label;
                label.PropertyChanged += (_, change) =>
                {
                    if (change.Property == SelectorSelectedProperty)
                        RaisePropertyChangedEvent(SelectionItemPatternIdentifiers.IsSelectedProperty, change.OldValue, change.NewValue);
                };
            }
            public bool IsSelected => _label.SelectorSelected;
            public ISelectionProvider? SelectionContainer => _label.FindAncestorOfType<ClockFace>() is { } dial && dial._labels.Contains(_label)
                ? CreatePeerForElement(dial) as ISelectionProvider : null;
            public void Select() => Invoke();
            public void AddToSelection() => Invoke();
            public void RemoveFromSelection() { }
        }
    }

    // The outgoing screen retains its own numbers, but both screens read the live
    // selection for 24-hour inner-ring presence, exactly as ClockFace's Crossfade body.
    private sealed class ClockLabels(ClockFace owner, TimeSelection screen) : Panel
    {
        internal List<Button> Labels { get; } = [];
        internal void Refresh(TimeSelection selection)
        {
            var active = screen == selection;
            var inner = owner._controller.Is24Hour && selection == TimeSelection.Hour;
            var count = inner ? 24 : 12;
            while (Labels.Count > count)
            {
                var label = Labels[^1]; Labels.RemoveAt(Labels.Count - 1); Children.Remove(label);
            }
            while (Labels.Count < count)
            {
                var button = new ClockLabel { Padding = new(0) };
                // ClockText has focusable + indication. The dial owns pointer input.
                var feedback = MaterialInteraction.GetOrCreate(button);
                feedback.ObservedInput = InteractionState.Focused;
                feedback.RippleRadius = 24;
                BindDimension(button, WidthProperty, Comp.TimePicker.ClockDialLabelContainerSize);
                BindDimension(button, HeightProperty, Comp.TimePicker.ClockDialLabelContainerSize);
                button.Bind(StyledElement.ThemeProperty, new DynamicResourceExtension("MaterialClockLabelTheme"));
                button.Click += (_, _) =>
                {
                    if (screen != owner._controller.Selection) return;
                    owner.ActivateLabel(button, keyboard: false);
                };
                Labels.Add(button); Children.Add(button);
            }
            for (var i = 0; i < Labels.Count; i++)
            {
                var value = screen == TimeSelection.Minute ? i % 12 * 5 : i % 12 == 0 ? 12 : i % 12;
                if (inner) value = i < 12 ? value % 12 : i;
                Labels[i].Content = DateTimeStrings.FormatNumber(value, 1);
                Labels[i].Focusable = active && owner._dialFocusable;
                Labels[i].IsHitTestVisible = active;
                Labels[i].Classes.Set("selected", owner.IsSelected(value));
                AutomationProperties.SetName(Labels[i], DateTimeStrings.DescribeTimeNumber(value,
                    selection == TimeSelection.Hour, owner._controller.Is24Hour));
            }
            InvalidateMeasure();
        }
        protected override Size MeasureOverride(Size availableSize)
        {
            foreach (var label in Labels)
            {
                MaterialInteraction.GetOrCreate(label).RippleRadius = owner.LabelSize / 2;
                label.Measure(new(owner.LabelSize, owner.LabelSize));
            }
            return new(owner.DialSize, owner.DialSize);
        }
        protected override Size ArrangeOverride(Size size)
        {
            var scale = owner.Density;
            for (var i = 0; i < Labels.Count; i++)
            {
                var angle = RadiansPerHour * (i % 12) - QuarterCircle;
                var radius = (float)(size.Height * scale) * (i >= 12 ? 69f / 256 : 101f / 256);
                // CircularLayout places its integer-sized children using roundToInt.
                var centerX = (int)(size.Width * scale) / 2 - (int)(owner.LabelSize * scale) / 2;
                var centerY = (int)(size.Height * scale) / 2 - (int)(owner.LabelSize * scale) / 2;
                var x = Math.Floor(centerX + Math.Cos(angle) * radius + .5) / scale;
                var y = Math.Floor(centerY + Math.Sin(angle) * radius + .5) / scale;
                Labels[i].Arrange(new(x, y, owner.LabelSize, owner.LabelSize));
            }
            owner.UpdateLabelSelection();
            return size;
        }
    }
}
