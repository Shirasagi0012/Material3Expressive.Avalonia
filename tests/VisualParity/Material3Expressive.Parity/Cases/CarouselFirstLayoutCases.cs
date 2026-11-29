using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ComposeAnimation.TestSupport;
using Material3Expressive.Components;

namespace Material3Expressive.Parity;

public sealed record CarouselFirstLayoutConfig(string Action, string Variant = "Uncontained", int Count = 12);

[ParitySuite("carousel-first-layout")]
public sealed class CarouselFirstLayoutCases
{
    public static IEnumerable<CaseData<CarouselFirstLayoutConfig>> Configurations()
    {
        foreach (var variant in new[] { "MultiBrowse", "Uncontained", "CenteredHero" })
        foreach (var action in new[] { "jump", "animate", "distance", "cancel" })
            yield return new($"{variant.ToLowerInvariant()}.{action}", "Request navigation before first placement", new(action, variant));
        foreach (var action in new[] { "jump", "animate", "distance" })
            yield return new($"empty.{action}", "First placement with an empty data source", new(action, Count: 0));
    }

    [ParityScenario("place", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var c = writer.Metadata.ReadConfig<CarouselFirstLayoutConfig>();
        await using var host = new AvaloniaHost(writer, 320, 140, new ManualTimeProvider());
        var root = new Grid { Background = Brushes.White };
        host.Mount(root);
        host.Frame(0);
        var carousel = new HorizontalCarousel
        {
            Width = 320, Height = 120, VerticalAlignment = VerticalAlignment.Top, ItemWidth = 128, ItemSpacing = 8,
            Variant = Enum.Parse<CarouselVariant>(c.Variant), UserScrollEnabled = false
        };
        var colors = new[] { Brushes.CornflowerBlue, Brushes.Coral, Brushes.DarkSeaGreen };
        for (var i = 0; i < c.Count; i++)
            carousel.Items.Add(new CarouselItem { Background = colors[i % colors.Length], CornerRadius = new(0) });
        using var lifetime = new CancellationTokenSource();
        var used = 0d;
        async Task Request()
        {
            switch (c.Action)
            {
                case "distance": used = await carousel.ScrollByAsync(52, lifetime.Token); break;
                case "animate": await carousel.AnimateScrollToItemAsync(6, cancellationToken: lifetime.Token); break;
                default: await carousel.ScrollToItemAsync(6, lifetime.Token); break;
            }
        }
        var request = Request();
        void Sample(string id) => writer.Submit(host.Snapshot(id, id, [new("pager", "pager", null, [
            Measurement.Numeric("item", carousel.CurrentItem, "index"), Measurement.Numeric("used", used, "dip"),
            Measurement.Flag("completed", request.IsCompleted), Measurement.Flag("cancelled", request.IsCanceled),
            Measurement.Flag("scrolling", carousel.IsScrollInProgress)])]));
        Sample("requested");
        for (var i = 1; i <= 90; i++)
        {
            var time = i * 16000;
            host.AdvanceTo(time);
            if (i == 1 && c.Action == "cancel") lifetime.Cancel();
            if (i == 2) root.Children.Add(carousel);
            host.Frame(time);
            Dispatcher.UIThread.RunJobs();
            host.Draw();
            if (i is 1 or 2 or 3 or 4 or 8 or 16 or 32 or 64 or 90) Sample($"frame-{i}");
        }
        if (request.IsFaulted) await request;
    }
}
