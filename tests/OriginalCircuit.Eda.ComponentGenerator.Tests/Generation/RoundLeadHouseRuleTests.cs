using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// Radial and axial parts with no manufacturer land pattern fall back on the profile's through-hole
/// rule, as dip does: a round lead's hole is its largest diameter plus 0.30, its pad the hole plus a
/// 0.35 ring each side, both rounded up to 0.05.
/// </summary>
public class RoundLeadHouseRuleTests
{
    private static async Task<(GenerationResult Result, List<PcbPad> Pads, string Description)> GenerateAsync(string example, double? leadMin = null, double? leadMax = null, double? pitch = null)
    {
        JsonObject node = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example(example)))!.AsObject();
        node.Remove("landPatterns");
        if (leadMin is double min && leadMax is double max)
        {
            node["package"]!["dims"]!["b"] = new JsonObject { ["min"] = min, ["max"] = max };
        }

        if (pitch is double e)
        {
            node["package"]!["dims"]!["e"] = e;
        }

        GenerationResult result = await new ComponentGenerator(HouseRule.Profile()).GenerateAsync(node.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        PcbComponent component = library.Components.Cast<PcbComponent>().Single();
        return (result, component.Pads.Cast<PcbPad>().ToList(), component.Description ?? "");
    }

    [Theory]
    [InlineData(0.45, 0.5, 0.8, 1.5)]
    [InlineData(0.55, 0.6, 0.9, 1.6)]
    [InlineData(0.75, 0.8, 1.1, 1.8)]
    public async Task A_radial_part_without_a_pattern_takes_holes_from_its_lead_diameter(double leadMin, double leadMax, double drill, double pad)
    {
        (GenerationResult result, List<PcbPad> pads, _) = await GenerateAsync("wurth-wcap-atg5-860020672005.json", leadMin, leadMax);
        Assert.Equal(2, pads.Count);
        Assert.All(pads, p => Assert.Equal(drill, p.HoleSize.ToMm(), 3));
        Assert.All(pads, p => Assert.Equal(pad, p.SizeTop.X.ToMm(), 3));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains($"House through-hole rule (profile; not IPC-7351, which covers surface mount only): {drill} mm holes from the {leadMax} mm round leads", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_axial_part_without_a_pattern_takes_the_rule_too()
    {
        // DO-41: b up to 0.86, so 1.2 mm holes and 1.9 mm pads.
        (_, List<PcbPad> pads, string description) = await GenerateAsync("vishay-1n4007-do-41.json");
        Assert.All(pads, p => Assert.Equal(1.2, p.HoleSize.ToMm(), 3));
        Assert.All(pads, p => Assert.Equal(1.9, p.SizeTop.X.ToMm(), 3));
        Assert.EndsWith(", house through-hole rule from the lead size", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Pads_too_close_for_round_are_narrowed_along_the_pitch()
    {
        // Panasonic ECE-A φ4: 1.5 mm pitch, 0.45 mm leads. 0.75 mm holes and 1.45 mm round pads would
        // be 0.05 mm apart; along the pitch they narrow to 1.5 - 0.2 = 1.3 mm (a 0.275 mm ring).
        (GenerationResult result, List<PcbPad> pads, _) = await GenerateAsync("wurth-wcap-atg5-860020672005.json", 0.4, 0.45, pitch: 1.5);
        Assert.All(pads, p => Assert.Equal(0.75, p.HoleSize.ToMm(), 3));
        Assert.All(pads, p => Assert.Equal(1.3, p.SizeTop.X.ToMm(), 3));
        Assert.All(pads, p => Assert.Equal(1.45, p.SizeTop.Y.ToMm(), 3));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Info && i.Path == "landPatterns.manufacturer" && i.Message.Contains("1.3 x 1.45 mm obrounds", StringComparison.Ordinal));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("1.3 x 1.45 mm obround pads", report, StringComparison.Ordinal);
    }
}
