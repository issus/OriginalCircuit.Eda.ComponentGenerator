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
