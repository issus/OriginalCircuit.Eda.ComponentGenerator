using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// An unplated creepage slot through the board under a soic (requests 20261221-1830 item 2 and
/// 20261221-2030: LEM GO-SME SOIC8, a 7.54 x 1 mm slot between the rows).
/// </summary>
public class SoicSlotTests
{
    private static string So14(string family, JsonObject? hole)
    {
        var definition = (JsonObject)JsonNode.Parse(File.ReadAllText(TestPaths.Example("nexperia-so14-sot108-1.json")))!;
        definition["package"]!["family"] = family;
        if (hole is not null)
        {
            definition["package"]!["boardHole"] = hole;
        }

        return definition.ToJsonString();
    }

    [Fact]
    public async Task A_slot_between_the_rows_is_cut_in_every_footprint()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(So14("soic", new JsonObject { ["shape"] = "slot", ["width"] = 1.0, ["height"] = 7.54 }));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.All(library.Components.Cast<PcbComponent>(), fp =>
        {
            PcbRegion cutout = Assert.Single(fp.Regions.Cast<PcbRegion>(), r => r.IsBoardCutout == true);
            double w = cutout.Outline.Max(v => v.X.ToMm()) - cutout.Outline.Min(v => v.X.ToMm());
            double h = cutout.Outline.Max(v => v.Y.ToMm()) - cutout.Outline.Min(v => v.Y.ToMm());

            // The example stands pin 1 bottom-left: the slot lies along X.
            Assert.Equal(7.54, Math.Max(w, h), 2);
            Assert.Equal(1.0, Math.Min(w, h), 2);
        });
    }

    [Fact]
    public async Task A_slot_into_the_makers_lands_is_an_error()
    {
        string json = So14("soic", new JsonObject { ["width"] = 6.0, ["height"] = 1.0 });
        var definition = (JsonObject)JsonNode.Parse(json)!;
        definition["landPatterns"] = new JsonObject
        {
            ["manufacturer"] = new JsonObject { ["padLength"] = 1.5, ["padWidth"] = 0.6, ["rowSpacing"] = 5.4 },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.boardHole");
    }

    [Fact]
    public async Task A_cfp_takes_no_board_hole()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(So14("cfp", new JsonObject { ["width"] = 1.0, ["height"] = 1.0 }));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.boardHole");
    }
}
