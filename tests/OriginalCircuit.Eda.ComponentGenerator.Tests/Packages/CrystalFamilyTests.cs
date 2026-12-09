using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

public class CrystalFamilyTests
{
    // Abracon ABM8G (3.2 × 2.5): pads 1.2 × 0.9, 0.1 in from the edges.
    internal static PackageDefinition Abm8g(string parameters = """{ "mark": "none" }""") => PackageFamilyTests.Package("crystal-4", new()
    {
        ["L"] = Dimension.Tolerance(3.2, 0.1), ["W"] = Dimension.Tolerance(2.5, 0.1), ["A"] = new Dimension(null, null, 1.0),
        ["Lp"] = 1.2, ["Wp"] = 0.9, ["eL"] = 1.8, ["eW"] = 1.4,
    }, parameters);

    // Abracon ABS07 (3.2 × 1.5): pads 0.6 × 1.3 with a 1.8 gap.
    internal static PackageDefinition Abs07(string parameters = "{}") => PackageFamilyTests.Package("crystal-2", new()
    {
        ["L"] = Dimension.Tolerance(3.2, 0.1), ["W"] = Dimension.Tolerance(1.5, 0.1), ["A"] = new Dimension(null, null, 0.9),
        ["Lp"] = 0.6, ["Wp"] = Dimension.Tolerance(1.3, 0.1), ["eL"] = 2.4, ["R"] = 0.15, ["C"] = 0.3,
    }, parameters);

    private static IReadOnlyList<FootprintResult> Footprints(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g!, "Y", null, Rotation.None, new StyleProfile(), issues);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        return results;
    }

    [Theory]
    // The drawing turned a quarter turn clockwise: pin 1 top left, down the left, up the right.
    [InlineData("1", -1, 0.9)]
    [InlineData("2", -1, -0.9)]
    [InlineData("3", 1, -0.9)]
    [InlineData("4", 1, 0.9)]
    public void Four_pad_parts_are_built_in_IPC_zero_orientation(string pin, int side, double y)
    {
        Footprint n = Footprints(Abm8g())[1].Footprint;
        Pad pad = n.Pads.Single(p => p.Designator == pin);
        Assert.Equal(side, Math.Sign(pad.Centre.X));
        Assert.Equal(y, pad.Centre.Y, 6);
    }

    [Fact]
    public void Four_pad_lands_follow_IPC_7351_table_3_14()
    {
        // Worked by hand (Table 3-14 nominal: JT 0.3, JH 0, JS −0.04; F 0.1, P 0.05, RSS 0.112):
        // L = 1.4 + 0.9 = 2.3 exact, S = 0.5; Z = 2.3 + 0.6 + 0.112 = 3.012 → 3.05;
        // G = 0.5 − 0.112 = 0.388 → 0.35; X = 1.2 − 0.08 + 0.112 = 1.232 → 1.25.
        Footprint n = Footprints(Abm8g())[1].Footprint;
        Pad p1 = n.Pads.Single(p => p.Designator == "1");
        Assert.Equal(-0.85, p1.Centre.X, 6);
        Assert.Equal(1.35, p1.Width, 6);
        Assert.Equal(1.25, p1.Height, 6);
    }

    [Fact]
    public void Two_pad_lands_follow_IPC_7351_table_3_8()
    {
        // Table 3-8 nominal: JT 0.35, JH 0.35, JS 0.03. L = 2.4 + 0.6 = 3.0 exact, S = 1.8;
        // Z = 3.0 + 0.7 + 0.112 = 3.812 → 4.0; G = 1.8 − 0.7 − 0.112 = 0.988 → 0.9.
        Footprint n = Footprints(Abs07())[1].Footprint;
        Assert.Equal(2, n.Pads.Count);
        Pad p1 = n.Pads.Single(p => p.Designator == "1");
        Assert.Equal(-1.225, p1.Centre.X, 6);
        Assert.Equal(1.55, p1.Width, 6);
    }

    [Theory]
    [InlineData("crystal-4", """{ "terminations": "bottom-only" }""", "Table 3-8")]
    [InlineData("crystal-2", """{ "terminations": "no-lead" }""", "Table 3-14")]
    [InlineData("crystal-2", """{ "terminations": "castellated" }""", "Table 3-9")]
    public void Terminations_choose_the_IPC_table(string family, string parameters, string table)
    {
        PackageDefinition p = family == "crystal-4" ? Abm8g(parameters) : Abs07(parameters);
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find(family)!.Describe(p, issues)!;
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "Y", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(results[1].Notes, line => line.Contains(table, StringComparison.Ordinal));
    }

    [Fact]
    public void Overlapping_pads_are_an_error()
    {
        PackageDefinition p = Abm8g();
        p.Dims["eL"] = 1.1;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("crystal-4")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.eL");
    }

    [Fact]
    public void Pads_outside_the_body_are_an_error()
    {
        PackageDefinition p = Abm8g();
        p.Dims["eW"] = 1.8;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("crystal-4")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.eW");
    }

    [Fact]
    public void Four_pads_need_their_W_pitch()
    {
        PackageDefinition p = Abm8g();
        p.Dims.Remove("eW");
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("crystal-4")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.eW");
    }

    [Fact]
    public void Body_terminals_meet_the_lands()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Abm8g(), "ABM8G", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(4, body.Terminals.Count);
        BodyTerminal pin1 = body.Terminals.Single(t => t.Name == "1");
        // The contact centroid: pad 1's index chamfer and the corner castellation's bite move it off the pad centre.
        Assert.Equal(-0.7, pin1.X, 0.02);
        Assert.Equal(0.9, pin1.Y, 0.02);
        Assert.Equal(1.0, body.Height, 6);
        Assert.DoesNotContain("pin1dot", body.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void Two_pad_body_takes_the_drawing_s_castellations_and_index()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Abs07(), "ABS07", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(-1.2, body.Terminals.Single(t => t.Name == "1").X, 0.02);
        Assert.Equal(1.2, body.Terminals.Single(t => t.Name == "2").X, 0.02);
        Assert.DoesNotContain(body.Notes, n => n.StartsWith("assumed corner castellation", StringComparison.Ordinal));
        Assert.DoesNotContain(body.Notes, n => n.StartsWith("assumed pin-1 chamfer", StringComparison.Ordinal));
    }

    [Fact]
    public void The_index_chamfer_can_go_on_another_pad()
    {
        // ECS ECX-1637B (Rev 2022 p.1, Fig. 1) chamfers pad 4, a ground pad.
        var issues = new IssueList();
        string pad1 = BodyGenerator.Generate(Abm8g(), "X", issues)!.StepText;
        string pad4 = BodyGenerator.Generate(Abm8g("""{ "mark": "none", "chamferedPad": 4 }"""), "X", issues)!.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(pad1, pad4);

        var bad = new IssueList();
        PackageFamilies.Find("crystal-4")!.Describe(Abm8g("""{ "chamferedPad": 5 }"""), bad);
        Assert.Contains(bad.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.chamferedPad");
    }
}
