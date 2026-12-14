using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// The warning for pads of different numbers that overlap (request 20261214-2200) tests copper
/// against copper, not bounds (request 20261214-2210: Infineon PG-IQFN-36's L-shaped pad 7 with
/// its neighbours inside its bounds), and a joined lead's land runs in only where it keeps clear of
/// the other lands (AOS QFN3x3-18L-EP2: lead 6 run in over the heels of 4 and 5).
/// </summary>
public class PadOverlapTests
{
    private static string Custom(JsonArray pads) => new JsonObject
    {
        ["schemaVersion"] = "1.0",
        ["outputs"] = new JsonArray("pcblib"),
        ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
        ["orientation"] = new JsonObject { ["rotation"] = 0 },
        ["package"] = new JsonObject { ["family"] = "custom", ["name"] = "L", ["dims"] = new JsonObject { ["D"] = 4.0, ["E"] = 4.0, ["A"] = 1.0 } },
        ["landPatterns"] = new JsonObject { ["manufacturer"] = new JsonObject { ["source"] = "test", ["pads"] = pads } },
    }.ToJsonString();

    /// <summary>An L-shaped pad 1 over the left and bottom of a 3 mm square (anchored in its corner), and pad 2 at (x, y).</summary>
    private static JsonArray LAndSquare(double x, double y) => new(
        new JsonObject
        {
            ["number"] = "1", ["x"] = -1, ["y"] = -1, ["shape"] = "polygon",
            ["outline"] = new JsonArray(new JsonArray(-0.5, -0.5), new JsonArray(2.5, -0.5), new JsonArray(2.5, 0.5), new JsonArray(0.5, 0.5), new JsonArray(0.5, 2.5), new JsonArray(-0.5, 2.5)),
        },
        new JsonObject { ["number"] = "2", ["x"] = x, ["y"] = y, ["width"] = 0.8, ["height"] = 0.8 });

    [Fact]
    public async Task A_pad_inside_an_l_shaped_pad_s_bounds_but_clear_of_its_copper_is_no_overlap()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Custom(LAndSquare(0.7, 0.7)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("pads of different numbers overlap", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0.7, -0.5)]  // over the L's foot
    [InlineData(-0.1, 0.7)]  // touching the L's upright, edge on edge
    public async Task A_pad_on_an_l_shaped_pad_s_copper_is_an_overlap(double x, double y)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Custom(LAndSquare(x, y)));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("pads of different numbers overlap (1 and 2)", StringComparison.Ordinal));
    }

    /// <summary>
    /// AOS QFN3x3-18L-EP2 (PO-00239; library part 1240): the IN island 19 joins corner lead 6, whose
    /// land would run in past the heels of 4 and 5.
    /// </summary>
    [Fact]
    public async Task A_joined_lead_does_not_run_in_over_its_neighbours()
    {
        static JsonObject T(string n, string side, double offset, double w, double l) => new()
        {
            ["number"] = n, ["side"] = side, ["offset"] = offset,
            ["width"] = new JsonObject { ["min"] = w - 0.05, ["nom"] = w, ["max"] = w + 0.05 },
            ["length"] = new JsonObject { ["min"] = l - 0.05, ["nom"] = l, ["max"] = l + 0.05 },
        };
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["orientation"] = new JsonObject { ["pin1"] = "bottom-left" },
            ["package"] = new JsonObject
            {
                ["family"] = "qfn",
                ["name"] = "QFN3x3-18L-EP2",
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["min"] = 2.9, ["nom"] = 3.0, ["max"] = 3.1 }, ["E"] = new JsonObject { ["min"] = 2.9, ["nom"] = 3.0, ["max"] = 3.1 },
                    ["A"] = new JsonObject { ["min"] = 0.45, ["nom"] = 0.55, ["max"] = 0.65 }, ["A1"] = new JsonObject { ["min"] = 0.0, ["max"] = 0.05 }, ["A3"] = 0.15,
                },
                ["terminals"] = new JsonArray(
                    T("1", "left", 1.0, 0.2, 0.3), T("2", "left", 0.5, 0.2, 0.3), T("3", "left", 0.0, 0.2, 0.3), T("4", "left", -0.5, 0.2, 0.3), T("5", "left", -1.0, 0.2, 0.3),
                    T("6", "bottom", -1.0, 0.2, 0.2), T("7", "bottom", -0.5, 0.2, 0.2), T("8", "bottom", 0.0, 0.2, 0.2), T("9", "bottom", 0.8, 0.2, 0.2),
                    T("10", "right", -0.5, 1.2, 0.3), T("13", "right", 0.75, 0.7, 0.3),
                    T("15", "top", 1.0, 0.2, 0.3), T("16", "top", 0.5, 0.2, 0.3), T("17", "top", 0.0, 0.2, 0.3), T("18", "top", -1.0, 0.2, 0.3)),
                ["exposedPads"] = new JsonArray(new JsonObject
                {
                    ["number"] = "19", ["width"] = new JsonObject { ["min"] = 1.3, ["nom"] = 1.35, ["max"] = 1.4 }, ["height"] = new JsonObject { ["min"] = 0.6, ["nom"] = 0.65, ["max"] = 0.7 },
                    ["x"] = -0.445, ["y"] = -0.975, ["joins"] = new JsonArray("6", "7", "8"),
                    ["tabs"] = new JsonArray(
                        new JsonObject { ["x"] = -0.585, ["y"] = -0.54, ["width"] = 1.07, ["height"] = 0.22 },
                        new JsonObject { ["x"] = -0.5, ["y"] = 0.26, ["width"] = 0.9, ["height"] = 1.38 }),
                }),
                ["params"] = new JsonObject { ["kind"] = "QFN" },
            },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("pads of different numbers overlap", StringComparison.Ordinal));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("lead 6's land can't run in to exposed pad 19", StringComparison.Ordinal));
    }
}
