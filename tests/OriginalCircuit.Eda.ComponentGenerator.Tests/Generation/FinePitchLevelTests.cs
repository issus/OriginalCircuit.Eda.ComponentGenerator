using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// Through-hole levels at 1.27 mm pitch (request 20261222-0115): round pads too big for the pitch
/// are narrowed along each crowded axis, keeping the profile's 0.2 mm spacing and at least the
/// level's 0.05 mm ring; a level that cannot keep the ring even so takes the least level's holes
/// and pads, and says so.
/// </summary>
public class FinePitchLevelTests
{
    private static async Task<(GenerationResult Result, List<PcbPad> L, List<PcbPad> N, List<PcbPad> M)> GenerateAsync(JsonObject package)
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Analog Devices", ["partNumber"] = "DS2431+" },
            ["package"] = package,
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        List<PcbPad> Pads(string suffix) => [.. library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith(suffix, StringComparison.Ordinal)).Pads.Cast<PcbPad>()];
        return (result, Pads("-L"), Pads("-N"), Pads("-M"));
    }

    /// <summary>A TO-92 with straight leads at 1.27, 0.56 × 0.51 tails (0.757 across).</summary>
    private static JsonObject To92() => (JsonObject)JsonNode.Parse("""
        {
          "family": "to-92", "name": "TO-92-3", "code": "21-0248",
          "dims": {
            "E": { "min": 4.44, "max": 5.21 }, "D": { "min": 3.17, "max": 4.19 }, "A": { "min": 4.32, "max": 5.34 },
            "A1": { "max": 4.0 }, "E1": { "min": 3.43, "max": 4.83 }, "D1": { "min": 2.03, "max": 2.67 },
            "e": 1.27, "b": { "min": 0.36, "max": 0.56 }, "c": { "min": 0.35, "max": 0.51 }, "L": { "min": 12.7 }
          },
          "params": { "leads": 3 }
        }
        """)!;

    [Fact]
    public async Task A_level_too_big_for_the_pitch_takes_the_least_level_s_pads()
    {
        (GenerationResult result, List<PcbPad> l, List<PcbPad> n, List<PcbPad> m) = await GenerateAsync(To92());

        // Least: hole 0.757 + 0.15 → 0.95, narrowed along the row to 1.27 − 0.2 → 1.05 (0.05 ring), 1.45 across.
        foreach (List<PcbPad> pads in new[] { l, n, m })
        {
            Assert.All(pads, p => Assert.Equal(0.95, p.HoleSize.ToMm(), 3));
            Assert.All(pads, p => Assert.Equal(1.05, p.SizeTop.X.ToMm(), 3));
            Assert.All(pads, p => Assert.Equal(1.45, p.SizeTop.Y.ToMm(), 3));
        }

        // Nominal's 1.0 hole would leave a 0.025 ring in a 1.05 pad: it falls back, and says so.
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Info && i.Message.Contains("nominal level's pads do not fit", StringComparison.Ordinal));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("too big for the pitch", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_header_grid_is_narrowed_both_ways()
    {
        // A two-row header on a 1.27 × 1.27 grid, 0.4 mm square posts (0.566 across).
        JsonObject package = (JsonObject)JsonNode.Parse("""
            {
              "family": "pin-header", "name": "ARCHER 2X5",
              "dims": { "e": 1.27, "eR": 1.27, "b": 0.4, "A": 6.0, "A2": 2.0, "L": 2.3 },
              "params": { "pins": 5, "rows": 2 }
            }
            """)!;
        (_, _, List<PcbPad> n, _) = await GenerateAsync(package);

        // Nominal: hole 0.566 + 0.2 → 0.8, its 1.4 pads narrowed to 1.05 both ways (0.125 ring).
        Assert.All(n, p => Assert.Equal(0.8, p.HoleSize.ToMm(), 3));
        Assert.All(n, p => Assert.Equal(1.05, p.SizeTop.X.ToMm(), 3));
        Assert.All(n, p => Assert.Equal(1.05, p.SizeTop.Y.ToMm(), 3));
        Assert.Contains(n, p => p.ShapeTop == PadShape.Round);
    }
}
