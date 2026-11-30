using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using ComposeAnimation;

namespace Material3Expressive.Parity;

public sealed record AnimatedContentKeyConfig(int InitialWidth);

[ParitySuite("animated-content-key")]
public sealed class AnimatedContentKeyCases
{
    public static IEnumerable<CaseData<AnimatedContentKeyConfig>> Configurations() =>
        [new("replace", "Replace visible content without changing its animation key", new(100))];

    [ParityScenario("replace", Data = nameof(Configurations))]
    public async Task Capture(CaptureWriter writer)
    {
        var config = writer.Metadata.ReadConfig<AnimatedContentKeyConfig>();
        await using var host = new AvaloniaHost(writer, 160, 64);
        static Border Page(int width) => new() { Tag = "calendar", Width = width, Height = 24, Background = Brushes.Black };
        var content = new AnimatedContent
        {
            ContentKeySelector = value => (value as Border)?.Tag,
            Margin = new Thickness(8), HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top, Content = Page(config.InitialWidth)
        };
        host.Mount(new Grid { Background = Brushes.White, Children = { content } });
        host.Frame(0); Sample("initial");
        foreach (var (time, width) in new[] { (16000L, 40), (32000L, 84) })
        {
            host.AdvanceTo(time);
            content.Content = Page(width);
            host.Draw(); host.Frame(time); Sample($"width-{width}");
        }
        void Sample(string id)
        {
            var visible = content.GetVisualDescendants().OfType<Border>().Single(b => Equals(b.Tag, "calendar"));
            writer.Submit(host.Snapshot(id, id, [new("page", "content", null, [
                Measurement.Numeric("width", visible.Bounds.Width, "dip", definition: "content.visible-width")])]));
        }
    }
}
