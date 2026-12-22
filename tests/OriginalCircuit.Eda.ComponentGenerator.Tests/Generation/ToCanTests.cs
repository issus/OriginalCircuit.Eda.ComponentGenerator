using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// Metal cans (request 20261221-1930 item 1, STEP 8661d81): TI's NDV0003H TO-46, three leads on a
/// 2.54 circle, pin 1 on −X and the others counter-clockwise 90° apart, through-hole levels from the
/// 0.483 lead.
/// </summary>
public class ToCanTests
{
    private static JsonObject To46(Action<JsonObject>? edit = null)
    {
        var package = (JsonObject)JsonNode.Parse("""
            {
              "family": "to-can", "name": "TO-46", "code": "NDV0003H",
              "dims": {
                "D": { "min": 4.55, "max": 4.95 }, "D1": { "min": 5.32, "max": 5.56 }, "A": { "min": 2.41, "max": 2.67 },
                "e": 2.54, "b": { "min": 0.407, "max": 0.483 }, "L": { "min": 12.7, "max": 14.0 },
                "k": { "min": 0.92, "max": 1.16 }, "k1": { "min": 0.72, "max": 1.22 }
              }
            }
            """)!;
        edit?.Invoke(package);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "LM134H" },
            ["package"] = package,
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
        };
    }

    [Fact]
    public async Task A_TO_46_gets_its_leads_on_their_circle_and_its_body()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(To46().ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent n = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("-N", StringComparison.Ordinal));
        Dictionary<string, PcbPad> pads = n.Pads.Cast<PcbPad>().ToDictionary(p => p.Designator!);

        // Pin 1 on −X, pin 2 a quarter turn on (−Y), pin 3 on +X.
        Assert.Equal(-1.27, pads["1"].Location.X.ToMm(), 3);
        Assert.Equal(0, pads["1"].Location.Y.ToMm(), 3);
        Assert.Equal(-1.27, pads["2"].Location.Y.ToMm(), 3);
        Assert.Equal(1.27, pads["3"].Location.X.ToMm(), 3);

        // Nominal level: 0.483 + 0.20 → 0.70 hole and 1.30 round pads, pin 1 square.
        Assert.All(pads.Values, p => Assert.Equal(0.7, p.HoleSize.ToMm(), 3));
        Assert.Equal(PadShape.Rectangular, pads["1"].ShapeTop);
        Assert.Single(n.ComponentBodies);

        // The most level's 1.45 pads: a square pin 1 would come 0.05 from pin 2, so it is round.
        PcbComponent m = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("-M", StringComparison.Ordinal));
        Assert.All(m.Pads.Cast<PcbPad>(), p => Assert.Equal(PadShape.Round, p.ShapeTop));
    }

    [Fact]
    public async Task Leads_too_close_round_the_circle_are_refused()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(To46(p => p["params"] = new JsonObject { ["leads"] = 12, ["leadSpacing"] = 10 }).ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.b");
    }
}
