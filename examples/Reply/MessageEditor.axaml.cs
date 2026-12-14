using Avalonia.Interactivity;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;

namespace Reply;

public partial class MessageEditor : AlertDialog
{
    protected override Type StyleKeyOverride => typeof(AlertDialog);

    public MessageEditor()
    {
        InitializeComponent();
        Recipients.LineLimits = Subject.LineLimits = TextFieldLineLimits.SingleLine;
        Body.LineLimits = TextFieldLineLimits.MultiLine(minLines: 3, maxLines: 6);
    }

    internal void Edit(Email? message = null, bool replyAll = false)
    {
        if (DataContext is not ReplyViewModel mailbox) return;
        mailbox.BeginDraft(message, replyAll);
        IsOpen = true;
        (message == null ? Recipients : Body).Focus();
    }

    private void CloseEditor(object? sender, RoutedEventArgs e) => IsOpen = false;
    private void KeepDraft(object? sender, DismissRequestedEventArgs e) => IsOpen = false;

    private void Save(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ReplyViewModel mailbox && mailbox.SaveToSent()) IsOpen = false;
    }
}
