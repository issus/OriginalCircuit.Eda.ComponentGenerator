using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// A through-hole manufacturer land pattern that gives only the maker's hole (request
/// 20261219-1130: Omron's DIP4 drawing gives a 0.8 mm hole and no pad): its pads are the hole plus
/// the profile's annular ring, pin 1 square, as the house rule draws them.
/// </summary>
public class MakerHoleTests
{
    private static async Task<(GenerationResult Result, PcbComponent Footprint)> Generate(JsonObject manufacturer)
    {
        JsonNode d = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("pdip-8-ms-001.json")))!;
        d["landPatterns"] = new JsonObject { ["manufacturer"] = manufacturer };
        GenerationResult result = await new ComponentGenerator(HouseRule.Profile()).GenerateAsync(d.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, library.Components.Cast<PcbComponent>().Single());
    }

    private static double Mm(OriginalCircuit.Eda.Primitives.Coord c) => Math.Round(c.ToMm(), 4);

    [Fact]
    public async Task The_maker_s_hole_takes_the_house_ring()
    {
        (GenerationResult result, PcbComponent footprint) = await Generate(new JsonObject { ["source"] = "Omron DIP4", ["drill"] = 0.8 });
        var pads = footprint.Pads.Cast<PcbPad>().ToList();
        Assert.Equal(8, pads.Count);
        Assert.All(pads, p => Assert.Equal(0.8, Mm(p.HoleSize)));

        // The house rule's 0.35 mm ring each side, on its 0.05 grid: 1.5 mm pads, pin 1 square.
        Assert.All(pads, p => Assert.Equal((1.5, 1.5), (Mm(p.SizeTop.X), Mm(p.SizeTop.Y))));
        Assert.Equal(PadShape.Rectangular, pads.Single(p => p.Designator == "1").ShapeTop);
        Assert.Equal(PadShape.Round, pads.Single(p => p.Designator == "2").ShapeTop);
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("Manufacturer land pattern (Omron DIP4), pads from the house annular ring (profile): the maker's 0.8 mm holes", report, StringComparison.Ordinal);
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public async Task A_hole_smaller_than_the_lead_is_warned_about_and_a_given_shape_is_kept()
    {
        (GenerationResult result, PcbComponent footprint) = await Generate(new JsonObject { ["drill"] = 0.5, ["shape"] = "rect" });
        Assert.All(footprint.Pads.Cast<PcbPad>(), p => Assert.Equal(PadShape.Rectangular, p.ShapeTop));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Path == "landPatterns.manufacturer.drill");
    }
}
