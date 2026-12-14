using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using ComposeAnimation.Runtime;

namespace ComposeAnimation;

internal sealed class SheetSession : IDisposable
{
    private readonly Control compact;
    private readonly Control expanded;
    private SheetContributions? rest;
    private readonly SheetGesture input;
    private Control? candidate;
    private WeakReference<InputElement>? returnFocus;
    private bool disposed;
    private int navigation;
    private SheetPresentation? presentation;
    private Animatable<double>? run;
    private SheetPosition current;
    private bool writing;

    public SheetSession(Control host, Control compact, Control expanded)
    {
        this.compact = compact;
        this.expanded = expanded;
        input = new SheetGesture(host, this);
        host.AddHandler(Button.ClickEvent, Clicked);
    }

    internal void Initialize() => Finish(Open);

    private bool Open => Sheet.GetIsOpen(expanded) == true;

    internal void OpenFrom(Control source)
    {
        candidate = source;
        try
        {
            expanded.SetCurrentValue(Sheet.IsOpenProperty, true);
        }
        finally
        {
            candidate = null;
        }
    }

    // A normal button raises Click before executing its command. Only the
    // synchronous navigation caused by this click can claim the row.
    private void Clicked(object? sender, RoutedEventArgs e)
    {
        if (!Open && e.Source is Button button && Sheet.GetBackdrop(expanded) is { } backdrop &&
            Contains(backdrop, button) && !Contains(compact, button))
        {
            candidate = button;
            Dispatcher.UIThread.Post(() =>
            {
                if (candidate == button)
                {
                    candidate = null;
                }
            }, DispatcherPriority.Send);
        }
    }

    internal void Navigate(bool open)
    {
        if (writing || disposed)
        {
            return;
        }
        var request = ++navigation;
        var row = open && presentation == null ? candidate : null;
        candidate = null;
        // Releasing capture can synchronously navigate or retire the whole page.
        input.Cancel();
        if (request != navigation)
        {
            return;
        }
        if (row != null && row.IsEffectivelyVisible && row.IsArrangeValid &&
            !Contains(expanded, row) && !Contains(row, expanded) &&
            TopLevel.GetTopLevel(row) == TopLevel.GetTopLevel(expanded) && SheetPresentation.HasParts(row))
        {
            current = new SheetPosition(0, 1);
        }
        else
        {
            row = null;
        }
        Begin(row);
        if (request == navigation)
        {
            Settle(open, 0);
        }
    }

    private void Begin(Control? row = null)
    {
        if (presentation != null || disposed)
        {
            return;
        }
        if (current.Open == 0 && Focused is { } focused && Behind(focused))
        {
            returnFocus = new(focused);
        }
        var prior = rest;
        rest = null;
        presentation = new SheetPresentation(input.Host, compact, expanded, current, Interrupt);
        try
        {
            presentation.Prepare(row);
        }
        finally
        {
            prior?.Dispose();
        }
    }

    private void Interrupt(SheetPresentation source)
    {
        if (disposed || source != presentation)
        {
            return;
        }
        var request = ++navigation;
        input.Cancel();
        if (request == navigation)
        {
            Stop();
            Finish(Open);
        }
    }

    internal bool Moving => presentation != null;

    private static bool Contains(Control owner, Visual source) =>
        owner == source || owner.IsVisualAncestorOf(source);

    private InputElement? Focused =>
        TopLevel.GetTopLevel(expanded)?.FocusManager.GetFocusedElement() as InputElement;

    private bool Behind(Visual source) =>
        Contains(compact, source) || Sheet.GetBackdrop(expanded) is { } backdrop && Contains(backdrop, source);

    internal bool CanStart(Control source) => Sheet.GetIsDragEnabled(source) &&
        (Contains(expanded, source) || Contains(compact, source));

    internal double Travel => SheetPresentation.Origin(compact, input.Host).Y - SheetPresentation.Origin(expanded, input.Host).Y;

    internal SheetPosition TakeOver()
    {
        ++navigation;
        Stop();
        Begin();
        return current;
    }

    internal void Seek(SheetPosition value)
    {
        current = value;
        presentation?.Draw(value);
    }

