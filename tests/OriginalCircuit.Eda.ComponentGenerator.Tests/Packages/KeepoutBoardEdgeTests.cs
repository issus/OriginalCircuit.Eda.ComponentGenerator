using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The maker's keep-out areas, as Altium keep-out regions, and the board edge across a connector
/// that overhangs it (request 20261222-0846 item 2).
/// </summary>
public class KeepoutBoardEdgeTests
{
    private static JsonObject Definition(JsonNode? keepouts, JsonNode? edge) => new()
    {
        ["schemaVersion"] = "1.0",
        ["outputs"] = new JsonArray("pcblib"),
        ["part"] = new JsonObject { ["manufacturer"] = "Acme", ["partNumber"] = "EDGE-4" },
        ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        ["package"] = new JsonObject
        {
            ["family"] = "custom",
            ["name"] = "EDGE-4",
            ["dims"] = new JsonObject { ["D"] = 2.8, ["E"] = 3.2, ["A"] = 1.9 },
            ["keepouts"] = keepouts,
            ["boardEdge"] = edge,
        },
        ["landPatterns"] = new JsonObject
        {
            ["manufacturer"] = new JsonObject
            {
                ["pads"] = new JsonArray(
                    new JsonObject { ["number"] = "1", ["x"] = -2.6, ["y"] = -0.725, ["width"] = 1.4, ["height"] = 0.8 },
                    new JsonObject { ["number"] = "2", ["x"] = 2.6, ["y"] = -0.725, ["width"] = 1.4, ["height"] = 0.8 },
                    new JsonObject { ["number"] = "3", ["x"] = 2.6, ["y"] = 0.725, ["width"] = 1.4, ["height"] = 0.8 },
                    new JsonObject { ["number"] = "4", ["x"] = -2.6, ["y"] = 0.725, ["width"] = 1.4, ["height"] = 0.8 }),
            },
        },
    };

    private static double Mm(Coord c) => Math.Round(c.ToMm(), 4);

    private static async Task<PcbComponent> Generate(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return Assert.Single(library.Components.Cast<PcbComponent>());
    }

    [Fact]
    public async Task Keepouts_are_keep_out_regions_on_every_layer()
    {
        var keepouts = new JsonArray(
            new JsonObject { ["width"] = 1.0, ["height"] = 0.6 },
            new JsonObject { ["x"] = 0, ["y"] = 1.0, ["outline"] = new JsonArray(new JsonArray(-0.5, 0), new JsonArray(0.5, 0), new JsonArray(0, 0.4)) });
        PcbComponent fp = await Generate(Definition(keepouts, null));
        List<PcbRegion> regions = [.. fp.Regions.Cast<PcbRegion>().Where(r => r.IsKeepout)];
        Assert.Equal(2, regions.Count);
        Assert.All(regions, r =>
        {
            Assert.Equal(56, r.Layer);
            Assert.Equal(31, r.KeepoutRestrictions);
            Assert.NotEqual(true, r.IsBoardCutout);
        });
        Assert.Equal(-0.5, regions[0].Outline.Min(v => Mm(v.X)), 3);
        Assert.Equal(0.3, regions[0].Outline.Max(v => Mm(v.Y)), 3);
        Assert.Equal(3, regions[1].Outline.Count);
        Assert.Equal(1.4, regions[1].Outline.Max(v => Mm(v.Y)), 3);
    }

