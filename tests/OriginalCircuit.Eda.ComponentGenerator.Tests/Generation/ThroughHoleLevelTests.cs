using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// The built-in through-hole density levels (request 20261222-0330): the PCB-3D.com PTH
/// tutorial's Levels C, B and A as least, nominal and most. Its worked example, a 0.55 mm lead,
/// gives holes 0.70 / 0.75 / 0.80 and pads 1.20 / 1.35 / 1.50.
/// </summary>
public class ThroughHoleLevelTests
{
    private static async Task<(GenerationResult Result, List<PcbComponent> Components)> GenerateAsync(bool withMaker)
    {
        JsonObject node = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("wurth-wcap-atg5-860020672005.json")))!.AsObject();
        if (!withMaker)
        {
            node.Remove("landPatterns");
        }

        node["package"]!["dims"]!["b"] = new JsonObject { ["min"] = 0.5, ["max"] = 0.55 };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(node.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, [.. library.Components.Cast<PcbComponent>()]);
    }

    [Theory]
    [InlineData("-L", 0.70, 1.20)]
    [InlineData("-N", 0.75, 1.35)]
    [InlineData("-M", 0.80, 1.50)]
    public async Task The_levels_size_the_page_s_worked_example(string suffix, double drill, double pad)
    {
        (GenerationResult result, List<PcbComponent> components) = await GenerateAsync(withMaker: false);
        Assert.Equal(3, components.Count);
        PcbComponent level = Assert.Single(components, c => c.Name.EndsWith(suffix, StringComparison.Ordinal));
        Assert.All(level.Pads.Cast<PcbPad>(), p => Assert.Equal(drill, p.HoleSize.ToMm(), 3));
        Assert.All(level.Pads.Cast<PcbPad>(), p => Assert.Equal(pad, p.SizeTop.X.ToMm(), 3));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("PCB-3D.com PTH hole and pad tutorial", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_maker_s_pattern_sits_beside_the_levels()
    {
        (_, List<PcbComponent> components) = await GenerateAsync(withMaker: true);
        Assert.Equal(4, components.Count);
        Assert.Single(components, c => !c.Name.EndsWith("-L", StringComparison.Ordinal) && !c.Name.EndsWith("-N", StringComparison.Ordinal) && !c.Name.EndsWith("-M", StringComparison.Ordinal));
    }

    [Fact]
    public void The_built_in_table_is_the_owner_s_source()
    {
        List<ThroughHoleLevel> levels = new StyleProfile().Footprint.ThroughHoleLevels!;
        Assert.Equal([0.15, 0.20, 0.25], levels.Select(l => l.HoleAllowance));
        Assert.Equal([0.25, 0.30, 0.35], levels.Select(l => l.AnnularRing));
        Assert.Equal([0.10, 0.25, 0.50], levels.Select(l => l.Courtyard));
        Assert.All(levels, l => Assert.Equal(0.05, l.MinAnnularRing));
    }
}
