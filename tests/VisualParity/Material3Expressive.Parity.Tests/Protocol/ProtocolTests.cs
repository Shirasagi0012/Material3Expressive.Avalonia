using Material3Expressive.Parity;
using SkiaSharp;
using Xunit;
using System.Text.Json;
using static Material3Expressive.Parity.Tests.ParityFixture;

namespace Material3Expressive.Parity.Tests;

public sealed class ProtocolTests
{
    [Theory]
    [InlineData("number", "value")]
    [InlineData("point", "x,y")]
    [InlineData("range", "start,endExclusive")]
    [InlineData("rect", "x,y,width,height")]
    [InlineData("color", "r,g,b,a")]
    [InlineData("matrix", "m11,m12,m21,m22,m31,m32")]
    [InlineData("quad", "p0.x,p0.y,p1.x,p1.y,p2.x,p2.y,p3.x,p3.y")]
    public void NumericDefinitionsFixArityEvenWithCustomNames(string kind, string componentNames)
    {
        var expected = componentNames.Split(',');
        var field = Measurement.Vector("value", kind, new double[expected.Length], "dip", "local", "geometry");
        field.Validate();
        var names = field.ComponentNames();
        names[0] = "custom";
        Assert.Equal(expected, field.ComponentNames());
        (field with { Components = names }).Validate();

        var longer = field with { Numbers = new double[names.Length + 1], Components = [.. names, "extra"] };
        Assert.Throws<InvalidDataException>(longer.Validate);
        Assert.Throws<InvalidDataException>((field with { Category = "mixed" }).Validate);
    }

    [Fact]
    public void NumericComponentMeaningParticipatesInPairing()
    {
        var coordinate = Measurement.Vector("value", "point", [20, 40], "dip", "local", "geometry");
        var size = coordinate with { Components = ["width", "height"] };
        Assert.Equal(new[] { "x", "y" }, coordinate.ComponentNames());
        Assert.Equal("notCompared", ParityComparison.Field("value", coordinate, size).Status);
        Assert.Contains("components", ParityComparison.Field("value", coordinate, size).Issue!.Members);
        Assert.Throws<InvalidDataException>(() => (size with { Components = ["width", "width"] }).Validate());
    }

    [Fact]
    public void CollectionIntentMustAgreeWithRastersAndExplainOmissions()
    {
        var c = Capture("compose", Point());
        var sample = c.Samples[0] with { RasterCollection = [new("full", "notRequested", "No image at this step.")] };
        (c with { Samples = [sample] }).Validate();
        Assert.Throws<InvalidDataException>(() => (c with { Samples = [sample with { RasterCollection = [new("full", "captured")] }] }).Validate());
        Assert.Throws<InvalidDataException>(() => (c with { Samples = [sample with { RasterCollection = [new("full", "notRequested")] }] }).Validate());
    }

    [Fact]
    public void DuplicateIdsCyclesAndNonfiniteValuesAreRejected()
    {
        var c = Capture("compose", Point(Measurement.Numeric("x", double.NaN))); Assert.Throws<InvalidDataException>(c.Validate);
        c = Capture("compose", Point(), Point()); Assert.Throws<InvalidDataException>(c.Validate);
        c = Capture("compose", new("a", "container", "b", []), new("b", "container", "a", [])); Assert.Throws<InvalidDataException>(c.Validate);
    }

    [Fact]
    public void BundlePathsRejectSiblingPrefixesBeforeOpeningOrRewritingImages()
    {
        var root = Temp();
        var bundle = Path.Combine(root, "capture");
        var image = new RasterObservation("full", "../capture-old/image.png", 1, 1);
        Assert.Throws<InvalidDataException>(() => PixelData.Validate(bundle, image));
        Assert.Throws<InvalidDataException>(() => PixelData.Read(bundle, image));
        Assert.Throws<InvalidDataException>(() => PixelData.FromPng(bundle, image.Id, image.Image));

        var entry = new ReferenceEntry("metadata", "../references-old/a", "manifest");
        Assert.Throws<InvalidDataException>(() => ReferenceCatalog.CaptureDirectory(root, entry));
        Assert.Equal(Path.Combine(root, "artifacts", "visual-parity", "references", "captures", "a"),
            ReferenceCatalog.CaptureDirectory(root, entry with { Directory = "captures/a" }));
    }

    [Fact]
    public void CaptureManifestIncludesOverviewAndNestedManifestsWhenResealed()
    {
        var directory = Temp();
        var capture = Capture("avalonia", Point());
        ParityJson.Write(Path.Combine(directory, "observations.json"), capture);
        ParityJson.Write(Path.Combine(directory, "nested", "manifest.json"), new { id = 1 });
        File.WriteAllText(Path.Combine(directory, "overview.md"), "part of capture");

        ParityJson.Seal(directory, capture.Runner, capture.Environment);
        var path = Path.Combine(directory, "manifest.json");
        var original = File.ReadAllBytes(path);
        ParityJson.Seal(directory, capture.Runner, capture.Environment);
        Assert.Equal(original, File.ReadAllBytes(path));
        var manifest = ParityJson.Read<ArtifactManifest>(path);
        Assert.Equal(["nested/manifest.json", "observations.json", "overview.md"], manifest.Files.Keys);
        ParityJson.Verify(directory + Path.DirectorySeparatorChar);
    }

