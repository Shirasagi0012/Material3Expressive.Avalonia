using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;
using Material3Expressive.Components;

namespace Reply;

public sealed class MailDraft : ObservableObject
{
    internal MailDraft(Email? message = null, bool replyAll = false)
    {
        Message = message;
        ReplyAll = replyAll;
        if (message != null)
        {
            var recipients = replyAll
                ? string.Join(", ", message.Cc.Prepend(message.Correspondent).Distinct(StringComparer.OrdinalIgnoreCase))
                : message.Correspondent;
            To.SetTextAndPlaceCursorAtEnd(recipients);
            Subject.SetTextAndPlaceCursorAtEnd(message.Subject);
        }
        To.PropertyChanged += UpdateAvailability;
        Body.PropertyChanged += UpdateAvailability;
    }

    internal Email? Message { get; }
    internal bool ReplyAll { get; }
    public string Title => Message == null ? "New message" : ReplyAll ? "Reply all" : "Reply";
    public TextFieldState To { get; } = new();
    public TextFieldState Subject { get; } = new();
    public TextFieldState Body { get; } = new();
    public bool CanSave => !string.IsNullOrWhiteSpace(To.Text) && !string.IsNullOrWhiteSpace(Body.Text);

    private void UpdateAvailability(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName == nameof(TextFieldState.Text)) OnPropertyChanged(nameof(CanSave));
    }
}
