using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// TO-220s with staggered and formed leads on the STEP template (request 20261222-0230 item 1, STEP
/// 5a08af0 and 89e8ded): TI's NDH0005D standing, pins 1, 3 and 5 jogged to a row 8.47 from the tab's
/// back and 2 and 4 to one 4.47 from it; TI's NEB0005E lying tab-down, its rows bent down 2.36 and
/// 6.48 from the body. The body's terminals land on the holes.
/// </summary>
public class To220StaggerTests
{
    private static string Ti(bool lying, Action<JsonObject>? edit = null)
    {
        var dims = (JsonObject)JsonNode.Parse("""
            {
              "A": { "min": 4.44, "max": 4.70 }, "D": 14.99, "E": { "min": 10.03, "max": 10.54 }, "F": { "min": 1.22, "max": 1.32 },
              "H1": { "min": 6.10, "max": 6.60 }, "J1": 2.48, "Q": { "min": 2.54, "max": 3.04 }, "P": { "min": 3.79, "max": 3.89 },
              "e": 1.70, "b": { "min": 0.76, "max": 1.02 }, "c": 0.38
            }
            """)!;
        var parameters = new JsonObject { ["pins"] = 5 };
        if (lying)
        {
            dims["L"] = new JsonObject { ["min"] = 4.70, ["max"] = 5.46 };
            dims["B1"] = 2.36;
            dims["B2"] = 6.48;
            parameters["mount"] = "horizontal";
        }
        else
        {
            dims["L"] = 9.08;
            dims["L1"] = 5.68;
            dims["R1"] = new JsonObject { ["min"] = 8.24, ["max"] = 8.70 };
            dims["R2"] = new JsonObject { ["min"] = 4.24, ["max"] = 4.70 };
            dims["Lj"] = 3.60;
            dims["Hj"] = 2.08;
        }

        var package = new JsonObject { ["family"] = "to-220", ["name"] = "TO-220-5", ["code"] = lying ? "NEB0005E" : "NDH0005D", ["dims"] = dims, ["params"] = parameters };
        edit?.Invoke(package);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "LM2596T" },
            ["package"] = package,
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
        }.ToJsonString();
    }

    private static async Task<Dictionary<string, PcbPad>> Pads(string json)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent n = library.Components.Cast<PcbComponent>().First();
        Assert.Single(n.ComponentBodies);
        return n.Pads.Cast<PcbPad>().ToDictionary(p => p.Designator!);
    }

    [Fact]
    public async Task Jogged_leads_land_in_their_rows()
    {
        Dictionary<string, PcbPad> pads = await Pads(Ti(lying: false));

        // A/2 = 2.285 from the tab's back: the far row at 2.285 − 8.47, the near at 2.285 − 4.47.
        foreach (string n in new[] { "1", "3", "5" })
        {
            Assert.Equal(-6.185, pads[n].Location.X.ToMm(), 3);
        }

        Assert.Equal(-2.185, pads["2"].Location.X.ToMm(), 3);
        Assert.Equal(3.4, pads["1"].Location.Y.ToMm(), 3);
    }

    [Fact]
    public async Task A_lying_part_bends_its_rows_down_in_front_of_the_body()
    {
        Dictionary<string, PcbPad> pads = await Pads(Ti(lying: true));

        // The body's lead end at −D/2 = −7.495: rows 2.36 and 6.48 further out.
        Assert.Equal(-9.855, pads["1"].Location.X.ToMm(), 3);
        Assert.Equal(-13.975, pads["2"].Location.X.ToMm(), 3);
    }

    [Fact]
    public async Task Place_rows_can_swap_the_rows()
    {
        // NEB0005B: pins 2 and 4 bent nearer the body.
        Dictionary<string, PcbPad> pads = await Pads(Ti(lying: true, p => p["params"]!["placeRows"] = new JsonArray(2, 1, 2, 1, 2)));
        Assert.Equal(-13.975, pads["1"].Location.X.ToMm(), 3);
        Assert.Equal(-9.855, pads["2"].Location.X.ToMm(), 3);
    }

    [Theory]
    [InlineData("B1", "package.dims.B1")]
    [InlineData("R3", "package.dims.R3")]
    public async Task Rows_are_checked(string dim, string path)
    {
        string json = Ti(lying: false, p =>
        {
            if (dim == "B1")
            {
                p["dims"]!["B1"] = 3.0;
            }
            else
            {
                p["dims"]!["R4"] = 2.0;
                p["dims"]!["R3"] = null;
                ((JsonObject)p["dims"]!).Remove("R3");
                ((JsonObject)p["dims"]!).Remove("R2");
                p["dims"]!["R3"] = 2.0;
            }
        });
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task Place_rows_must_cover_every_place()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Ti(lying: false, p => p["params"]!["placeRows"] = new JsonArray(1, 2, 1)));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.placeRows");
    }
}
