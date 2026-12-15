using static Material3Expressive.Parity.Tests.ParityFixture;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Material3Expressive.Parity;
using Xunit;

namespace Material3Expressive.Parity.Tests;

public sealed class PhysicalLayoutTests
{
    [AvaloniaFact]
    public async Task TimeInputSeparatesTheFormattedParagraphFromItsTwoLineAllocation()
    {
        var metadata = CaseMetadata.Create("time-input-presentation.fixture", "Localized supporting text",
            "time-input-presentation", "presentation",
            new TimeInputPresentationConfig(Clock24: true, Dynamic: true, Action: "digits", Culture: "ar-EG"));
        var (capture, _) = await Actual(new TimeInputPresentationCases().Capture, metadata: metadata);
        Assert.Empty(capture.Errors);
        var error = capture.Samples.Single(s => s.Id == "invalid-draft").Points.Single(p => p.Id == "error-0");
        double Value(string name) => error.Measurements.Single(m => m.Name == name).Numbers!.Single();
        Assert.True(Value("paragraphHeight") > 0);
        Assert.Equal(Math.Max(2 * Value("lineHeight"), Value("paragraphHeight")), Value("layoutHeight"));
    }

    [AvaloniaTheory]
    [InlineData("edge", true)]
    [InlineData("touch-edge", true)]
    [InlineData("edge", false)]
    [InlineData("touch-edge", false)]
    public async Task TimeSideControlEdgeInputStartsOutsideThePhysicalLeftEdge(string action, bool rtl)
    {
        var metadata = CaseMetadata.Create("time-picker-side-control.fixture", "Physical edge input",
            "time-picker-side-control", "side-control", new TimeSideControlConfig("scroll", Rtl: rtl, Action: action));
        var (capture, _) = await Actual(new TimeSideControlCases().Capture, metadata: metadata);
        Assert.Empty(capture.Errors);
        var pm = capture.Samples[0].Points.Single(p => p.Id == "pm").Measurements;
        var box = pm.Single(m => m.Name == "box").Numbers!;
        var x = box[0] - 3;
        var y = box[1] + box[3] / 2;
        var inputs = capture.Trace.Where(t => t.Operation == "input").ToList();
        Assert.Equal(4, inputs.Count);
        Assert.All(inputs, input =>
        {
            var data = input.Data!.Value;
            Assert.Equal(x, data.GetProperty("x").GetDouble());
            Assert.Equal(y, data.GetProperty("y").GetDouble());
        });
        Assert.Equal(new[] { box[0], box[1], box[0] + box[2], box[1],
            box[0] + box[2], box[1] + box[3], box[0], box[1] + box[3] }, pm.Single(m => m.Name == "corners").Numbers);
    }

    [AvaloniaFact]
    public async Task PhysicalCornersUndoOnlyLayoutMirroringAndRetainExplicitTransforms()
    {
        var (capture, _) = await Actual(async writer =>
        {
            await using var host = new AvaloniaHost(writer, 40, 20);
            var box = new Border();
            var ltr = new Border { FlowDirection = FlowDirection.LeftToRight };
            var text = new TextBlock { Text = "10" };
            host.Mount(new Grid { FlowDirection = FlowDirection.RightToLeft, Children = { box, ltr, text } });
            host.Frame(0);

            Measurement Corners(Control c, bool physical = true) =>
                AvaloniaMeasurements.Geometry(c, host.Window, physical).Single(m => m.Name == "corners");

            double[] forward = [0, 0, 40, 0, 40, 20, 0, 20];
            double[] backward = [40, 0, 0, 0, 0, 20, 40, 20];
            Assert.Equal(backward, Corners(box, physical: false).Numbers);
            Assert.Equal("layout.box.corners.unclipped", Corners(box, physical: false).Definition);
            Assert.Equal("layout.box.physical-corners.unclipped", Corners(box).Definition);
            Assert.Equal(forward, Corners(box).Numbers);
            Assert.Equal(forward, Corners(ltr).Numbers);
            Assert.Equal(forward, Corners(text).Numbers);

            box.RenderTransform = new ScaleTransform(-1, 1);
            Assert.Equal(backward, Corners(box).Numbers);
            box.RenderTransform = new MatrixTransform(new Matrix(-1, 0, 0, -1, 0, 0));
            Assert.Equal(new double[] { 40, 20, 0, 20, 0, 0, 40, 0 }, Corners(box).Numbers);
            writer.Submit(host.Snapshot("rotation", "fixture", [Point(Corners(box))], image: false));
        });
        Assert.Empty(capture.Errors);
    }
}
