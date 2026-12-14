using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Metal-frame MLCCs (request 20261214-2240), on TDK's CKG45N (mlcc_commercial_megacap p.3): two
/// stacked chips between frames whose 1.10 feet fold under the body.
/// </summary>
public class MetalFrameCapacitorFamilyTests
{
    private static PackageDefinition Ckg45n(string? parameters = """{ "stack": 2 }""") => PackageFamilyTests.Package("metal-frame-capacitor", new()
    {
        ["L"] = Dimension.Tolerance(5.0, 0.5), ["W"] = Dimension.Tolerance(3.5, 0.5),
        ["T"] = Dimension.Tolerance(5.0, 0.5), ["E"] = Dimension.Tolerance(1.1, 0.3),
    }, parameters);

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("metal-frame-capacitor")!.Describe(p, issues), issues);
    }

    [Fact]
    public void The_feet_are_inward_l_leads_as_wide_as_the_part_and_unpolarised()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ckg45n());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2"], g!.Rows.OrderBy(r => r.Side).Select(r => r.Leads.Single().Designator));
        Assert.All(g.Rows, r => Assert.Equal(LeadType.InwardL, r.LeadType));
        Assert.All(g.Rows, r => Assert.Equal(3.5, r.TerminalWidth.Nominal, 6));
        Assert.All(g.Rows, r => Assert.Equal(1.1, r.TerminalLength.Nominal, 6));
        Assert.All(g.Rows, r => Assert.Equal(2.5, r.TipDistance.Nominal, 6));
        Assert.False(g.Polarised);
        Assert.Equal(5.5, g.Height, 6);
    }

    [Fact]
    public void A_given_foot_width_sizes_the_lands()
    {
        PackageDefinition p = Ckg45n();
        p.Dims["F"] = Dimension.Tolerance(2.0, 0.2);
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(g!.Rows, r => Assert.Equal(2.0, r.TerminalWidth.Nominal, 6));
    }

    [Fact]
    public void The_lands_cover_the_feet_and_keep_apart()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ckg45n());
        foreach (Footprint f in FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint))
        {
            Pad one = f.Pads.Single(p => p.Designator == "1"), two = f.Pads.Single(p => p.Designator == "2");
            Assert.True(one.Bounds.Min.X < -2.5 && one.Bounds.Max.X > -1.4, $"{f.Variant}: pad 1 {one.Bounds} doesn't cover the foot (-2.5 to -1.4)");
            Assert.True(two.Bounds.Min.X < 1.4 && two.Bounds.Max.X > 2.5, $"{f.Variant}: pad 2 {two.Bounds} doesn't cover the foot (1.4 to 2.5)");
            Assert.True(one.Height >= 3.5, $"{f.Variant}: the lands are {one.Height} high");
            Assert.True(two.Bounds.Min.X - one.Bounds.Max.X >= 0.2 - 1e-9, $"{f.Variant}: the lands are {two.Bounds.Min.X - one.Bounds.Max.X} apart");
        }

        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Theory]
    [InlineData("params.stack", """{ "stack": 3 }""", null, 0)]
    [InlineData("dims.E", null, "E", 2.6)]
    [InlineData("dims.F", null, "F", 4.0)]
    [InlineData("dims.A1", null, "A1", 5.0)]
    [InlineData("dims.c", null, "c", 1.5)]
    public void Impossible_parts_are_refused(string path, string? parameters, string? dim, double value)
    {
        PackageDefinition p = Ckg45n(parameters ?? """{ "stack": 2 }""");
        if (dim is not null)
        {
            p.Dims[dim] = value;
        }

        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.Null(g);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.{path}");
    }

    [Fact]
    public async Task A_maker_s_land_pattern_is_taken()
    {
        static JsonObject Pad(string n, double x) => new() { ["number"] = n, ["x"] = x, ["y"] = 0, ["width"] = 1.6, ["height"] = 3.8 };
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["orientation"] = new JsonObject { ["pin1"] = "left" },
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["package"] = new JsonObject
            {
                ["family"] = "metal-frame-capacitor",
                ["name"] = "CKG 1812 5.00",
                ["dims"] = new JsonObject
                {
                    ["L"] = new JsonObject { ["nom"] = 5.0, ["tol"] = 0.5 }, ["W"] = new JsonObject { ["nom"] = 3.5, ["tol"] = 0.5 },
                    ["T"] = new JsonObject { ["nom"] = 5.0, ["tol"] = 0.5 }, ["E"] = new JsonObject { ["nom"] = 1.1, ["tol"] = 0.3 },
                },
                ["params"] = new JsonObject { ["stack"] = 2 },
            },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = new JsonObject { ["source"] = "test", ["pads"] = new JsonArray(Pad("1", -2.2), Pad("2", 2.2)) } },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
    }

    [Theory]
    [InlineData(2, "'chip 2 end 2'")]
    [InlineData(1, "'chip end 1'")]
    public void The_body_holds_its_chips_between_the_frames(int stack, string chip)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(Ckg45n($$"""{ "stack": {{stack}} }"""), "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(chip, body!.StepText, StringComparison.Ordinal);
        Assert.Contains("'pin1'", body.StepText, StringComparison.Ordinal);
        Assert.Contains("'pin2'", body.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_foot_no_longer_than_the_frame_is_thick_is_refused_by_the_body()
    {
        PackageDefinition p = Ckg45n();
        p.Dims["c"] = 0.3;
        p.Dims["E"] = Dimension.Tolerance(0.3, 0.05);
        var issues = new IssueList();
        BodyGenerator.Generate(p, "X", issues);
        Assert.True(issues.HasErrors);
    }
}
