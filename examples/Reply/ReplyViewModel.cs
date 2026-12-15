using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;
using MaterialSymbols;

namespace Reply;

public sealed partial class ReplyViewModel : ObservableObject, IDisposable
{
    private readonly Dictionary<(string File, int Width), Bitmap> _images = [];
    private readonly List<Email> _emails;
    private readonly Dictionary<(Email? Message, bool ReplyAll), MailDraft> _drafts = [];
    private (MailFolder From, Email[] Messages)? _lastMove;

    public ReplyAccount Account { get; }
    public Bitmap ProfileImage { get; }

    public ReplyViewModel() : this(ReplyAccount.All[0]) { }

    internal ReplyViewModel(ReplyAccount account)
    {
        Account = account;
        ProfileImage = LoadImage(account.AvatarFile, 128);
        using var stream = AssetLoader.Open(new Uri("avares://Reply/Assets/emails.json"));
        _emails = JsonSerializer.Deserialize<List<Email>>(stream)!;
        foreach (var email in _emails)
        {
            email.Avatar = LoadImage(email.AvatarFile);
            foreach (var attachment in email.Attachments) attachment.Thumbnail = LoadImage(attachment.File, 160);
            email.PropertyChanged += EmailChanged;
        }

        // Keep the upstream sample's seven-message fixture in a repeatable order.
        var threads = new[] { 8, 5, 6, 7, 9, 1, 2 }.Select(id => _emails.Single(email => email.Id == id)).ToArray();
        foreach (var email in _emails)
            email.Threads = threads;

        RefreshEmails();
    }

    internal Bitmap LoadImage(string file, int width = 0)
    {
        if (_images.TryGetValue((file, width), out var bitmap)) return bitmap;
        using var image = AssetLoader.Open(new Uri($"avares://Reply/Assets/{file}"));
        bitmap = width == 0 ? new Bitmap(image) : Bitmap.DecodeToWidth(image, width);
        _images.Add((file, width), bitmap);
        return bitmap;
    }

