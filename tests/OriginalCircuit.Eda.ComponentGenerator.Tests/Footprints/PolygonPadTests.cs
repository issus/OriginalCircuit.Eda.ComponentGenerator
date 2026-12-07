using System.Text.Json;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using PadShape = OriginalCircuit.Eda.ComponentGenerator.Model.PadShape;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Polygon pads: a manufacturer land whose copper is its own outline (Microchip's L-shaped FTDFN-4
/// lands, DS20006118A p.21), written as Altium custom-shape pads.
/// </summary>
public class PolygonPadTests
{
    private const string Example = "microchip-ftdfn-4-l-pads.json";

    /// <summary>Pin 1's land relative to its anchor (-0.31, 0.205): a 0.44 × 0.23 arm with a 0.23 × 0.21 stub at its inner end.</summary>
    private static readonly Vec2[] Pin1 = [new(-0.22, -0.115), new(0.22, -0.115), new(0.22, 0.325), new(-0.01, 0.325), new(-0.01, 0.115), new(-0.22, 0.115)];

    private static async Task<GenerationResult> GenerateAsync(string json)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        return result;
    }

    [Fact]
    public void An_L_shaped_outline_has_the_area_of_its_arm_and_stub_and_holds_its_anchor()
    {
        Assert.Equal((0.44 * 0.23) + (0.23 * 0.21), Polygon2.SignedArea(Pin1), 9);
        Assert.True(Polygon2.IsSimple(Pin1));
        Assert.True(Polygon2.ContainsStrictly(Pin1, Vec2.Zero));
        Assert.True(Polygon2.ContainsStrictly(Pin1, new Vec2(0.1, 0.25)), "inside the stub");
        Assert.False(Polygon2.ContainsStrictly(Pin1, new Vec2(-0.1, 0.25)), "in the L's notch");
        Assert.False(Polygon2.IsSimple([new(0, 0), new(1, 1), new(1, 0), new(0, 1)]), "a bow tie crosses itself");
    }

    [Fact]
    public void A_polygon_pad_is_bounded_and_turned_by_its_outline()
    {
        Pad pad = Pad.Polygon("1", new Vec2(-0.31, 0.205), Pin1);
        Assert.Equal(PadShape.Polygon, pad.Shape);
        AssertRect(new Rect2(new Vec2(-0.53, 0.09), new Vec2(-0.09, 0.53)), pad.Bounds);
        Assert.Equal(0.44, pad.Width, 9);
        Assert.Equal(0.44, pad.Height, 9);

        // A quarter turn about the footprint origin turns the outline and keeps the pad unrotated.
        Pad turned = pad.Rotated(Rotation.FromDegrees(90));
        Assert.Equal(0, turned.Rotation);
        Assert.Equal(-0.205, turned.Centre.X, 9);
        Assert.Equal(-0.31, turned.Centre.Y, 9);
        AssertRect(new Rect2(new Vec2(-0.53, -0.53), new Vec2(-0.09, -0.09)), turned.Bounds);
    }

    [Fact]
    public void Polygon_pads_are_measured_by_their_outlines()
    {
        // Pin 1 and pin 2 (mirrored in Y) face each other across the centre line, 0.18 apart.
        Pad one = Pad.Polygon("1", new Vec2(-0.31, 0.205), Pin1);
        Pad two = Pad.Polygon("2", new Vec2(-0.31, -0.205), [.. Pin1.Select(p => new Vec2(p.X, -p.Y))]);
        Assert.Equal(0.18, FootprintGenerator.PadGap(one, two), 9);

        // Against a rectangle in the L's notch (x -0.48 to -0.38, y 0.40 to 0.50) the gap is to the stub's
        // inner side at x -0.32, not to the bounding box, which overlaps it.
        var notch = new Pad("5", new Vec2(-0.43, 0.45), 0.1, 0.1, PadShape.Rectangle);
        Assert.Equal(0.06, FootprintGenerator.PadGap(one, notch), 9);
    }

    [Fact]
    public async Task Each_land_is_one_custom_shape_pad_that_reads_back_linked_to_its_outline()
    {
        GenerationResult result = await GenerateAsync(await File.ReadAllTextAsync(TestPaths.Example(Example)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);

        PcbComponent mfr = Assert.Single(library.Components.Cast<PcbComponent>(), c => c.Regions.Cast<PcbRegion>().Any(r => r.CustomShapeOf is not null));
        Assert.Equal(["1", "2", "3", "4"], mfr.Pads.Select(p => p.Designator).Order());
        foreach (PcbPad pad in mfr.Pads.Cast<PcbPad>())
        {
            // Altium keeps a custom pad as a 1 × 1 mil round pad at its anchor.
            Assert.Equal(0.0254, Math.Round(pad.SizeTop.X.ToMm(), 4));
            PcbRegion shape = Assert.Single(mfr.GetCustomPadShapes(pad));
            Assert.Equal(pad.Layer, shape.Layer);
        }

        PcbPad pin1 = mfr.Pads.Cast<PcbPad>().Single(p => p.Designator == "1");
        Vec2[] outline = [.. mfr.GetCustomPadShapes(pin1)[0].Outline.Select(p => new Vec2(Math.Round(p.X.ToMm(), 4), Math.Round(p.Y.ToMm(), 4)))];
        Assert.Equal([new(-0.53, 0.09), new(-0.09, 0.09), new(-0.09, 0.53), new(-0.32, 0.53), new(-0.32, 0.32), new(-0.53, 0.32)], outline);

        // The IPC levels keep ordinary rectangular lands.
        Assert.All(library.Components.Cast<PcbComponent>().Where(c => c != mfr), c => Assert.DoesNotContain(c.Regions.Cast<PcbRegion>(), r => r.CustomShapeOf is not null));
    }

    [Theory]
    [InlineData("""{ "outline": null }""", "pads[0].outline")]
    [InlineData("""{ "shape": "rect", "width": 0.44, "height": 0.23 }""", "pads[0].outline")]
    [InlineData("""{ "outline": [[0.1, 0.1], [0.3, 0.1], [0.3, 0.3]] }""", "pads[0].outline")]
    [InlineData("""{ "outline": [[-0.2, -0.2], [0.2, 0.2], [0.2, -0.2], [-0.2, 0.2]] }""", "pads[0].outline")]
    [InlineData("""{ "outline": [[-0.2, -0.2], [0.2, -0.2, 0], [0, 0.2]] }""", "pads[0].outline[1]")]
    [InlineData("""{ "width": 0.44, "height": 0.44 }""", "pads[0].width")]
    [InlineData("""{ "drill": 0.2 }""", "pads[0].drill")]
    public async Task A_bad_polygon_pad_is_refused_at_its_path(string change, string path)
    {
        JsonObject definition = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example(Example)))!.AsObject();
        var pad = (JsonObject)definition["landPatterns"]!["manufacturer"]!["pads"]![0]!;
        foreach ((string key, JsonNode? value) in JsonNode.Parse(change)!.AsObject())
        {
            pad[key] = value?.DeepClone();
        }

        GenerationResult result = await GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == $"landPatterns.manufacturer.{path}");
    }

    [Fact]
    public async Task Polygon_is_not_a_shape_for_a_whole_pattern()
    {
        JsonObject definition = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example(Example)))!.AsObject();
        definition["landPatterns"]!["manufacturer"]!["shape"] = "polygon";
        GenerationResult result = await GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.shape");
        Assert.Throws<JsonException>(() => StyleProfile.Parse("""{ "footprint": { "padShape": "polygon" } }"""));
    }

    private static void AssertRect(Rect2 expected, Rect2 actual)
    {
        Assert.Equal(expected.Min.X, actual.Min.X, 9);
        Assert.Equal(expected.Min.Y, actual.Min.Y, 9);
        Assert.Equal(expected.Max.X, actual.Max.X, 9);
        Assert.Equal(expected.Max.Y, actual.Max.Y, 9);
    }
}
