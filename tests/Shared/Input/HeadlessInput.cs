using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Threading;

namespace Material3Expressive.TestSupport;

// Keep the version-sensitive Avalonia.Headless endpoint and raw event constructors
// here. No dispatcher pumping, layout, rendering or clock management in the adapter.
internal static class HeadlessInput
{
    internal static (IInputRoot Root, Action<RawInputEventArgs> Send, IMouseDevice Mouse) Target(TopLevel window)
    {
        Dispatcher.UIThread.VerifyAccess();
        var platform = window.PlatformImpl;
        if (platform?.GetType().FullName != "Avalonia.Headless.HeadlessWindowImpl" ||
            platform.GetType().GetProperty("MouseDevice")?.GetValue(platform) is not IMouseDevice mouse ||
            platform.GetType().GetProperty("InputRoot")?.GetValue(platform) is not IInputRoot root ||
            platform.GetType().GetProperty("Input")?.GetValue(platform) is not Action<RawInputEventArgs> input)
            throw new NotSupportedException($"Review the pinned Headless input adapter for {typeof(AvaloniaHeadlessPlatform).Assembly.GetName().Version}.");
        return (root, input, mouse);
    }
}

internal sealed class HeadlessTouchInput(TopLevel window) : IDisposable
{
    // One native device per session so the same pointer retains capture across events.
    private readonly TouchDevice _device = Activator.CreateInstance<TouchDevice>();

    public void Send(ulong timestampMs, RawPointerEventType type, Point position, long pointerId = 1)
    {
        var (root, send, _) = HeadlessInput.Target(window);
        send((RawTouchEventArgs)Activator.CreateInstance(typeof(RawTouchEventArgs), _device,
            timestampMs, root, type, position, RawInputModifiers.None, pointerId)!);
    }

    public void Dispose() => ((IDisposable)_device).Dispose();
}
