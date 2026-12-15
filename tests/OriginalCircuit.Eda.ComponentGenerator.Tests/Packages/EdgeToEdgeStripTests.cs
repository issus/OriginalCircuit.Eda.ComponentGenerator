using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Flip-chip QFN strips that run under the body from edge to edge (Rohm VQFN11X3535A, drawing
/// EX378-5001; request 20261214-0800): VIN and SW are 0.4 wide strips, 3.2 long, each with a narrow
/// neck out to the body edge at both ends. The strip is an exposed pad and each neck a tab, so the
/// 3D body shows metal at both edges. The manufacturer's lands, given pad by pad, stay as given.
/// </summary>
public partial class EdgeToEdgeStripTests
{
    // Each tab's land is checked as its own pad: one pad per land would make the pad and its
    // tabs one polygon pad (request 20261215-0100; UnitedPadTests).
    private static readonly StyleProfile Pieces = new() { Footprint = { OnePadPerLand = false } };

    private static JsonArray Necks(double x) => new(
        new JsonObject { ["x"] = x, ["y"] = 1.675, ["width"] = 0.2, ["height"] = 0.15 },
        new JsonObject { ["x"] = x, ["y"] = -1.675, ["width"] = 0.2, ["height"] = 0.15 });

    private static JsonObject Strip(string number, double x, bool necks)
    {
        var pad = new JsonObject
        {
            ["number"] = number, ["x"] = x, ["y"] = 0,
            ["width"] = new JsonObject { ["nom"] = 0.4, ["tol"] = 0.1 }, ["height"] = new JsonObject { ["nom"] = 3.2, ["tol"] = 0.1 },
        };
        if (necks)
        {
            pad["tabs"] = Necks(x);
        }

        return pad;
    }

    private static JsonObject Terminal(string number, string side, double offset) => new()
    {
        ["number"] = number, ["side"] = side, ["offset"] = offset,
        ["width"] = new JsonObject { ["nom"] = 0.23, ["tol"] = 0.05 }, ["length"] = new JsonObject { ["nom"] = 0.4, ["tol"] = 0.1 },
    };

    private static JsonObject Land(string number, double x, double y, double width, double height, bool exposed = false)
    {
        var land = new JsonObject { ["number"] = number, ["x"] = x, ["y"] = y, ["width"] = width, ["height"] = height };
        if (exposed)
        {
            land["exposedPad"] = true;
        }

        return land;
    }

    private static JsonObject Definition(bool necks)
    {
        var terminals = new JsonArray();
        var lands = new JsonArray();
        for (int i = 0; i < 6; i++)
        {
            string number = (i + 1).ToString(CultureInfo.InvariantCulture);
            terminals.Add(Terminal(number, "left", 1.25 - (0.5 * i)));
            lands.Add(Land(number, -1.695, 1.25 - (0.5 * i), 0.71, 0.25));
        }

        terminals.Add(Terminal("7", "bottom", -0.94));
        terminals.Add(Terminal("10", "top", -0.94));
        lands.Add(Land("7", -0.94, -1.695, 0.25, 0.71));
        lands.Add(Land("10", -0.94, 1.695, 0.25, 0.71));
        lands.Add(Land("8", -0.325, 0, 0.42, 4.10, exposed: true));
        lands.Add(Land("9", 0.375, 0, 0.42, 4.10, exposed: true));
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "STRIP1" },
            ["package"] = new JsonObject
            {
                ["family"] = "qfn", ["name"] = "VQFN10X3535", ["footprintName"] = "TEST VQFN10X3535",
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["nom"] = 3.5, ["tol"] = 0.1 }, ["E"] = new JsonObject { ["nom"] = 3.5, ["tol"] = 0.1 },
                    ["A"] = new JsonObject { ["max"] = 0.6 }, ["A1"] = new JsonObject { ["min"] = 0, ["nom"] = 0.01, ["max"] = 0.05 }, ["A3"] = 0.15,
                },
                ["terminals"] = terminals,
                ["exposedPads"] = new JsonArray(Strip("8", -0.325, necks), Strip("9", 0.375, necks)),
                ["params"] = new JsonObject { ["kind"] = "VQFN" },
            },
            ["landPatterns"] = new JsonObject
            {
                ["manufacturer"] = new JsonObject { ["source"] = "test", ["shape"] = "rect", ["pads"] = lands },
            },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
    }

    [GeneratedRegex(@"CARTESIAN_POINT\('',\((-?[\d.Ee-]+),(-?[\d.Ee-]+),")]
    private static partial Regex Point();

    /// <summary>The (x, y) of every STEP point on the body edge at y = ±1.75.</summary>
    private static List<(double X, double Y)> EdgePoints(string step) => [.. Point().Matches(step)
        .Select(m => (X: double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), Y: double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture)))
        .Where(p => Math.Abs(Math.Abs(p.Y) - 1.75) < 1e-6)];

    private static async Task<GenerationResult> GenerateAsync(bool necks)
    {
        GenerationResult result = await new ComponentGenerator(Pieces).GenerateAsync(Definition(necks).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return result;
    }

    [Fact]
    public async Task A_strip_s_necks_put_metal_at_both_body_edges()
    {
        GenerationResult result = await GenerateAsync(necks: true);
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        List<(double X, double Y)> edge = EdgePoints(Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content));
        foreach (double x in new[] { -0.425, -0.225, 0.275, 0.475 })
        {
            foreach (double y in new[] { 1.75, -1.75 })
            {
                Assert.Contains(edge, p => Math.Abs(p.X - x) < 1e-6 && Math.Abs(p.Y - y) < 1e-6);
            }
        }

        // Without the necks no strip metal reaches the edge.
        List<(double X, double Y)> plain = EdgePoints(Encoding.UTF8.GetString((await GenerateAsync(necks: false)).File(GeneratedFileKind.Step)!.Content));
        Assert.DoesNotContain(plain, p => Math.Abs(p.X + 0.425) < 1e-6);
    }

    [Fact]
    public async Task The_manufacturer_lands_stay_as_given_and_the_ipc_lands_run_out_to_the_edge()
    {
        GenerationResult result = await GenerateAsync(necks: true);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        var components = library.Components.Cast<PcbComponent>().ToList();
        PcbComponent manufacturer = Assert.Single(components, c => c.Name == "TEST VQFN10X3535");
        Assert.Single(manufacturer.Pads, p => p.Designator == "8");
        Assert.Single(manufacturer.Pads, p => p.Designator == "9");

        // Each IPC pattern draws the strip and a land for each neck, out to the body edge.
        var ipc = components.Where(c => c != manufacturer).ToList();
        Assert.Equal(3, ipc.Count);
        Assert.All(ipc, c => Assert.Equal(3, c.Pads.Count(p => p.Designator == "8")));
        Assert.All(ipc, c => Assert.Equal(3, c.Pads.Count(p => p.Designator == "9")));
    }
}
