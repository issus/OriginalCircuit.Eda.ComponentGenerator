using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A flat-lead terminal whose inner end the drawing places better than the stack of E and its
/// length (request 20261216-2320): Diodes PowerDI123 (DS37760 p.4), its cathode given as one long
/// terminal L + L3 + L1 (1.775 / 2.00 / 2.175 on E 3.50 / 3.70 / 3.90), the anode 0.65 long.
/// </summary>
public class InnerToleranceTests
{
    private static JsonObject Range(double min, double nom, double max) => new() { ["min"] = min, ["nom"] = nom, ["max"] = max };

    private static string Definition(double? cathode, double? anode, string family = "flat-lead")
    {
        var k = new JsonObject { ["number"] = "1", ["side"] = "left", ["offset"] = 0, ["width"] = Range(1.025, 1.10, 1.125), ["length"] = Range(1.775, 2.00, 2.175) };
        var a = new JsonObject { ["number"] = "2", ["side"] = "right", ["offset"] = 0, ["width"] = Range(0.85, 1.00, 1.25), ["length"] = Range(0.525, 0.65, 0.775) };
        if (cathode is double c)
        {
            k["innerTolerance"] = c;
        }

        if (anode is double n)
        {
            a["innerTolerance"] = n;
        }

        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
            ["package"] = new JsonObject
            {
                ["family"] = family,
                ["name"] = "PowerDI123",
                ["dims"] = new JsonObject
                {
                    ["D"] = Range(1.63, 1.78, 1.93), ["E1"] = Range(2.60, 2.80, 3.00), ["E"] = Range(3.50, 3.70, 3.90),
                    ["A"] = Range(0.93, 0.98, 1.00), ["c"] = Range(0.15, 0.20, 0.25),
                },
                ["terminals"] = new JsonArray(k, a),
                ["pinout"] = new JsonObject { ["1"] = "K", ["2"] = "A" },
            },
        }.ToJsonString();
    }

    [Fact]
    public void The_inner_end_s_place_becomes_the_row_s_stated_gap()
    {
        // The cathode's inner end at 3.70/2 − 2.00 = −0.15 from the centre (past it), ± 0.05: the
        // row's own S, twice that, is −0.3 ± 0.1.
        var issues = new IssueList();
        ComponentDefinition parsed = DefinitionJson.Parse(Definition(0.05, null), issues)!;
        PackageGeometry g = PackageFamilies.Find("flat-lead")!.Describe(parsed.Package!, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        LeadRow left = g.Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(-0.4, left.InnerGap!.Value.Min, 6);
        Assert.Equal(-0.3, left.InnerGap.Value.Nominal, 6);
        Assert.Equal(-0.2, left.InnerGap.Value.Max, 6);
        Assert.Null(g.Rows.Single(r => r.Side == PackageSide.Right).InnerGap);
    }

    [Fact]
    public async Task Inner_ends_placed_closely_keep_the_least_lands_apart()
    {
        static bool Closed(GenerationResult r, string level) =>
            r.Issues.Any(i => i.Severity == IssueSeverity.Warning && i.Message.StartsWith($"The IPC {level} lands are 0.2 mm apart", StringComparison.Ordinal));

        GenerationResult stacked = await new ComponentGenerator().GenerateAsync(Definition(null, null));
        GenerationResult placed = await new ComponentGenerator().GenerateAsync(Definition(0.05, 0.05));
        Assert.True(placed.Success, string.Join("\n", placed.Issues));
        Assert.True(Closed(stacked, "least (L)"));
        Assert.False(Closed(placed, "least (L)"));
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-0.1)]
    public async Task A_bad_inner_tolerance_is_refused(double tolerance)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(tolerance, null));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.terminals[0].innerTolerance");
    }

    [Fact]
    public async Task Only_flat_lead_terminals_take_an_inner_tolerance()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(0.05, null, "dfn"));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.terminals[0]");
    }
}
