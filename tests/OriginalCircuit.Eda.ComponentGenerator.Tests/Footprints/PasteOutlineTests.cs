using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Paste apertures with an outline of their own (request 20261224-0544): Samtec QSH-XXX-01-X-D-RT1's
/// paste-in-hole stencil (footprint print rev M, sheet 2, detail B), four quarters of a ring 3.18 mm
/// inside and 6.35 mm outside with 0.64 mm gaps, round a 3.96 mm plated hole in a 4.24 mm pad.
/// </summary>
public class PasteOutlineTests
{
    private const double Inner = 3.18 / 2, Outer = 6.35 / 2, HalfGap = 0.64 / 2, PostX = 28.68 / 2, Pad = 4.24;
    private const int Steps = 24;

    /// <summary>One quarter of the ring, turned by quarter turns: 50 corners, the arcs as 24 chords each.</summary>
    private static JsonArray Quarter(int turns)
    {
        static IEnumerable<Vec2> Arc(double r, bool back)
        {
            double from = Math.Asin(HalfGap / r), to = (Math.PI / 2) - from;
            return Enumerable.Range(0, Steps + 1).Select(k => back ? Steps - k : k)
                .Select(k => from + ((to - from) * k / Steps)).Select(a => new Vec2(r * Math.Cos(a), r * Math.Sin(a)));
        }

        return new JsonArray([.. Arc(Outer, false).Concat(Arc(Inner, true)).Select(Rotation.FromDegrees(90 * turns).Apply)
            .Select(v => (JsonNode)new JsonArray(Math.Round(v.X, 4), Math.Round(v.Y, 4)))]);
    }

