using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// Ceramic dual flatpacks (request 20261221-2000 item 2, STEP 489a33c): TI's CFP-14 W, its lands
/// for the leads formed as E and L give them, its body formed or straight as shipped.
/// </summary>
public class CfpTests
{
    private static JsonObject W14(string leads, bool withStraight)
    {
        var dims = (JsonObject)JsonNode.Parse("""
            {
              "D": { "min": 8.51, "max": 9.91 }, "E1": { "min": 5.97, "max": 6.60 }, "E": { "min": 9.2, "max": 9.8 },
              "A": { "min": 1.14, "max": 2.03 }, "e": 1.27, "b": { "min": 0.38, "max": 0.48 }, "c": { "min": 0.10, "max": 0.20 },
              "L": { "min": 0.6, "max": 1.0 }
            }
            """)!;
        if (withStraight)
        {
            dims["Es"] = new JsonObject { ["min"] = 18.67, ["max"] = 24.88 };
            dims["Ae"] = new JsonObject { ["min"] = 0.66, ["max"] = 1.14 };
        }

        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "SNJ54HC00W" },
            ["package"] = new JsonObject
            {
                ["family"] = "cfp", ["name"] = "CFP-14", ["code"] = "W0014A", ["dims"] = dims,
                ["params"] = new JsonObject { ["pinsPerSide"] = 7, ["leads"] = leads },
            },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
    }

    [Fact]
    public async Task Formed_leads_sit_on_gull_wing_lands()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(W14("formed", withStraight: false).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent n = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("-N", StringComparison.Ordinal));
        Assert.Equal(14, n.Pads.Count);
        Assert.Single(n.ComponentBodies);
        Assert.Contains("CFP", n.Description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Straight_leads_draw_the_part_as_shipped()
    {
        GenerationResult formed = await new ComponentGenerator().GenerateAsync(W14("formed", withStraight: false).ToJsonString());
        GenerationResult straight = await new ComponentGenerator().GenerateAsync(W14("straight", withStraight: true).ToJsonString());
        Assert.True(straight.Success, string.Join("\n", straight.Issues));
        Assert.DoesNotContain(straight.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains(straight.Issues, i => i.Severity == IssueSeverity.Info && i.Path == "package.params.leads");
        Assert.NotEqual(formed.File(GeneratedFileKind.Step)!.Content, straight.File(GeneratedFileKind.Step)!.Content);
    }

    [Theory]
    [InlineData("straight", false, "package.dims.Es")]
    [InlineData("formed", true, "package.dims.Es")]
    public async Task The_straight_leads_go_with_their_dimensions(string leads, bool withStraight, string path)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(W14(leads, withStraight).ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
