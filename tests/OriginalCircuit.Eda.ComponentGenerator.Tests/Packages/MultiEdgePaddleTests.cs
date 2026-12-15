using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A qfn paddle shaped as a polygon of square corners (and a chamfered one) that joins leads on
/// several edges (Infineon PG-IQFN-36-U01's PGND paddle, joined to pins 7-10 and 19; request
/// 20261214-1070): the main pad with its chamfer, tabs chained one to the next out to the edges,
/// and the joins reaching the nearest piece.
/// </summary>
public class MultiEdgePaddleTests
{
    // Each tab's land is checked as its own pad: one pad per land would make the pad and its
    // tabs one polygon pad (request 20261215-0100; UnitedPadTests).
    private static readonly StyleProfile Pieces = new() { Footprint = { OnePadPerLand = false } };

    private static JsonObject Paddle()
    {
        static JsonObject Tab(double x, double y, double w, double h) => new() { ["x"] = x, ["y"] = y, ["width"] = w, ["height"] = h };
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["description"] = "QFN-16 with a paddle joined on two edges" },
            ["package"] = new JsonObject
            {
                ["family"] = "qfn",
                ["name"] = "QFN-16",
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["nom"] = 4.0, ["tol"] = 0.1 }, ["E"] = new JsonObject { ["nom"] = 4.0, ["tol"] = 0.1 },
                    ["A"] = new JsonObject { ["max"] = 0.9 }, ["e"] = 0.65,
                    ["b"] = new JsonObject { ["min"] = 0.25, ["max"] = 0.35 }, ["L"] = new JsonObject { ["min"] = 0.3, ["max"] = 0.5 },
                },
                ["params"] = new JsonObject { ["nd"] = 4, ["ne"] = 4 },
                ["pinout"] = new JsonObject { ["5"] = "PGND", ["6"] = "PGND", ["9"] = "PGND", ["17"] = "PGND" },
                ["exposedPads"] = new JsonArray(new JsonObject
                {
                    ["number"] = "17",
                    ["width"] = new JsonObject { ["nom"] = 2.0 }, ["height"] = new JsonObject { ["nom"] = 1.6 },
                    ["x"] = 0, ["y"] = 0.2, ["chamfer"] = 0.3,

                    // Down from the pad to a bar along the bottom edge under pins 5 and 6, and out to
                    // the right edge at pin 9, each tab meeting the pad or the one before it.
                    ["tabs"] = new JsonArray(Tab(-0.65, -0.95, 1.0, 0.7), Tab(-0.65, -1.5, 1.3, 0.4), Tab(0.8, -0.8625, 0.4, 0.525), Tab(1.35, -0.975, 0.7, 0.3)),
                    ["joins"] = new JsonArray("5", "6", "9"),
                }),
            },
        };
    }

    [Fact]
    public async Task The_paddle_joins_leads_on_two_edges_in_every_pattern()
    {
        GenerationResult result = await new ComponentGenerator(Pieces).GenerateAsync(Paddle().ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("not joined", StringComparison.Ordinal) || i.Message.Contains("no longer meets", StringComparison.Ordinal));
        Assert.Contains(result.Issues, i => i.Message.Contains("ipc-n: the lands of leads 9, 5, 6 run in to join exposed pad 17", StringComparison.Ordinal));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("drawn without its exposed pads", StringComparison.Ordinal));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.All(library.Components.Cast<PcbComponent>(), fp => Assert.Equal(5 + 3, fp.Pads.Cast<PcbPad>().Count(p => p.Designator == "PGND"))); // the pad, its four tabs and the three joined leads, renamed through the pinout
        Assert.All(library.Components.Cast<PcbComponent>(), fp => Assert.NotEmpty(fp.ComponentBodies));
    }
}
