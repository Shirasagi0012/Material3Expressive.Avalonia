using System.Text.Json.Serialization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Reply;

[JsonConverter(typeof(JsonStringEnumConverter<EmailCategory>))]
public enum EmailCategory { Direct, Article, Group }

public enum MailFolder { Inbox, Archive, Trash, Sent }

public sealed record EmailAttachment(string File, string Description)
{
    [JsonIgnore] public Bitmap? Thumbnail { get; internal set; }
}

public sealed partial class Email : ObservableObject
{
    public int Id { get; init; }
    public required EmailCategory Category { get; init; }
    public string Sender { get; init; } = "";
    public string FullName { get; init; } = "";
    public string? SentTo { get; init; }
    public IReadOnlyList<string> Cc { get; init; } = [];
    [JsonIgnore] public string Correspondent => SentTo ?? FullName;
    [JsonIgnore] public string SenderLine => SentTo == null ? Sender : $"To {SentTo}";
    public string AvatarFile { get; init; } = "";
    public string Subject { get; init; } = "";
    public string Body { get; init; } = "";
    public IReadOnlyList<EmailAttachment> Attachments { get; init; } = [];
    public string CreatedAt { get; init; } = "";

    [JsonIgnore] public MailFolder Folder { get; internal set; }
    [JsonIgnore] public Bitmap? Avatar { get; set; }
    [JsonIgnore] public IReadOnlyList<Email> Threads { get; set; } = [];
    [JsonIgnore]
    public IReadOnlyList<Email> Messages => Folder == MailFolder.Inbox
        ? [this, .. Threads.Where(message => message != this && message.Folder == MailFolder.Inbox)]
        : [this];

    [JsonIgnore]
    public string MessageCount => Messages.Count switch
    {
        1 => "1 Message",
        var count => $"{count} Messages"
    };

    internal void RefreshMessages()
    {
        OnPropertyChanged(nameof(Messages));
        OnPropertyChanged(nameof(MessageCount));
    }

    [ObservableProperty]
    public partial bool IsStarred { get; set; }

    [ObservableProperty, JsonIgnore]
    public partial bool IsSelected { get; set; }

    [ObservableProperty, JsonIgnore]
    public partial bool IsOpened { get; set; }
}
