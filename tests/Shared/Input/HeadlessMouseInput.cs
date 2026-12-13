using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Raw;

namespace Material3Expressive.TestSupport;

// Fixed Avalonia.Headless 12.1.5 uses Stopwatch for MouseDown/Move/Up timestamps.
// Send the caller's clock through the same platform device and raw-input route instead.
// No frame, layout, rendering, or wall-clock wait is performed here.
internal sealed class HeadlessMouseInput(TopLevel window)
{
    private bool _pressed;

    public void Send(ulong timestampMs, string action, Point position)
    {
        var type = action switch
        {
            "down" => RawPointerEventType.LeftButtonDown,
            "up" => RawPointerEventType.LeftButtonUp,
            "move" => RawPointerEventType.Move,
            "cancel" => RawPointerEventType.CancelCapture,
            _ => throw new ArgumentException("Expected down, up, move or cancel.", nameof(action))
        };
        var (root, input, mouse) = HeadlessInput.Target(window);
        // RawPointerEventArgs is a version-sensitive API; keep its construction here,
        // rather than enabling private API access across all parity component scenarios.
        var raw = (RawInputEventArgs)Activator.CreateInstance(typeof(RawPointerEventArgs), mouse,
            timestampMs, root, type, position,
            action == "move" && _pressed ? RawInputModifiers.LeftMouseButton : RawInputModifiers.None)!;
        input(raw);
        if (action == "down") _pressed = true;
        else if (action is "up" or "cancel") _pressed = false;
    }

    public void Wheel(ulong timestampMs, Point position, Vector delta)
    {
        var (root, send, mouse) = HeadlessInput.Target(window);
        send((RawInputEventArgs)Activator.CreateInstance(typeof(RawMouseWheelEventArgs), mouse,
            timestampMs, root, position, delta, RawInputModifiers.None)!);
    }
}
