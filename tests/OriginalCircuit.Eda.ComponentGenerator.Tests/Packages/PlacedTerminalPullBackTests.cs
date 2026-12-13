using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A dfn whose terminals are placed one by one, pulled back from the body edge by L1 (MCC
/// DFN1006-3 / SOT-883, SI2015KL3; requests 20261214-1020 and 1040): 1.0 long across the
/// terminals (E), 0.6 wide (D), two terminals on the left and one on the right, each 0.3 long.
/// Each terminal is checked against the body across it, not against the body's shorter side.
/// </summary>
public class PlacedTerminalPullBackTests
{
    private static JsonObject Terminal(string number, string side, double offset, double min, double max) => new()
    {
        ["number"] = number, ["side"] = side, ["offset"] = offset,
        ["width"] = new JsonObject { ["min"] = min, ["max"] = max }, ["length"] = new JsonObject { ["min"] = 0.25, ["max"] = 0.35 },
    };

    private static JsonObject Definition(double l1) => new()
    {
        ["schemaVersion"] = "1.0",
        ["outputs"] = new JsonArray("pcblib", "step"),
        ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "DFN1006" },
        ["package"] = new JsonObject
        {
            ["family"] = "dfn", ["name"] = "DFN1006-3",
            ["dims"] = new JsonObject
            {
                ["D"] = new JsonObject { ["min"] = 0.55, ["max"] = 0.675 }, ["E"] = new JsonObject { ["min"] = 0.95, ["max"] = 1.075 },
                ["A"] = new JsonObject { ["min"] = 0.40, ["max"] = 0.50 }, ["A1"] = new JsonObject { ["min"] = 0, ["max"] = 0.05 },
                ["L1"] = l1,
            },
            ["terminals"] = new JsonArray(
                Terminal("1", "left", 0.175, 0.10, 0.20), Terminal("2", "left", -0.175, 0.10, 0.20), Terminal("3", "right", 0, 0.45, 0.55)),
            ["params"] = new JsonObject { ["kind"] = "DFN" },
        },
        ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
    };

    [Fact]
    public void Each_terminal_is_pulled_back_from_its_own_edge()
    {
        var issues = new IssueList();
        PackageDefinition p = DefinitionJson.Parse(Definition(0.05).ToJsonString(), issues)!.Package!;
        PackageGeometry g = PackageFamilies.Find("dfn")!.Describe(p, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        LeadRow left = g.Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(0.475 - 0.05, left.TipDistance.Min, 6);
        Assert.Equal(0.5375 - 0.05, left.TipDistance.Max, 6);
    }

    [Fact]
    public async Task The_part_generates_with_its_body_pulled_back_too()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(0.05).ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning && i.Path.StartsWith("package", StringComparison.Ordinal) && i.Message.Contains("3D", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_pull_back_that_runs_a_terminal_to_the_far_edge_is_refused()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(0.65).ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L1" && i.Message.Contains("opposite edge", StringComparison.Ordinal));
    }
}
