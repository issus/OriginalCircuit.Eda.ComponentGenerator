using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Gang relief on a manufacturer land (requests 20261219-2130, ADI HMC520ALC4, and 20261221-2030,
/// NXP HVQFN64): one solder mask opening over a row of pads, the pads within it closing their own,
/// so no mask web is left between them.
/// </summary>
public class GangMaskTests
{
    private static async Task<(GenerationResult Result, PcbComponent? Footprint)> Generate(JsonArray openings)
    {
        var definition = (JsonObject)JsonNode.Parse(File.ReadAllText(TestPaths.Example("ti-vson-10-drc0010k.json")))!;
        definition["landPatterns"]!["manufacturer"]!["maskOpenings"] = openings;
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        if (!result.Success)
        {
            return (result, null);
        }

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent maker = library.Components.Cast<PcbComponent>().Single(c => !c.Name.EndsWith("-L", StringComparison.Ordinal) && !c.Name.EndsWith("-N", StringComparison.Ordinal) && !c.Name.EndsWith("-M", StringComparison.Ordinal));
        return (result, maker);
    }

    [Fact]
    public async Task One_opening_over_the_left_row_closes_its_pads_own()
    {
        // The left row: five 0.6 x 0.25 pads at x -1.4, y 1.0 to -1.0.
        (GenerationResult result, PcbComponent? f) = await Generate(new JsonArray(new JsonObject { ["x"] = -1.4, ["y"] = 0, ["width"] = 0.7, ["height"] = 2.35 }));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Dictionary<string, PcbPad> pads = f!.Pads.Cast<PcbPad>().GroupBy(p => p.Designator!).ToDictionary(g => g.Key, g => g.First());
        foreach (string n in new[] { "1", "2", "3", "4", "5" })
        {
            Assert.True(pads[n].SolderMaskExpansion.ToMm() <= -0.29, $"pad {n}'s own opening is closed");
        }

        Assert.True(pads["6"].SolderMaskExpansion.ToMm() > -0.1, "the right row keeps its own openings");
        PcbRegion strip = Assert.Single(f.Regions.Cast<PcbRegion>(), r => r.Layer == PcbLibWriter.TopSolder);
        // The example turns its footprint a quarter turn: the left row lies along the bottom.
        Assert.Equal(-1.75, strip.Outline.Min(v => v.Y.ToMm()), 3);
        Assert.Equal(1.175, strip.Outline.Max(v => v.X.ToMm()), 3);
    }

    [Fact]
    public async Task An_opening_over_no_pad_is_warned_about()
    {
        (GenerationResult result, _) = await Generate(new JsonArray(new JsonObject { ["x"] = 0, ["y"] = 3, ["width"] = 0.5, ["height"] = 0.5 }));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Path == "landPatterns.manufacturer.maskOpenings[0]");
    }

    [Fact]
    public async Task A_zero_size_opening_is_refused()
    {
        (GenerationResult result, _) = await Generate(new JsonArray(new JsonObject { ["x"] = -1.4, ["y"] = 0, ["width"] = 0, ["height"] = 2.35 }));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.maskOpenings[0].width");
    }
}
