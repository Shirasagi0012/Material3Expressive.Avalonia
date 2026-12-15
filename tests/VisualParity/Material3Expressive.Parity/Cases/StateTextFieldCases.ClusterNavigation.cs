using Avalonia;
using Avalonia.Headless;
using Avalonia.Input;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed partial class StateTextFieldCases
{
    private static void CaptureClusterNavigation(AvaloniaHost host, StateTextField editor, bool prefix, Action<string, long> sample)
    {
        if (prefix) editor.OutputTransformation = b => b.Insert(0, "$");
        var state = editor.EditingState;
        state.SetTextAndPlaceCursorAtEnd("office");
        host.Frame(0);
        host.AdvanceTo(16000);
        editor.Focus();
        host.Frame(16000);
        host.AdvanceTo(32000);
        state.Edit(b => b.Selection = new(1, 1));
        sample("before", 32000);
        Press("right-1", 48000, Key.Right, PhysicalKey.ArrowRight);
        Press("right-2", 64000, Key.Right, PhysicalKey.ArrowRight);
        Press("left", 80000, Key.Left, PhysicalKey.ArrowLeft);
        host.AdvanceTo(96000);
        var point = new Point(prefix ? 80 : 71, 72);
        host.Input("move", point);
        host.Input("down", point);
        host.Input("up", point);
        sample("pointer", 96000);
        Press("delete", 112000, Key.Delete, PhysicalKey.Delete);
        host.AdvanceTo(128000);
        state.Edit(b => { b.Replace(0, b.Length, "office"); b.Selection = new(3, 3); });
        sample("direct", 128000);
        Press("backspace", 144000, Key.Back, PhysicalKey.Backspace);

        void Press(string id, long time, Key key, PhysicalKey physical)
        {
            host.AdvanceTo(time);
            host.Window.KeyPress(key, RawInputModifiers.None, physical, null);
            host.Window.KeyRelease(key, RawInputModifiers.None, physical, null);
            sample(id, time);
        }
    }
}
