using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Model;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A TO-220 without the manufacturer's land pattern takes the profile's through-hole rule from its
/// lead section, as a DIP does (request 20261211-0650: ST gives no hole pattern for its TO-220s).
/// ST's dual-gauge 0015988 lead is 0.88 × 0.70 mm at most, 1.12 mm across.
/// </summary>
public class To220HouseRuleTests
{
    private static string Definition()
    {
        var definition = (JsonObject)JsonNode.Parse(File.ReadAllText(TestPaths.Example("st-l7805cv-dg-to220.json")))!;
        definition["outputs"] = new JsonArray("pcblib");
        definition.Remove("landPatterns");
        return definition.ToJsonString();
    }

    [Fact]
    public async Task The_house_rule_sizes_the_holes_from_the_lead_section()
    {
        GenerationResult result = await new ComponentGenerator(HouseRule.Profile()).GenerateAsync(Definition());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity >= Validation.IssueSeverity.Warning);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent footprint = Assert.Single(library.Components.Cast<PcbComponent>());
        List<PcbPad> pads = [.. footprint.Pads.Cast<PcbPad>()];
        Assert.Equal(3, pads.Count);

        // 1.12 + 0.3 → 1.45 hole; 1.45 + 2 × 0.35 → 2.15 pads; pin 1 square.
        foreach (PcbPad pad in pads)
        {
            Assert.Equal(1.45, pad.HoleSize.ToMm(), 3);
            Assert.Equal(2.15, pad.SizeTop.X.ToMm(), 3);
        }

        Assert.NotEqual(OriginalCircuit.Altium.Models.Pcb.PadShape.Round, pads.Single(p => p.Designator == "1").ShapeTop);
        Assert.All(pads.Where(p => p.Designator != "1"), p => Assert.Equal(OriginalCircuit.Altium.Models.Pcb.PadShape.Round, p.ShapeTop));
        Assert.Contains("House through-hole rule", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }
}
