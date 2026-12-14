using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Styling;
using Material3Expressive.Components;
using Material3Expressive.Foundation.Overlays;
using Material3Expressive.Foundation.Tokens;
using Material3Expressive.Tokens;

namespace Reply;

public partial class MainWindow : Window
{
    private readonly Dictionary<ReplyAccount, ReplyViewModel> _mailboxes = [];
    private ReplyViewModel Mailbox => (ReplyViewModel)DataContext!;
    private CancellationTokenSource? _moveNotice;

    public MainWindow()
    {
        InitializeComponent();
        var density = new MaterialResource();
        var compact = new CompactDensityTokenSource();
        Resources.MergedDictionaries.Add(density);
        CompactLayout.PropertyChanged += (_, change) =>
        {
            if (change.Property != MenuItem.IsCheckedProperty) return;
            if (CompactLayout.IsChecked) density.Children.Add(compact);
            else density.Children.Remove(compact);
            Classes.Set("compact", CompactLayout.IsChecked);
        };
        foreach (var account in ReplyAccount.All)
        {
            var item = new MenuItem { Header = account.DisplayName, Tag = account };
            item.Click += (_, _) => SwitchAccount(account);
            Accounts.Items.Add(item);
        }
        SwitchAccount(ReplyAccount.All[0]);
        InitializePanes();
        Closed += (_, _) =>
        {
            _moveNotice?.Cancel();
            foreach (var mailbox in _mailboxes.Values) mailbox.Dispose();
        };
        KeyDown += OnKeyDown;
    }

    private void SwitchAccount(ReplyAccount account)
    {
        if (DataContext is ReplyViewModel current)
        {
            if (current.Account == account) return;
            _moveNotice?.Cancel();
            Editor.IsOpen = false;
            Search.IsExpanded = false;
            current.PropertyChanged -= OnMailboxChanged;
            current.Navigate(MailFolder.Inbox);
            // Clearing Text is an undoable edit. Detach the old undo and IME session as well.
            SearchBox.EditingState = new TextFieldState();
            MailScroll.Offset = ThreadScroll.Offset = default;
        }
        if (!_mailboxes.TryGetValue(account, out var mailbox))
            _mailboxes.Add(account, mailbox = new ReplyViewModel(account));
        DataContext = mailbox;
        mailbox.PropertyChanged += OnMailboxChanged;
        if (MailPanes.ScaffoldState != null) UpdatePanes();
        foreach (var item in Accounts.Items.OfType<MenuItem>()) item.IsEnabled = !Equals(item.Tag, account);
    }

