using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>A manufacturer's paste apertures, square or with rounded corners (TI's PowerWCSP stencils draw them rounded).</summary>
public class PasteApertureTests
{
    private const string Example = "microchip-ftdfn-4-l-pads.json";

    private static async Task<GenerationResult> GenerateAsync(string aperture)
    {
        JsonObject definition = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example(Example)))!.AsObject();
        var first = (JsonObject)definition["landPatterns"]!["manufacturer"]!["pasteApertures"]![0]!;
        foreach ((string key, JsonNode? value) in JsonNode.Parse(aperture)!.AsObject())
        {
            first[key] = value?.DeepClone();
        }

        return await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
    }

    /// <summary>The manufacturer footprint's paste regions' outlines, in mm.</summary>
    private static async Task<List<List<(double X, double Y)>>> PasteAsync(GenerationResult result)
    {
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        PcbComponent mfr = Assert.Single(library.Components.Cast<PcbComponent>(), c => c.Regions.Cast<PcbRegion>().Any(r => r.CustomShapeOf is not null));
        return [.. mfr.Regions.Cast<PcbRegion>().Where(r => r.Layer == OriginalCircuit.Eda.ComponentGenerator.Altium.PcbLibWriter.TopPaste && r.CustomShapeOf is null)
            .Select(r => r.Outline.Select(p => (Math.Round(p.X.ToMm(), 4), Math.Round(p.Y.ToMm(), 4))).ToList())];
    }

    [Fact]
    public async Task Rounded_corners_follow_the_ratio_and_keep_the_aperture_s_size()
    {
        // 0.40 × 0.23 at (-0.29, 0.205) with a full radius (0.115): the ends are half-rounds.
        GenerationResult result = await GenerateAsync("""{ "cornerRatio": 0.5 }""");
        Assert.True(result.Success, string.Join("\n", result.Issues));
        List<List<(double X, double Y)>> paste = await PasteAsync(result);
        Assert.Equal(4, paste.Count);
        Assert.Equal(3, paste.Count(o => o.Count == 4));
        List<(double X, double Y)> rounded = Assert.Single(paste, o => o.Count > 4);

        // Four eight-segment arcs, less the two points the half-rounds share at each end.
        Assert.Equal(34, rounded.Count);
        Assert.Equal(rounded.Count, rounded.Distinct().Count());
        Assert.Equal(-0.49, rounded.Min(p => p.X), 4);
        Assert.Equal(-0.09, rounded.Max(p => p.X), 4);
        Assert.Equal(0.09, rounded.Min(p => p.Y), 4);
        Assert.Equal(0.32, rounded.Max(p => p.Y), 4);

        // Every point lies on the stadium's edge: on a straight side or on an end's half-round.
        foreach ((double x, double y) in rounded)
        {
            double cx = Math.Clamp(x, -0.49 + 0.115, -0.09 - 0.115);
            double d = Math.Sqrt(Math.Pow(x - cx, 2) + Math.Pow(y - 0.205, 2));
            Assert.Equal(0.115, d, 3);
        }
    }

    [Theory]
    [InlineData("""{ "cornerRatio": 0.6 }""", "pasteApertures[0].cornerRatio")]
    [InlineData("""{ "cornerRatio": -0.1 }""", "pasteApertures[0].cornerRatio")]
    [InlineData("""{ "width": 0 }""", "pasteApertures[0].width")]
    [InlineData("""{ "height": -0.2 }""", "pasteApertures[0].height")]
    public async Task Bad_apertures_are_refused_at_their_path(string change, string path)
    {
        GenerationResult result = await GenerateAsync(change);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == $"landPatterns.manufacturer.{path}");
    }
}
