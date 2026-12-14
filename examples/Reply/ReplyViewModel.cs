using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text.Json;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Reply;

public sealed partial class ReplyViewModel : ObservableObject, IDisposable
{
    private readonly Dictionary<string, Bitmap> _avatars = new();
    private readonly List<Email> _emails;

    public ReplyViewModel()
    {
        using var stream = AssetLoader.Open(new Uri("avares://Reply/Assets/emails.json"));
        _emails = JsonSerializer.Deserialize<List<Email>>(stream)!;
        foreach (var email in _emails)
        {
            if (!_avatars.TryGetValue(email.AvatarFile, out var avatar))
            {
                using var image = AssetLoader.Open(new Uri($"avares://Reply/Assets/{email.AvatarFile}"));
                _avatars[email.AvatarFile] = avatar = new Bitmap(image);
            }
            email.Avatar = avatar;
            email.PropertyChanged += EmailChanged;
        }

        // Keep the upstream sample's seven-message fixture in a repeatable order.
        var threads = new[] { 8, 5, 6, 7, 9, 1, 2 }.Select(id => _emails.Single(email => email.Id == id)).ToArray();
        foreach (var email in _emails)
            email.Threads = threads;

        RefreshEmails();
        OpenedEmail = _emails[0];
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
            email.FullName.StartsWith(query, StringComparison.OrdinalIgnoreCase)).ToArray();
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

    public bool HasSelection => _emails.Any(email => email.IsSelected);
    public int SelectionCount => _emails.Count(email => email.IsSelected);
    public bool IsEmpty => Emails.Count == 0;

    public void Open(Email email)
    {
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

    public void ToggleSelection(Email email) => email.IsSelected = !email.IsSelected;

    public void ClearSelection()
    {
        foreach (var email in _emails) email.IsSelected = false;
    }

    public void RemoveSelection()
    {
        var removed = _emails.Where(email => email.IsSelected).ToArray();
        if (removed.Length == 0 && OpenedEmail != null) removed = [OpenedEmail];
        ClearSelection();
        foreach (var email in removed)
        {
            email.PropertyChanged -= EmailChanged;
            _emails.Remove(email);
        }
        if (OpenedEmail != null && removed.Contains(OpenedEmail))
            OpenedEmail = _emails.FirstOrDefault();
        DetailOpen = false;
        RefreshEmails();
    }

    private void RefreshEmails()
    {
        Emails.Clear();
        foreach (var email in _emails) Emails.Add(email);
        RefreshSearchResults();
        OnPropertyChanged(nameof(IsEmpty));
    }

    public void Dispose()
    {
        foreach (var email in _emails) email.PropertyChanged -= EmailChanged;
        foreach (var avatar in _avatars.Values) avatar.Dispose();
    }
}