    [Fact]
    public void ManifestRejectsTamperedOrAddedFiles()
    {
        var d = Temp(); var c = Capture("compose", Point()); ParityJson.Write(Path.Combine(d, "observations.json"), c); ParityJson.Seal(d, c.Runner, c.Environment); ParityJson.Verify(d);
        File.WriteAllText(Path.Combine(d, "extra.txt"), "new"); Assert.Throws<InvalidDataException>(() => ParityJson.Verify(d)); File.Delete(Path.Combine(d, "extra.txt"));
        File.AppendAllText(Path.Combine(d, "observations.json"), " "); Assert.Throws<InvalidDataException>(() => ParityJson.Verify(d));
    }

    [Fact]
    public void ManifestRejectsWrongPngDimensionsEvenWhenResealed()
    {
        var d = Temp(); Directory.CreateDirectory(d); using var bitmap = new SKBitmap(1, 1); bitmap.Erase(new SKColor(80, 120, 200, 128));
        File.WriteAllBytes(Path.Combine(d, "image.png"), bitmap.Encode(SKEncodedImageFormat.Png, 100).ToArray()); var raster = PixelData.FromPng(d, "full", "image.png");
        var c = Capture("compose", Point()); c = c with { Samples = [c.Samples[0] with { Rasters = [raster] }] };
        ParityJson.Write(Path.Combine(d, "observations.json"), c); ParityJson.Seal(d, c.Runner, c.Environment); ParityJson.Verify(d);
        Assert.Empty(Directory.GetFiles(d, "*.rgba"));
        c = c with { Samples = [c.Samples[0] with { Rasters = [raster with { Width = 2 }] }] };
        ParityJson.Write(Path.Combine(d, "observations.json"), c); ParityJson.Seal(d, c.Runner, c.Environment);
        Assert.Throws<InvalidDataException>(() => ParityJson.Verify(d));
    }

    [Fact]
    public void CanonicalDecodePreservesStraightRgbUnderZeroAlpha()
    {
        var directory=Temp();Directory.CreateDirectory(directory);
        using var bitmap=new SKBitmap(new SKImageInfo(2,1,SKColorType.Rgba8888,SKAlphaType.Unpremul));
        bitmap.SetPixel(0,0,new SKColor(80,120,200,0)); bitmap.SetPixel(1,0,new SKColor(81,121,201,128));
        var path=Path.Combine(directory,"pixels.png");File.WriteAllBytes(path,bitmap.Encode(SKEncodedImageFormat.Png,100).ToArray());
        var decoded=PixelData.DecodePng(path);
        Assert.Equal(new byte[] {80,120,200,0,81,121,201,128},decoded.Bytes);
    }

    [Theory]
    [InlineData("straight-srgba8.png")]
    [InlineData("linear-gamma.png")]
    public void PersistedPngContainsTheCanonicalComparisonPixels(string name)
    {
        var path = Path.Combine(Temp(), "image.png");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.Copy(Path.Combine(Program.FindRoot(), "tests/VisualParity/report/tests/fixtures", name), path);
        var expected = PixelData.DecodePng(path).Bytes;
        var raster = PixelData.FromPng(Path.GetDirectoryName(path)!, "full", "image.png");
        Assert.Equal(expected, PixelData.Read(Path.GetDirectoryName(path)!, raster));
        if (name == "straight-srgba8.png")
            Assert.Equal(new byte[] {80,120,200,0,81,121,201,128,255,40,10,255}, expected);
        using var bitmap = SKBitmap.Decode(path);
        Assert.NotNull(bitmap);
        // Encoding sRGB comparison bytes must eliminate the input's linear gamma.
        Assert.DoesNotContain("gAMA", System.Text.Encoding.ASCII.GetString(File.ReadAllBytes(path)));
    }

    [Fact]
    public void SubmitDetachesMutableCollections()
    {
        var root = Program.FindRoot(); var d = Temp(); var input = Path.Combine(d, "case.json"); ParityJson.Write(input, Metadata);
        var writer = new CaptureWriter(Metadata, input, d, root); var field = Measurement.Numeric("value", 1); writer.Submit(new("initial", 0, "custom", [Point(field)], [])); field.Numbers![0] = 2;
        Assert.Equal(1, writer.Finish().Samples.Single().Points.Single().Measurements.Single().Numbers![0]);
    }

    [Fact]
    public void MetadataContainsEntriesInsteadOfAnExecutionLanguage()
    {
        var scenarios = ScenarioDiscovery.Discover([typeof(ScenarioDiscoveryTests.DataSuite)]);
        foreach (var m in ScenarioDiscovery.Expand(scenarios.Values))
        { m.Validate(); Assert.True(scenarios.ContainsKey(new(m.Suite, m.Scenario))); }
        var path = Path.Combine(Temp(), "invalid.json"); ParityJson.Write(path, new { schemaVersion = 4, id = "test.fixture", title = "t", suite = "test", scenario = "a", config = new { }, events = new[] { "down" } });
        Assert.Throws<JsonException>(() => ParityJson.Read<CaseMetadata>(path));
    }
}
