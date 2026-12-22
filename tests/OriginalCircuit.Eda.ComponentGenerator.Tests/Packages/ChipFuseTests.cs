using System.Text;
using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Chip fuses on the chip-resistor family (request 20261221-1800): params.kind fuse describes and
/// names the part as a fuse and draws the STEP library's ceramic fuse body; package.description
/// overrides the words any footprint description starts with.
/// </summary>
public class ChipFuseTests
{
    /// <summary>Bel Fuse 0680L (2410): L 6.10 ±0.25, W = H 2.54 ±0.25, end caps 1.50 ±0.15.</summary>
    private static JsonObject Bel2410(Action<JsonObject>? edit = null)
    {
        var package = (JsonObject)JsonNode.Parse("""
            {
              "family": "chip-resistor",
              "dims": {
                "L": { "nom": 6.10, "tol": 0.25 }, "W": { "nom": 2.54, "tol": 0.25 }, "H": { "nom": 2.54, "tol": 0.25 },
                "T": { "nom": 1.50, "tol": 0.15 }
              }
            }
            """)!;
        edit?.Invoke(package);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Bel Fuse", ["partNumber"] = "0680L1000-01" },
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
    public async Task A_fuse_kind_is_described_named_and_drawn_as_a_fuse()
    {
        (GenerationResult resistor, _) = await GenerateAsync(Bel2410());
        (GenerationResult result, List<PcbComponent> footprints) = await GenerateAsync(Bel2410(p => p["params"] = new JsonObject { ["kind"] = "fuse" }));
        Assert.All(footprints, f => Assert.StartsWith("Chip fuse, ", f.Description, StringComparison.Ordinal));
        Assert.All(footprints, f => Assert.StartsWith("FUSE 6125", f.Name, StringComparison.Ordinal));

        // The ceramic fuse body, not the resistor's.
        string fuse = Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.NotEqual(Encoding.UTF8.GetString(resistor.File(GeneratedFileKind.Step)!.Content), fuse);
    }

    [Fact]
    public async Task The_description_words_replace_the_family_title()
    {
        (_, List<PcbComponent> footprints) = await GenerateAsync(Bel2410(p => p["description"] = "Chip jumper"));
        Assert.All(footprints, f => Assert.StartsWith("Chip jumper, 6.1 x 2.54", f.Description, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("\"kind\": \"diode\"", "package.params.kind")]
    public async Task A_bad_kind_is_refused(string param, string path)
    {
        JsonObject definition = Bel2410(p => p["params"] = JsonNode.Parse($"{{ {param} }}"));
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task A_blank_description_is_refused()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Bel2410(p => p["description"] = " ").ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.description");
    }
}