    internal void Release(double velocity, bool canceled)
    {
        if (disposed || presentation == null || run != null)
        {
            return;
        }
        var request = ++navigation;
        var open = canceled ? Open : current.ReleaseTarget(velocity);
        if (Open != open)
        {
            writing = true;
            try
            {
                expanded.SetCurrentValue(Sheet.IsOpenProperty, open);
            }
            finally
            {
                writing = false;
            }
        }
        // A two-way setter can close the page synchronously.
        if (request == navigation)
        {
            Settle(Open, canceled ? 0 : velocity);
        }
    }

    private void Settle(bool open, double velocity)
    {
        if (presentation == null || disposed)
        {
            return;
        }
        var request = navigation;
        Stop();
        var from = current;
        var target = SheetPosition.Rest(open);
        var delta = target.Open - from.Open;
        // A short release should stop receiving input as soon as the remaining
        // translation is subpixel. A row may still be travelling toward the bar.
        var distance = Math.Max(Math.Abs(delta), from.Row) * Math.Abs(Travel);
        if (distance <= VisibilityThresholds.Dip || AnimationScope.IsEnvironmentEnding(expanded))
        {
            Finish(open);
            return;
        }
        var spring = new SpringSpec<double>(dampingRatio: 1, stiffness: 210,
            visibilityThreshold: VisibilityThresholds.Dip / distance);
        var speed = Math.Abs(delta) < .001 ? 0 : Math.Clamp(velocity / delta, 0, 14);
        AnimationScope scope;
        try
        {
            scope = AnimationScope.Get(expanded);
        }
        catch
        {
            if (request == navigation)
            {
                Finish(open);
            }
            throw;
        }
        if (request != navigation)
        {
            return;
        }
        var animation = Animatable.Create(0d, "Sheet");
        run = animation;
        _ = scope.Launch(async token =>
        {
            try
            {
                await animation.AnimateToAsync(scope, 1, spring, speed, sample =>
                {
                    if (request == navigation && run == animation)
                    {
                        Seek(from.Toward(target, sample.Value));
                    }
                }, cancellationToken: token);
            }
            finally
            {
                if (request == navigation && run == animation)
                {
                    run = null;
                    Finish(open);
                }
            }
        });
    }

    private void Finish(bool open)
    {
        var focused = Focused;
        var transfer = focused != null && (open ? Behind(focused) : Contains(expanded, focused));
        var method = focused?.Classes.Contains(":focus-visible") == true
            ? NavigationMethod.Tab : NavigationMethod.Unspecified;
        var flight = presentation;
        presentation = null;
        current = SheetPosition.Rest(open);
        var idle = rest = new SheetContributions();
        try
        {
            if (open)
            {
                Hide(idle, compact);
                if (Sheet.GetBackdrop(expanded) is { } backdrop)
                {
                    Hide(idle, backdrop);
                }
            }
            else
            {
                idle.Set(expanded, Visual.IsVisibleProperty, false);
            }
        }
        finally
        {
            flight?.Dispose();
        }
        if (rest != idle || disposed)
        {
            return;
        }
        if (transfer)
        {
            TransferFocus(open, method);
        }
        if (!open)
        {
            returnFocus = null;
        }
    }

    private void TransferFocus(bool open, NavigationMethod method)
    {
        if (open)
        {
            expanded.GetSelfAndVisualDescendants().OfType<InputElement>()
                .FirstOrDefault(element => element.Focusable && element.IsEffectivelyEnabled &&
                    element.IsEffectivelyVisible && element.IsTabStop)?.Focus(method);
        }
        else if (returnFocus?.TryGetTarget(out var prior) == true && Behind(prior))
        {
            prior.Focus(method);
        }
    }

    private static void Hide(SheetContributions idle, Control view)
    {
        idle.Set(view, Visual.OpacityProperty, 0d);
        idle.Set(view, InputElement.IsHitTestVisibleProperty, false);
        idle.Set(view, InputElement.IsEnabledProperty, false);
    }

    private void Stop()
    {
        var prior = run;
        run = null;
        prior?.Stop();
    }

    public void Dispose()
    {
        ++navigation;
        disposed = true;
        candidate = null;
        input.Host.RemoveHandler(Button.ClickEvent, Clicked);
        input.Dispose();
        Stop();
        presentation?.Dispose();
        presentation = null;
        rest?.Dispose();
    }
}
