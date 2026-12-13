using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>A custom part takes package.boardHole, as a reverse-mount chip LED does (request 20261214-0300).</summary>
public class CustomBoardHoleTests
{
    /// <summary>
    /// SunLED XZMDKCBDDG45S-9 (XDSB4904 V12-Z p.4): a reverse-mount PLCC-4 over a 3.2 mm round hole.
    /// The 1.4 × 0.8 pads run from x 1.9 to 3.3 (the 5.2 is to the lead tips within them), so their
    /// centres are at ±2.6, 0.3 clear of the hole.
    /// </summary>
    private static JsonObject Definition(JsonObject? hole) => new()
    {
        ["schemaVersion"] = "1.0",
        ["outputs"] = new JsonArray("pcblib"),
        ["part"] = new JsonObject { ["manufacturer"] = "SunLED", ["partNumber"] = "XZMDKCBDDG45S-9" },
        ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        ["package"] = new JsonObject
        {
            ["family"] = "custom",
            ["name"] = "XZMDKCBDDG45S-9",
            ["dims"] = new JsonObject { ["D"] = 2.8, ["E"] = 3.2, ["A"] = 1.9 },
            ["boardHole"] = hole,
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

    [Fact]
    public async Task A_custom_part_cuts_its_round_board_hole()
    {
        var hole = new JsonObject { ["shape"] = "round", ["width"] = 3.2, ["height"] = 3.2 };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(hole).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent fp = Assert.Single(library.Components.Cast<PcbComponent>());
        var cutout = fp.Regions.Cast<PcbRegion>().Single(r => r.IsBoardCutout == true);
        Assert.True(cutout.BoardRegionKeepout);
        Assert.Equal(-1.6, cutout.Outline.Min(v => Mm(v.X)), 3);
        Assert.Equal(1.6, cutout.Outline.Max(v => Mm(v.Y)), 3);
    }

    [Fact]
    public async Task An_offset_rectangular_hole_is_placed_where_the_drawing_puts_it()
    {
        var hole = new JsonObject { ["width"] = 2.0, ["height"] = 1.0, ["x"] = 0.5, ["y"] = -0.2 };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(hole).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        var cutout = library.Components.Cast<PcbComponent>().Single().Regions.Cast<PcbRegion>().Single(r => r.IsBoardCutout == true);
        Assert.Equal(-0.5, cutout.Outline.Min(v => Mm(v.X)), 3);
        Assert.Equal(1.5, cutout.Outline.Max(v => Mm(v.X)), 3);
        Assert.Equal(-0.7, cutout.Outline.Min(v => Mm(v.Y)), 3);
        Assert.Equal(0.3, cutout.Outline.Max(v => Mm(v.Y)), 3);
    }

    [Fact]
    public async Task A_malformed_hole_is_refused_with_its_path()
    {
        var hole = new JsonObject { ["width"] = 0, ["height"] = 1 };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(hole).ToJsonString());
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.boardHole");
    }
}
