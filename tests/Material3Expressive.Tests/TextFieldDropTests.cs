using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Raw;
using Avalonia.Input.TextInput;
using Avalonia.VisualTree;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Interaction;
using Xunit;

namespace Material3Expressive.Tests;

public class TextFieldDropTests
{
    [AvaloniaTheory]
    [InlineData(true)]
    [InlineData(false)]
    public void ACopyUsesTheRawOffsetThenFiltersAndUndoesOneEdit(bool withOver)
    {
        using var clock = new MotionTestClockScope();
        using var scene = new Target();
        var field = scene.Field;
        field.OutputTransformation = b => b.Insert(0, "$$$");
        field.MaxLength = 6;
        field.InputTransformation = TextFieldInputTransformation.ByValue((_, value) => value.Replace('x', 'X'));
        field.EditingState.Edit(b => b.Selection = new(4, 0));
        var reads = 0;
        using var data = Text(() => { reads++; return "x😀"; });
        Assert.Equal(DragDropEffects.Copy, scene.Send(RawDragEventType.DragEnter, data));
        if (withOver)
        {
            Assert.Equal(DragDropEffects.Copy, scene.Send(RawDragEventType.DragOver, data));
            Assert.Equal(new TextSelection(1, 1), field.EditingState.Selection);
        }
        Assert.Equal(0, reads);
        Assert.Equal(DragDropEffects.Copy, scene.Send(RawDragEventType.Drop, data));
        Assert.Equal(1, reads);
        scene.CheckExit();
        Assert.Equal("aXbcd", field.Text);
        Assert.Equal("$$$aXbcd", field.PresentedText);
        Assert.Equal(new TextSelection(2, 2), field.EditingState.Selection);
        field.Undo();
        Assert.Equal("abcd", field.Text);
        Assert.False(field.CanUndo);
        field.Redo();
        Assert.Equal("aXbcd", field.EditingState.Text);
    }