    /// <summary>
    /// What an area bars (request 20261224-0558: Samtec SS4, vias only): the bits KiCad's importer
    /// (altium_parser_pcb.h) and altium_monkey both read them by.
    /// </summary>
    [Theory]
    [InlineData("""["vias"]""", 1, "vias only")]
    [InlineData("""["tracks"]""", 2, "tracks only")]
    [InlineData("""["copper"]""", 4, "copper only")]
    [InlineData("""["smd-pads"]""", 8, "surface-mount pads only")]
    [InlineData("""["through-hole-pads"]""", 16, "through-hole pads only")]
    [InlineData("""["copper", "vias", "vias"]""", 5, "vias and copper")]
    [InlineData("""["vias", "tracks", "copper", "smd-pads", "through-hole-pads"]""", 31, "vias, tracks, copper, surface-mount pads and through-hole pads")]
    [InlineData("null", 31, "vias, tracks, copper, surface-mount pads and through-hole pads")]
    public async Task A_keepout_bars_what_it_names(string bars, int restrictions, string text)
    {
        // It reaches the pads' inner edges (x 1.9), as SS4's area reaches its lands: no matter.
        JsonObject definition = Definition(new JsonArray(new JsonObject { ["width"] = 3.8, ["height"] = 2.4, ["bars"] = JsonNode.Parse(bars) }), null);
        PcbRegion area = Assert.Single((await Generate(definition)).Regions.Cast<PcbRegion>(), r => r.IsKeepout);
        Assert.Equal((56, restrictions), (area.Layer, area.KeepoutRestrictions));

        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);
        Assert.Contains($"keep-out package.keepouts[0]: keeps out {text}\n", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    /// <summary>
    /// An area on one copper layer (request 20261224-0740: a SIM socket's contacts come close to the
    /// board, planes may run under them): the region on that layer, still flagged keep-out, as an
    /// ESP32-C3-MINI-1 footprint drawn in Altium has it (V7_LAYER TOP).
    /// </summary>
    [Theory]
    [InlineData("top", 1, "TOP", ", on the top copper layer only")]
    [InlineData("bottom", 32, "BOTTOM", ", on the bottom copper layer only")]
    [InlineData(null, 56, "KEEPOUT", "")]
    public async Task A_keepout_may_be_on_one_copper_layer(string? layer, int id, string name, string text)
    {
        JsonObject definition = Definition(new JsonArray(new JsonObject { ["width"] = 1.3, ["height"] = 1.2, ["bars"] = new JsonArray("tracks", "copper", "vias"), ["layer"] = layer }), null);
        PcbRegion area = Assert.Single((await Generate(definition)).Regions.Cast<PcbRegion>(), r => r.IsKeepout);
        Assert.Equal((id, name, 7), (area.Layer, area.V7LayerName, area.KeepoutRestrictions));

        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains($"keep-out package.keepouts[0]: keeps out vias, tracks and copper{text}\n", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    /// <summary>One on a copper layer is hatched in that layer's colour, never filled like copper, whatever it bars.</summary>
    [Fact]
    public async Task The_picture_hatches_a_one_layer_keepout_in_its_layer_s_colour()
    {
        static async Task<List<string?>> HatchAsync(string? layer)
        {
            GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(new JsonArray(new JsonObject { ["width"] = 2.0, ["height"] = 2.0, ["layer"] = layer }), null).ToJsonString());
            var image = Assert.Single(await Preview.PreviewRenderer.RenderAsync(result.Files, new Preview.PreviewOptions { Model = false }));
            using var stream = new MemoryStream(image.Content);
            return [.. System.Xml.Linq.XDocument.Load(stream).Descendants().Where(e => e.Name.LocalName == "line" && (string?)e.Attribute("stroke-width") == "1").Select(e => (string?)e.Attribute("stroke")).Distinct()];
        }

        Assert.Empty(await HatchAsync(null));
        Assert.Equal("rgb(255,0,0)", Assert.Single(await HatchAsync("top")));
        Assert.Equal("rgb(0,0,255)", Assert.Single(await HatchAsync("bottom")));
    }

    [Fact]
    public async Task A_keepout_that_bars_nothing_or_something_unknown_is_refused()
    {
        async Task<IReadOnlyList<Issue>> IssuesAsync(string bars)
        {
            GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(new JsonArray(new JsonObject { ["width"] = 1, ["height"] = 1, ["bars"] = JsonNode.Parse(bars) }), null).ToJsonString());
            Assert.False(result.Success);
            return result.Issues;
        }

        Assert.Contains(await IssuesAsync("[]"), i => i.Path == "package.keepouts[0].bars");
        Assert.Contains(await IssuesAsync("""["components"]"""), i => i.Path.StartsWith("package.keepouts[0].bars", StringComparison.Ordinal));
        Assert.Contains(await IssuesAsync("[null]"), i => i.Path.StartsWith("package.keepouts[0].bars", StringComparison.Ordinal));

        GenerationResult unknown = await new ComponentGenerator().GenerateAsync(Definition(new JsonArray(new JsonObject { ["width"] = 1, ["height"] = 1, ["layer"] = "inner" }), null).ToJsonString());
        Assert.Contains(unknown.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.keepouts[0].layer");
    }

    /// <summary>A full keep-out is filled in the picture; one that bars only some objects is hatched, not filled.</summary>
    [Fact]
    public async Task The_picture_hatches_a_partial_keepout()
    {
        static async Task<(int Filled, int Hatch)> PictureAsync(string bars)
        {
            var area = new JsonObject { ["width"] = 3.4, ["height"] = 2.4, ["bars"] = JsonNode.Parse(bars) };
            GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(new JsonArray(area), null).ToJsonString());
            var image = Assert.Single(await Preview.PreviewRenderer.RenderAsync(result.Files, new Preview.PreviewOptions { Model = false }));
            Assert.False(image.Bottom);
            using var stream = new MemoryStream(image.Content);
            List<System.Xml.Linq.XElement> drawn = [.. System.Xml.Linq.XDocument.Load(stream).Descendants()];
            return (drawn.Count(e => e.Name.LocalName == "polygon" && (string?)e.Attribute("fill") == "rgb(255,0,255)"), drawn.Count(e => e.Name.LocalName == "line" && (string?)e.Attribute("stroke-width") == "1"));
        }

        Assert.Equal((1, 0), await PictureAsync("null"));
        (int filled, int hatch) = await PictureAsync("""["vias"]""");
        Assert.Equal(0, filled);
        Assert.True(hatch > 5, $"{hatch} hatch lines");
    }

    [Fact]
    public async Task The_board_edge_is_drawn_whole_on_assembly_and_clear_of_the_pads_on_silkscreen()
    {
        PcbComponent fp = await Generate(Definition(null, new JsonObject { ["y"] = -0.725 }));
        List<PcbTrack> along = [.. fp.Tracks.Cast<PcbTrack>().Where(t => Math.Abs(Mm(t.Start.Y) + 0.725) < 1e-3 && Math.Abs(Mm(t.End.Y) + 0.725) < 1e-3)];
        List<PcbTrack> silk = [.. along.Where(t => t.Layer == 33)];
        Assert.NotEmpty(silk);

        // The silkscreen keeps clear of pads 1 and 2 (x 1.9 to 3.3 either side): its only piece runs between them.
        Assert.All(silk, t => Assert.True(Math.Max(Math.Abs(Mm(t.Start.X)), Math.Abs(Mm(t.End.X))) < 1.9, $"{Mm(t.Start.X)} to {Mm(t.End.X)}"));

        // The assembly line runs right across the part, past the pads.
        PcbTrack assembly = Assert.Single(along, t => t.Layer != 33);
        Assert.True(Math.Min(Mm(assembly.Start.X), Mm(assembly.End.X)) <= -3.3 && Math.Max(Mm(assembly.Start.X), Mm(assembly.End.X)) >= 3.3);
    }

    [Fact]
    public async Task A_malformed_edge_or_keepout_is_refused_with_its_path()
    {
        GenerationResult both = await new ComponentGenerator().GenerateAsync(Definition(null, new JsonObject { ["x"] = 1, ["y"] = 1 }).ToJsonString());
        Assert.Contains(both.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.boardEdge");

        GenerationResult empty = await new ComponentGenerator().GenerateAsync(Definition(new JsonArray(new JsonObject { ["x"] = 1 }), null).ToJsonString());
        Assert.Contains(empty.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.keepouts[0]");
    }
}
