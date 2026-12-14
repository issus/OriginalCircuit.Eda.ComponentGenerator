using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Lead-less chip diodes (request 20261214-1500): chip-led's lands and K/A marking, described as a
/// chip diode, named DIOC, with no lens.
/// </summary>
public class ChipDiodeFamilyTests
{
    /// <summary>KYOCERA AVX SD0805S040S0R5: an 0805 chip Schottky, 2.0 × 1.25 × 1.0, castellated wrap-round terminations.</summary>
    private static JsonObject Sd0805(Action<JsonObject>? edit = null)
    {
        var package = (JsonObject)JsonNode.Parse("""
            {
              "family": "chip-diode",
              "dims": {
                "L": { "nom": 2.0, "tol": 0.2 }, "W": { "nom": 1.25, "tol": 0.2 }, "A": { "max": 1.0 },
                "T": { "nom": 0.5, "tol": 0.1 }, "d": 0.3
              }
            }
            """)!;
        edit?.Invoke(package);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "KYOCERA AVX", ["partNumber"] = "SD0805S040S0R5" },
            ["package"] = package,
            ["orientation"] = new JsonObject { ["pin1"] = "left" },
        };
    }

    private static async Task<(GenerationResult Result, List<PcbComponent> Footprints)> GenerateAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, [.. library.Components.Cast<PcbComponent>()]);
    }

    [Fact]
    public async Task A_chip_diode_is_described_and_named_as_one_with_chip_lands_and_K_A_pads()
    {
        (GenerationResult result, List<PcbComponent> footprints) = await GenerateAsync(Sd0805());
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(3, footprints.Count);
        Assert.All(footprints, f => Assert.StartsWith("DIOC2012X100", f.Name, StringComparison.Ordinal));
        Assert.All(footprints, f => Assert.StartsWith("Chip diode, ", f.Description, StringComparison.Ordinal));
        PcbComponent n = footprints.Single(f => f.Name.EndsWith("-N", StringComparison.Ordinal));
        Assert.True(((PcbPad)n.Pads.Single(p => p.Designator == "K")).Location.X.ToMm() < 0);
        Assert.True(((PcbPad)n.Pads.Single(p => p.Designator == "A")).Location.X.ToMm() > 0);
        Assert.Single(n.ComponentBodies);
        Assert.Contains("Table 3-5", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("params", "fill", "\"phosphor\"")]
    [InlineData("params", "mounting", "\"reverse\"")]
    [InlineData("dims", "L1", "1.0")]
    public async Task Lens_and_mounting_inputs_are_refused(string section, string key, string value)
    {
        JsonObject definition = Sd0805(p =>
        {
            p[section] ??= new JsonObject();
            p[section]![key] = JsonNode.Parse(value);
        });
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == $"package.{section}.{key}");
    }

    [Fact]
    public async Task Emitters_are_refused()
    {
        JsonObject definition = Sd0805(p => p["emitters"] = new JsonArray("red"));
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.emitters");
    }
}