    private static JsonObject Connector(Action<JsonObject>? change = null)
    {
        JsonObject maker = new()
        {
            ["pads"] = new JsonArray(
                new JsonObject { ["number"] = "1", ["x"] = 0, ["y"] = 2.865, ["width"] = 0.305, ["height"] = 2.27 },
                new JsonObject { ["number"] = "MP", ["x"] = PostX, ["y"] = 0, ["width"] = Pad, ["height"] = Pad, ["shape"] = "circle", ["drill"] = 3.96 }),
            ["pasteApertures"] = new JsonArray([.. Enumerable.Range(0, 4).Select(q => new JsonObject { ["x"] = PostX, ["y"] = 0, ["outline"] = Quarter(q) })]),
        };
        change?.Invoke(maker);
        return new JsonObject
        {
            ["part"] = new JsonObject { ["manufacturer"] = "Samtec", ["partNumber"] = "QSH-030-01-L-D-RT1" },
            ["outputs"] = new JsonArray("pcblib"),
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
            ["package"] = new JsonObject { ["family"] = "custom", ["name"] = "QSH", ["dims"] = new JsonObject { ["D"] = 20, ["E"] = 7, ["A"] = 4 } },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = maker },
        };
    }

    private static async Task<(GenerationResult Result, List<List<Vec2>> Paste)> GenerateAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        var fp = (PcbComponent)Assert.Single(library.Components);
        return (result, [.. fp.Regions.Cast<PcbRegion>().Where(r => r.Layer == PcbLibWriter.TopPaste).Select(r => r.Outline.Select(p => new Vec2(p.X.ToMm(), p.Y.ToMm())).ToList())]);
    }

    [Fact]
    public async Task The_four_quarters_of_the_ring_are_paste_regions_round_the_hole()
    {
        (GenerationResult result, List<List<Vec2>> paste) = await GenerateAsync(Connector());
        Assert.Equal(4, paste.Count);
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);

        var post = new Vec2(PostX, 0);
        foreach (List<Vec2> quarter in paste)
        {
            Assert.Equal(2 * (Steps + 1), quarter.Count);
            double[] radii = [.. quarter.Select(v => (v - post).Length)];
            Assert.Equal((Outer, Inner), (Math.Round(radii.Max(), 3), Math.Round(radii.Min(), 3)));
            Assert.All(quarter, v => Assert.True(Math.Min(Math.Abs(v.X - PostX), Math.Abs(v.Y)) > HalfGap - 1e-3, $"{v} is in the gap"));

            // The ring's quarter less its half gaps: ∫ from r to R of (π/2 − 2·asin(g/ρ))·ρ dρ, the chords a little inside the arcs.
            static double Half(double r) => (r * r * Math.Asin(HalfGap / r)) + (HalfGap * Math.Sqrt((r * r) - (HalfGap * HalfGap)));
            double area = (Math.PI / 4 * ((Outer * Outer) - (Inner * Inner))) - (Half(Outer) - Half(Inner));
            Assert.InRange(Math.Abs(Polygon2.SignedArea(quarter)), area * 0.998, area * 1.001);
        }

        // One in each quadrant of the post, reaching past the 4.24 mm pad.
        Assert.Equal(4, paste.Select(q => (q[0].X > PostX, q[Steps].Y > 0, q[0].Y > 0)).Distinct().Count());
        Assert.All(paste, q => Assert.True(q.Max(v => (v - post).Length) > Pad / 2));
    }

    [Fact]
    public async Task An_outline_moves_and_turns_with_the_land_pattern()
    {
        JsonObject Triangle(double dx, double rotation) => Connector(m =>
        {
            m["pasteApertures"] = new JsonArray(new JsonObject { ["x"] = 1, ["y"] = 2, ["outline"] = new JsonArray(new JsonArray(1, 0), new JsonArray(2, 0), new JsonArray(1, 3)) });
            (m["offsetX"], m["rotation"]) = (dx, rotation);
        });

        // Its x and y are outside it here: they are only where it is measured from.
        static List<(double, double)> At(List<List<Vec2>> paste) => [.. Assert.Single(paste).Select(v => (Math.Round(v.X, 4), Math.Round(v.Y, 4)))];
        Assert.Equal([(2, 2), (3, 2), (2, 5)], At((await GenerateAsync(Triangle(0, 0))).Paste));
        Assert.Equal([(2.5, 2), (3.5, 2), (2.5, 5)], At((await GenerateAsync(Triangle(0.5, 0))).Paste));
        Assert.Equal([(-2, 2), (-2, 3), (-5, 2)], At((await GenerateAsync(Triangle(0, 90))).Paste));
    }

    [Theory]
    [InlineData("""{ "outline": [[0, 0], [1, 0], [0, 1]], "width": 1 }""", "width")]
    [InlineData("""{ "outline": [[0, 0], [1, 0], [0, 1]], "height": 1 }""", "height")]
    [InlineData("""{ "outline": [[0, 0], [1, 0], [0, 1]], "cornerRatio": 0.2 }""", "cornerRatio")]
    [InlineData("""{ "outline": [[0, 0], [1, 0]] }""", "outline")]
    [InlineData("""{ "outline": [] }""", "outline")]
    [InlineData("""{ "outline": [[0, 0], [1, 1], [1, 0], [0, 1]] }""", "outline")]
    [InlineData("""{ "outline": [[0, 0], [1, 0], [2, 0]] }""", "outline")]
    [InlineData("""{ "outline": [[0, 0], [1, 0, 3], [0, 1]] }""", "outline[1]")]
    [InlineData("""{ "outline": [[0, 0], null, [0, 1]] }""", "outline[1]")]
    [InlineData("""{ }""", "width")]
    public async Task Bad_outlines_are_refused_at_their_path(string aperture, string path)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Connector(m => m["pasteApertures"] = new JsonArray(JsonNode.Parse(aperture))).ToJsonString());
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == $"landPatterns.manufacturer.pasteApertures[0].{path}");
    }

    [Fact]
    public async Task Too_many_corners_are_refused_for_one_aperture_and_over_all()
    {
        static JsonArray Round(int corners) => new([.. Enumerable.Range(0, corners).Select(k => 2 * Math.PI * k / corners).Select(a => (JsonNode)new JsonArray(Math.Cos(a), Math.Sin(a)))]);
        async Task<GenerationResult> WithAsync(int count, int corners) => await new ComponentGenerator().GenerateAsync(Connector(m =>
            m["pasteApertures"] = new JsonArray([.. Enumerable.Range(0, count).Select(_ => new JsonObject { ["outline"] = Round(corners) })])).ToJsonString());

        Assert.True((await WithAsync(16, 256)).Success);
        Assert.Contains((await WithAsync(1, 257)).Issues, i => i.Path == "landPatterns.manufacturer.pasteApertures[0].outline");
        Assert.Contains((await WithAsync(17, 256)).Issues, i => i.Path == "landPatterns.manufacturer.pasteApertures");
    }

    [Fact]
    public async Task The_picture_shows_the_aperture()
    {
        (GenerationResult with, _) = await GenerateAsync(Connector());
        (GenerationResult without, _) = await GenerateAsync(Connector(m => m.Remove("pasteApertures")));
        static async Task<int> ShapesAsync(GenerationResult r) =>
            System.Text.Encoding.UTF8.GetString(Assert.Single(await PreviewRenderer.RenderAsync(r.Files, new PreviewOptions { Model = false })).Content).Split("<polygon").Length;
        Assert.Equal(await ShapesAsync(without) + 4, await ShapesAsync(with));
    }
}