    [AvaloniaTheory]
    [InlineData("leave")]
    [InlineData("readonly")]
    [InlineData("disabled")]
    [InlineData("password")]
    [InlineData("pin")]
    [InlineData("sensitive")]
    [InlineData("secure")]
    [InlineData("source")]
    [InlineData("replace")]
    [InlineData("detach")]
    [InlineData("edit")]
    [InlineData("ime")]
    public void InterruptedHoverNeverReadsTheTransfer(string change)
    {
        using var clock = new MotionTestClockScope();
        using var scene = new Target();
        var field = scene.Field;
        using var data = Text(() => throw new InvalidOperationException("A cancelled source was read"));
        Assert.Equal(DragDropEffects.Copy, scene.Send(RawDragEventType.DragEnter, data));
        switch (change)
        {
            case "leave": scene.Send(RawDragEventType.DragLeave, data); break;
            case "readonly": field.IsReadOnly = true; break;
            case "disabled": field.IsEnabled = false; break;
            case "password": field.PasswordChar = '•'; field.RevealPassword = true; break;
            case "pin": TextInputOptions.SetContentType(field, TextInputContentType.Pin); break;
            case "sensitive": TextInputOptions.SetIsSensitive(field, true); break;
            case "secure": MaterialSecureTextField.SetIsSecure(field, true); break;
            case "source": MaterialTextField.SetInteractionSource(field, new()); break;
            case "replace": field.EditingState = new("abcd"); break;
            case "detach": scene.Window.Content = null; break;
            case "edit": field.EditingState.Edit(b => b.Selection = new(0, 2)); break;
            case "ime": field.FindDescendantOfType<SecureTextPresenter>()!.PreeditText = "拼"; break;
        }
        if (change != "detach") Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, data));
        scene.CheckExit();
        Assert.Equal("abcd", field.EditingState.Text);
        Assert.False(field.CanUndo);
    }

    [AvaloniaFact]
    public void AReentrantProviderCannotWriteIntoAnotherDraftOrReplaceAnExistingSelection()
    {
        using var clock = new MotionTestClockScope();
        using var scene = new Target();
        var field = scene.Field;
        var original = field.EditingState;
        using var data = Text(() => { field.EditingState = new("second"); return "stale"; });
        scene.Send(RawDragEventType.DragEnter, data);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, data));
        scene.CheckExit();
        Assert.Equal("abcd", original.Text);
        Assert.Equal("second", field.Text);

        field.EditingState.Edit(b => b.Selection = new(2, 5));
        field.InputTransformation = new(b => b.RevertAllChanges());
        using var rejected = Text(() => throw new InvalidOperationException());
        scene.Send(RawDragEventType.DragEnter, rejected);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, rejected));
        Assert.Equal(new TextSelection(2, 5), field.EditingState.Selection);
        Assert.False(field.CanUndo);
    }

    [AvaloniaFact]
    public void ASelectionFilterCanSupersedeTheHoverEvenAtTheSameOffset()
    {
        using var clock = new MotionTestClockScope();
        using var scene = new Target();
        var state = scene.Field.EditingState;
        scene.Field.InputTransformation = new(b => state.Edit(edit =>
        {
            edit.Replace(0, edit.Length, "fresh");
            edit.Selection = b.Selection;
        }));
        using var data = Text(() => throw new InvalidOperationException());
        scene.Send(RawDragEventType.DragEnter, data);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, data));
        scene.CheckExit();
        Assert.Equal("fresh", state.Text);
    }

    [AvaloniaFact]
    public void OnlyAnExplicitlyEnabledTextCopyCanPublishASuccessfulDrop()
    {
        using var clock = new MotionTestClockScope();
        using var scene = new Target();
        var field = scene.Field;
        using var data = Text(() => "x");
        using var empty = new DataTransfer();
        using var denied = Text(() => throw new UnauthorizedAccessException());
        Assert.False(new StateTextField().AcceptTextDrops);
        field.AcceptTextDrops = false;
        Assert.False(DragDrop.GetAllowDrop(field));
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.DragEnter, data));
        field.AcceptTextDrops = true;
        DragDrop.SetAllowDrop(field, false);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.DragEnter, data));
        field.ClearValue(DragDrop.AllowDropProperty);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.DragEnter, empty));
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.DragEnter, data, DragDropEffects.Move));
        Assert.Empty(scene.Events.OfType<MaterialInteractionEvent.DragAndDropEnter>());
        scene.Send(RawDragEventType.DragEnter, denied);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, denied));
        scene.CheckExit();
        field.InputTransformation = TextFieldInputTransformation.MaxLength(4);
        scene.Send(RawDragEventType.DragEnter, data);
        Assert.Equal(DragDropEffects.None, scene.Send(RawDragEventType.Drop, data));
        Assert.Equal("abcd", field.Text);
        Assert.False(field.CanUndo);
    }

    private static DataTransfer Text(Func<string> read)
    {
        var data = new DataTransfer();
        data.Add(DataTransferItem.Create(DataFormat.Text, read));
        return data;
    }

    private sealed class Target : IDisposable
    {
        internal StateTextField Field { get; } = new() { AcceptTextDrops = true, EditingState = new("abcd") };
        internal Window Window { get; }
        internal List<MaterialInteractionEvent> Events { get; } = [];
        private readonly DragDropDevice _device = new();
        private Point _point;

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_InputRoot")]
        private static extern IInputRoot GetInputRoot(TopLevel window);

        internal Target()
        {
            var source = new MaterialInteractionSource();
            source.Interaction += Events.Add;
            MaterialTextField.SetInteractionSource(Field, source);
            Window = DialogTests.Show(Field, 100, width: 240);
        }

        internal DragDropEffects Send(RawDragEventType type, IDataTransfer data,
            DragDropEffects effects = DragDropEffects.Copy | DragDropEffects.Move)
        {
            if (type == RawDragEventType.DragEnter)
            {
                Window.UpdateLayout();
                using var frame = Window.CaptureRenderedFrame(); // Commit hit-test geometry for the raw device.
                var presenter = Field.FindDescendantOfType<SecureTextPresenter>()!;
                var x = presenter.TextLayout.TextLines[0].GetDistanceFromCharacterHit(new(1));
                _point = presenter.TranslatePoint(new Point(x, 8), Window)!.Value;
            }
            var e = new RawDragEvent(_device, type, GetInputRoot(Window), _point, data, effects, RawInputModifiers.None);
            _device.ProcessRawEvent(e);
            return e.Effects;
        }

        internal void CheckExit() => Assert.Same(Assert.Single(Events.OfType<MaterialInteractionEvent.DragAndDropEnter>()),
            Assert.Single(Events.OfType<MaterialInteractionEvent.DragAndDropExit>()).Start);

        public void Dispose() => Window.Close();
    }
}
