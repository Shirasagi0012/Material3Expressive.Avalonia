using System.Reflection;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Platform;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;

namespace Material3Expressive.Tests;

// Avalonia.Headless never requests CSD. Forward to its real renderer and input implementation
// while injecting the window platform's decoration negotiation and state notifications.
public class DrawnDecorationsPlatform : DispatchProxy
{
    private static readonly MethodInfo ChromeHitTest = typeof(IInputRoot)
        .GetMethod("HitTestChromeElement", BindingFlags.Instance | BindingFlags.NonPublic)!;

    private IWindowImpl _headless = null!;
    private IInputRoot _inputRoot = null!;
    private Action? _requestChanged;
    private Action<PlatformAllowedWindowActions>? _actionsChanged;
    private bool _needsDecorations;
    private PlatformRequestedDrawnDecoration _parts;
    private PlatformAllowedWindowActions _actions = PlatformAllowedWindowActions.All;

    public static IWindowImpl Wrap(IWindowImpl headless, out DrawnDecorationsPlatform platform)
    {
        var implementation = Create<IWindowImpl, DrawnDecorationsPlatform>();
        platform = (DrawnDecorationsPlatform)(object)implementation;
        platform._headless = headless;
        return implementation;
    }

    public Thickness ShadowExtents { get; private set; }

    public void Request(PlatformRequestedDrawnDecoration? parts)
    {
        _needsDecorations = parts.HasValue;
        _parts = parts.GetValueOrDefault();
        _requestChanged?.Invoke();
    }

    public void SetAllowedActions(PlatformAllowedWindowActions actions)
    {
        _actions = actions;
        _actionsChanged?.Invoke(actions);
    }

    public void Deactivate() => _headless.Deactivated?.Invoke();

    public void NotifyTransparencyChanged() => _headless.TransparencyLevelChanged?.Invoke(_headless.TransparencyLevel);

    public WindowDecorationsElementRole? HitTest(Point point) =>
        (WindowDecorationsElementRole?)ChromeHitTest.Invoke(_inputRoot, [point]);

    public void MovePointer(Point point) => HeadlessCall("MouseMove", point, RawInputModifiers.None);

    public void Click(Point point)
    {
        MovePointer(point);
        HeadlessCall("MouseDown", point, MouseButton.Left, RawInputModifiers.None);
        HeadlessCall("MouseUp", point, MouseButton.Left, RawInputModifiers.None);
    }

    public WriteableBitmap? CaptureFrame()
    {
        Dispatcher.UIThread.RunJobs();
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Dispatcher.UIThread.RunJobs();
        return (WriteableBitmap?)HeadlessCall("GetLastRenderedFrame");
    }

    private object? HeadlessCall(string method, params object[] args) =>
        _headless.GetType().GetInterface("IHeadlessWindow")!.GetMethod(method)!
            .Invoke(_headless, BindingFlags.DoNotWrapExceptions, null, args, null);

    protected override object? Invoke(MethodInfo? method, object?[]? args)
    {
        switch (method!.Name)
        {
            case "get_NeedsManagedDecorations":
                return _needsDecorations;
            case "get_RequestedDrawnDecorations":
                return _parts;
            case "set_DrawnDecorationsRequestChanged":
                _requestChanged = (Action?)args![0];
                return null;
            case "get_AllowedWindowActions":
                return _actions;
            case "set_AllowedWindowActionsChanged":
                _actionsChanged = (Action<PlatformAllowedWindowActions>?)args![0];
                return null;
            case "get_WindowStateGetterIsUsable":
                return true;
            case "set_WindowState":
                var state = (WindowState)args![0]!;
                _headless.WindowState = state;
                _headless.WindowStateChanged?.Invoke(state);
                return null;
            case nameof(IWindowImpl.SetShadowExtents):
                ShadowExtents = (Thickness)args![0]!;
                return null;
            case nameof(IWindowImpl.SetInputRoot):
                _inputRoot = (IInputRoot)args![0]!;
                break;
        }
        return method.Invoke(_headless, BindingFlags.DoNotWrapExceptions, null, args, null);
    }
}
