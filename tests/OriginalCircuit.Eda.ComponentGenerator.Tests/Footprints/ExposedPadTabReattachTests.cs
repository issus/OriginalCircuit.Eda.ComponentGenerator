using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// An exposed pad's tabs stay attached when its land is cut back or snapped (Infineon PQFN-35,
/// IR38060; request 20261214-1070): the PVIN pad 1 with its three tie-bar tabs, above the left
/// row. Its land had been narrowed to 0.58 and come loose from its two side tabs; after the 0.01
/// snap its top tab ended short of it.
/// </summary>
public class ExposedPadTabReattachTests
{
    // Each tab's land is checked as its own pad: one pad per land would make the pad and its
    // tabs one polygon pad (request 20261215-0100; UnitedPadTests).
    private static readonly StyleProfile Pieces = new() { Footprint = { OnePadPerLand = false } };

    private static JsonObject Pqfn()
    {
        static JsonObject T(string number, string side, double offset) => new()
        {
            ["number"] = number, ["side"] = side, ["offset"] = offset,
            ["width"] = new JsonObject { ["min"] = 0.20, ["nom"] = 0.25, ["max"] = 0.30 },
            ["length"] = new JsonObject { ["min"] = 0.30, ["nom"] = 0.40, ["max"] = 0.50 },
        };

        static JsonObject Tab(double x, double y, double w, double h) => new() { ["x"] = x, ["y"] = y, ["width"] = w, ["height"] = h };

        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["part"] = new JsonObject { ["manufacturer"] = "Infineon", ["description"] = "PQFN-35 cut down" },
            ["package"] = new JsonObject
            {
                ["family"] = "qfn",
                ["name"] = "PQFN-35",
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["nom"] = 6.0 }, ["E"] = new JsonObject { ["nom"] = 5.0 },
                    ["A"] = new JsonObject { ["min"] = 0.8, ["nom"] = 0.9, ["max"] = 1.0 },
                },
                ["terminals"] = new JsonArray(T("2", "left", 0.625), T("3", "left", 0.125), T("4", "right", 0.125), T("5", "right", 0.625)),
                ["exposedPads"] = new JsonArray(new JsonObject
                {
                    ["number"] = "1",
                    ["width"] = new JsonObject { ["min"] = 0.86, ["nom"] = 1.01, ["max"] = 1.11 },
                    ["height"] = new JsonObject { ["min"] = 1.60, ["nom"] = 1.75, ["max"] = 1.85 },
                    ["x"] = -1.695, ["y"] = 1.825,
                    ["tabs"] = new JsonArray(Tab(-2.35, 1.475, 0.30, 0.25), Tab(-2.35, 1.975, 0.30, 0.25), Tab(-1.75, 2.85, 0.25, 0.30)),
                }),
            },
        };
    }

    [Fact]
    public async Task The_pad_keeps_its_width_and_its_tabs()
    {
        GenerationResult result = await new ComponentGenerator(Pieces).GenerateAsync(Pqfn().ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("no longer meets", StringComparison.Ordinal));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        foreach (PcbComponent fp in library.Components.Cast<PcbComponent>())
        {
            var pieces = fp.Pads.Cast<PcbPad>().Where(p => p.Designator == "1").ToList();
            Assert.Equal(4, pieces.Count);
            PcbPad main = pieces.MaxBy(p => p.SizeTop.X.ToMm() * p.SizeTop.Y.ToMm())!;
            Assert.Equal(1.01, main.SizeTop.X.ToMm(), 2);

            // Each tab touches the main land along an edge.
            (double MinX, double MinY, double MaxX, double MaxY) Box(PcbPad p) =>
                (p.Location.X.ToMm() - (p.SizeTop.X.ToMm() / 2), p.Location.Y.ToMm() - (p.SizeTop.Y.ToMm() / 2), p.Location.X.ToMm() + (p.SizeTop.X.ToMm() / 2), p.Location.Y.ToMm() + (p.SizeTop.Y.ToMm() / 2));
            var m = Box(main);
            foreach (PcbPad tab in pieces.Where(p => p != main))
            {
                var t = Box(tab);
                double x = Math.Min(m.MaxX, t.MaxX) - Math.Max(m.MinX, t.MinX), y = Math.Min(m.MaxY, t.MaxY) - Math.Max(m.MinY, t.MinY);
                Assert.True(x >= -1e-4 && y >= -1e-4 && Math.Max(x, y) > 1e-4, $"{fp.Name}: a tab at ({tab.Location.X.ToMm()}, {tab.Location.Y.ToMm()}) is off the pad");
            }
        }
    }
}
