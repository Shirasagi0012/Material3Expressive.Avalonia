using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Material3Expressive.Catalog;
using Material3Expressive.Components;
using Xunit;

namespace Material3Expressive.Parity.Tests;

public sealed class DockedSearchFixtureTests
{
    [AvaloniaFact]
    public void Headless_runner_builds_the_demo_and_uses_its_live_query_handler()
    {
        Assert.Same(typeof(DockedSearchResultsCases).Assembly, typeof(SearchBarDemo).Assembly);
        var demo = new SearchBarDemo();
        try
        {
            var search = demo.FindControl<DockedSearchBar>("Search")!;
            var query = Assert.IsType<SearchBarInputField>(search.InputField);
            query.EditingState.SetTextAndPlaceCursorAtEnd("Card");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(["Card"], Assert.IsAssignableFrom<IEnumerable<string>>(search.Content));
        }
        finally
        {
            demo.Close();
        }
    }
}