    private void OpenEmail(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Email email })
        {
            Mailbox.Open(email);
            ThreadScroll.Offset = default;
        }
    }

    private async void Compose(object? sender, RoutedEventArgs e)
    {
        if (ModalDrawer.State.TargetValue == DrawerValue.Open)
        {
            await SetDrawerOpenAsync(false);
            if (!IsVisible || !ModalDrawer.State.IsClosed) return;
        }
        Search.IsExpanded = false;
        Editor.Edit();
    }

    private void ReplyToSender(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Email message }) Editor.Edit(message);
    }

    private void ReplyToAll(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Email message }) Editor.Edit(message, replyAll: true);
    }

    private void PreviewAttachment(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: EmailAttachment attachment }) return;
        AttachmentPreview.Title = attachment.Description;
        PreviewPhoto.Source = Mailbox.LoadImage(attachment.File);
        AttachmentPreview.IsOpen = true;
    }

    private void DismissPreview(object? sender, DismissRequestedEventArgs e) => AttachmentPreview.IsOpen = false;
    private void ClosePreview(object? sender, RoutedEventArgs e) => AttachmentPreview.IsOpen = false;

    private void ExpandSearch(object? sender, RoutedEventArgs e)
    {
        Search.IsExpanded = true;
        if (!SearchBox.IsFocused) SearchBox.Focus();
    }

    private void CollapseSearch(object? sender, RoutedEventArgs e) => Search.IsExpanded = false;

    private void ClearSearch(object? sender, RoutedEventArgs e)
    {
        Search.IsExpanded = false;
        Mailbox.SearchText = "";
    }

    private void OpenSearchResult(object? sender, RoutedEventArgs e)
    {
        Mailbox.ClearSelection();
        OpenEmail(sender, e);
        ClearSearch(sender, e);
    }

    private void SelectEmail(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Email email }) Mailbox.ToggleSelection(email);
        e.Handled = true;
    }

    private void ToggleStar(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { DataContext: Email email }) email.IsStarred = !email.IsStarred;
        e.Handled = true;
    }

    private void ClearSelection(object? sender, RoutedEventArgs e) => Mailbox.ClearSelection();

    private void OpenFolder(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { Tag: MailFolder folder }) return;
        Search.IsExpanded = false;
        Mailbox.Navigate(folder);
        MailScroll.Offset = ThreadScroll.Offset = default;
    }

    private async void MoveSelection(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: MailFolder folder } && Mailbox.MoveSelectionTo(folder))
            await ShowUndoAsync(folder);
    }

    private async void MoveOpened(object? sender, RoutedEventArgs e)
    {
        if (sender is Control { Tag: MailFolder folder } && Mailbox.MoveOpenedTo(folder))
            await ShowUndoAsync(folder);
    }

    private async Task ShowUndoAsync(MailFolder folder)
    {
        _moveNotice?.Cancel();
        using var notice = new CancellationTokenSource();
        _moveNotice = notice;
        try
        {
            var result = await Messages.State.ShowSnackbarAsync($"Moved to {folder}", "Undo",
                withDismissAction: true, duration: SnackbarDuration.Long, cancellationToken: notice.Token);
            if (result == SnackbarResult.ActionPerformed && !notice.IsCancellationRequested) Mailbox.UndoLastMove();
        }
        catch (OperationCanceledException) when (notice.IsCancellationRequested) { }
        finally
        {
            if (_moveNotice == notice) _moveNotice = null;
        }
    }

    private void BackToList(object? sender, RoutedEventArgs e) => Mailbox.DetailOpen = false;

    private async void SelectDestination(object? sender, RoutedEventArgs e)
    {
        if (sender is not Control { DataContext: ReplyDestination destination }) return;
        Search.IsExpanded = false;
        Mailbox.Navigate(destination);
        MailScroll.Offset = ThreadScroll.Offset = default;
        await SetDrawerOpenAsync(false);
    }

    private async void OpenDrawer(object? sender, RoutedEventArgs e) => await SetDrawerOpenAsync(true);
    private async void CloseDrawer(object? sender, RoutedEventArgs e) => await SetDrawerOpenAsync(false);

    private async Task SetDrawerOpenAsync(bool open)
    {
        try
        {
            if (open) await ModalDrawer.State.OpenAsync();
            else await ModalDrawer.State.CloseAsync();
        }
        catch (OperationCanceledException)
        {
            // A subsequent drawer action or window close cancels the current animation.
        }
    }

    private void UseLightTheme(object? sender, RoutedEventArgs e) => RequestedThemeVariant = ThemeVariant.Light;
    private void UseDarkTheme(object? sender, RoutedEventArgs e) => RequestedThemeVariant = ThemeVariant.Dark;
    private void UseSystemTheme(object? sender, RoutedEventArgs e) => RequestedThemeVariant = ThemeVariant.Default;

    private void FocusQueryWhenVisible(object? sender, EventArgs e)
    {
        if (Search.IsExpanded)
        {
            if (!SearchBox.IsFocused && !SearchBox.Focus()) return;
            SearchBox.SelectAll();
        }
        SearchBox.LayoutUpdated -= FocusQueryWhenVisible;
    }

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (AttachmentPreview.IsOpen || Editor.IsOpen) return;
        if (e.Key == Key.F && e.KeyModifiers.HasFlag(KeyModifiers.Control))
        {
            Mailbox.DetailOpen = false;
            Search.IsExpanded = true;
            // Returning from the detail pane may still be mounting the list.
            SearchBox.LayoutUpdated -= FocusQueryWhenVisible;
            SearchBox.LayoutUpdated += FocusQueryWhenVisible;
            FocusQueryWhenVisible(this, EventArgs.Empty);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (ModalDrawer.State.TargetValue == DrawerValue.Open) _ = SetDrawerOpenAsync(false);
            else if (Search.IsExpanded) return; // Let DockedSearchBar dispatch its window-wide collapse request.
            else if (Mailbox.HasSelection) Mailbox.ClearSelection();
            else if (Mailbox.SearchText.Length != 0) Mailbox.SearchText = "";
            else Mailbox.DetailOpen = false;
            e.Handled = true;
        }
    }
}
