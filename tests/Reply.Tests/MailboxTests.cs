using Avalonia.Headless.XUnit;
using Xunit;

namespace Reply.Tests;

public class MailboxTests
{
    [AvaloniaFact]
    public void SearchingUsesPrefixesAndDoesNotChangeInboxOrSelection()
    {
        using var model = new ReplyViewModel();
        var inbox = model.Emails.ToArray();
        model.ToggleSelection(inbox[0]);
        Assert.Empty(model.SearchResults);
        Assert.Equal("No search history", model.EmptySearchMessage);
        model.SearchText = "PAR";
        Assert.Empty(model.SearchResults);
        Assert.Equal("No items found", model.EmptySearchMessage);
        model.SearchText = "bONjour";
        Assert.Same(inbox[2], Assert.Single(model.SearchResults));
        model.SearchText = "Allison";
        Assert.Equal([2, 10, 11], model.SearchResults.Select(email => email.Id));
        model.SearchText = "";
        Assert.Empty(model.SearchResults);
        Assert.Equal(inbox, model.Emails);
        Assert.Same(inbox[0], Assert.Single(model.Emails, mail => mail.IsSelected));
    }

    [AvaloniaFact]
    public void SelectingAThreadSenderUpdatesTheListAndSummaryOnce()
    {
        using var model = new ReplyViewModel();
        Assert.Equal(12, model.Emails.Count);
        var first = Assert.IsType<Email>(model.OpenedEmail);
        Assert.Equal(7, first.Threads.Count);
        var sender = first.Threads[0];
        Assert.Same(sender, model.Emails.Single(mail => mail.Id == sender.Id));
        var changes = new List<string?>();
        model.PropertyChanged += (_, change) => changes.Add(change.PropertyName);
        sender.IsSelected = true;
        sender.IsSelected = true;
        Assert.Equal(1, model.SelectionCount);
        Assert.True(model.HasSelection);
        Assert.Single(changes, property => property == nameof(model.SelectionCount));
        Assert.Single(changes, property => property == nameof(model.HasSelection));

        model.Open(model.Emails[1]);
        Assert.Same(first, model.OpenedEmail);
        Assert.Equal(2, model.SelectionCount);
        model.ClearSelection();
        Assert.False(model.HasSelection);
        Assert.All(model.Emails, mail => Assert.False(mail.IsSelected));
    }
}