    public IReadOnlyList<ReplyDestination> Destinations { get; } =
    [
        new("Inbox", MaterialSymbolCodepoint.Inbox) { IsSelected = true },
        new("Direct Messages", MaterialSymbolCodepoint.ChatBubble, EmailCategory.Direct),
        new("Articles", MaterialSymbolCodepoint.Article, EmailCategory.Article),
        new("Groups", MaterialSymbolCodepoint.Group, EmailCategory.Group)
    ];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(InInbox), nameof(InTrash))]
    public partial MailFolder Folder { get; private set; }

    public bool InInbox => Folder == MailFolder.Inbox;
    public bool InTrash => Folder == MailFolder.Trash;

    public void Navigate(ReplyDestination destination)
    {
        if (!Destinations.Contains(destination)) throw new ArgumentException("Unknown destination.", nameof(destination));
        Navigate(MailFolder.Inbox, destination);
    }

    public void Navigate(MailFolder folder) => Navigate(folder, folder == MailFolder.Inbox ? Destinations[0] : null);

    private void Navigate(MailFolder folder, ReplyDestination? destination)
    {
        if (!Enum.IsDefined(folder)) throw new ArgumentOutOfRangeException(nameof(folder));
        Folder = folder;
        SearchText = "";
        DetailOpen = false;
        ClearSelection();
        foreach (var item in Destinations) item.IsSelected = item == destination;
        RefreshEmails();
    }

    public ObservableCollection<Email> Emails { get; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EmptySearchMessage))]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<Email> SearchResults { get; private set; } = [];

    public string EmptySearchMessage => string.IsNullOrEmpty(SearchText) ? "No search history" : "No items found";

    partial void OnSearchTextChanged(string value) => RefreshSearchResults();

    // ReplyAppBars.kt searches the currently displayed mailbox without filtering the list behind it.
    private void RefreshSearchResults()
    {
        var query = SearchText;
        SearchResults = string.IsNullOrEmpty(query) ? [] : Emails.Where(email =>
            email.Subject.StartsWith(query, StringComparison.OrdinalIgnoreCase) ||
            email.Correspondent.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray();
    }

    [ObservableProperty]
    public partial Email? OpenedEmail { get; private set; }

    partial void OnOpenedEmailChanged(Email? oldValue, Email? newValue)
    {
        if (oldValue is not null) oldValue.IsOpened = false;
        if (newValue is not null) newValue.IsOpened = true;
    }

    [ObservableProperty]
    public partial bool DetailOpen { get; set; }

    public bool HasSelection => Emails.Any(email => email.IsSelected);
    public int SelectionCount => Emails.Count(email => email.IsSelected);
    public bool IsEmpty => Emails.Count == 0;

    public void Open(Email email)
    {
        if (!Emails.Contains(email)) return;
        if (HasSelection)
        {
            ToggleSelection(email);
            return;
        }
        OpenedEmail = email;
        DetailOpen = true;
    }

    private void EmailChanged(object? sender, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != nameof(Email.IsSelected)) return;
        OnPropertyChanged(nameof(HasSelection));
        OnPropertyChanged(nameof(SelectionCount));
    }

    public void ToggleSelection(Email email)
    {
        if (Emails.Contains(email)) email.IsSelected = !email.IsSelected;
    }

    public void ClearSelection()
    {
        foreach (var email in _emails) email.IsSelected = false;
    }

    [ObservableProperty]
    public partial MailDraft Draft { get; private set; } = new();

    public void BeginDraft(Email? message = null, bool replyAll = false)
    {
        if (message != null && !_emails.Contains(message)) throw new ArgumentException("Unknown message.", nameof(message));
        var key = (message, ReplyAll: replyAll && message != null);
        if (!_drafts.TryGetValue(key, out var draft))
            _drafts.Add(key, draft = new MailDraft(message, key.ReplyAll));
        Draft = draft;
    }

    public bool SaveToSent()
    {
        var draft = Draft;
        if (!draft.CanSave) return false;
        var sent = new Email
        {
            Id = _emails.Max(email => email.Id) + 1,
            Folder = MailFolder.Sent,
            Category = draft.Message?.Category ?? EmailCategory.Direct,
            Sender = Account.Name,
            FullName = Account.Name,
            SentTo = draft.To.Text.Trim(),
            Avatar = ProfileImage,
            AvatarFile = Account.AvatarFile,
            Subject = string.IsNullOrWhiteSpace(draft.Subject.Text) ? "(No subject)" : draft.Subject.Text,
            Body = draft.Body.Text,
            CreatedAt = "Just now"
        };
        sent.PropertyChanged += EmailChanged;
        _emails.Insert(0, sent);
        _drafts.Remove((draft.Message, draft.ReplyAll));
        Draft = new MailDraft();
        Navigate(MailFolder.Sent);
        Open(sent);
        return true;
    }

    public bool MoveSelectionTo(MailFolder folder) =>
        Move(folder, Emails.Where(email => email.IsSelected).ToArray());

    public bool MoveOpenedTo(MailFolder folder) => OpenedEmail != null && Move(folder, [OpenedEmail]);

    private bool Move(MailFolder folder, Email[] messages)
    {
        if (!Enum.IsDefined(folder) || folder == MailFolder.Sent || messages.Length == 0 || folder == Folder) return false;
        _lastMove = (Folder, messages);
        foreach (var email in messages)
        {
            email.IsSelected = false;
            email.Folder = folder;
        }
        RefreshEmails();
        return true;
    }

    public bool UndoLastMove()
    {
        if (_lastMove is not { } move) return false;
        _lastMove = null;
        foreach (var email in move.Messages)
        {
            email.IsSelected = false;
            email.Folder = move.From;
        }
        RefreshEmails();
        return true;
    }

    private void RefreshEmails()
    {
        var destination = Destinations.SingleOrDefault(item => item.IsSelected);
        Emails.Clear();
        foreach (var email in _emails.Where(mail => mail.Folder == Folder && (destination?.Includes(mail) ?? true)))
            Emails.Add(email);
        if (OpenedEmail == null || !Emails.Contains(OpenedEmail))
        {
            DetailOpen = false;
            OpenedEmail = Emails.FirstOrDefault();
        }
        else OpenedEmail.RefreshMessages();
        RefreshSearchResults();
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Dispose()
    {
        foreach (var email in _emails) email.PropertyChanged -= EmailChanged;
        foreach (var bitmap in _images.Values) bitmap.Dispose();
        _images.Clear();
    }
}
