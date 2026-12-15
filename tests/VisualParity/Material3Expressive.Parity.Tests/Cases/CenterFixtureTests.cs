using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Layout;
using Avalonia.Media;
using Xunit;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class CenterFixtureTests
{
    [AvaloniaFact]
    public async Task CenterFixtureUsesPhysicalHalfTiesAndPreservesChildAlignment()
    {
        var result = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer, 20, 20);
            var child = new Border { Width = 9.75, Height = 13.75, Background = Brushes.Red };
            host.Mount(CaseDefaults.Center(child));
            host.Frame(0);
            Assert.Equal(HorizontalAlignment.Stretch, child.HorizontalAlignment);
            Assert.Equal(VerticalAlignment.Stretch, child.VerticalAlignment);
            foreach (var direction in new[] { FlowDirection.LeftToRight, FlowDirection.RightToLeft })
            {
                host.Window.FlowDirection = direction;
                host.Draw();
                var box = AvaloniaMeasurements.Geometry(child, host.Window).Single(m => m.Name == "box");
                // Density 4: 41 and 25 spare pixels give offsets 21 and 13.
                Assert.Equal(new[] { 5.25, 3.25, 9.75, 13.75 }, box.Numbers);
                writer.Submit(host.Snapshot(direction.ToString(), "fixture", []));
            }
        });
        Assert.Empty(result.Capture.Errors);
    }
}
