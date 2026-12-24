using System.Globalization;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

public partial class CrystalFamilyTests
{
    [GeneratedRegex(@"CARTESIAN_POINT\('[^']*',\(([-0-9.E+]+),([-0-9.E+]+),([-0-9.E+]+)\)\)")]
    private static partial Regex PointPattern { get; }

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find(p.Family)!.Describe(p, issues));
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        return body;
    }

    private static List<(double X, double Y, double Z)> Points(string step) =>
        [.. PointPattern.Matches(step).Select(m => (double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture), double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)))];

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

    /// <summary>
    /// The lid and seal ring as Abracon's ABM8 drawing shows them (request 20261224-0626): ring 0.10 and
    /// lid 0.08 thick, the lid 0.12 in from the edges with R0.25 corners.
    /// </summary>
    [Fact]
    public void The_lid_and_seal_ring_take_the_drawings_sizes()
    {
        PackageDefinition p = Abm8g();
        (p.Dims["R"], p.Dims["Ts"], p.Dims["Tl"], p.Dims["Sl"], p.Dims["Rl"]) = (0, 0.1, 0.08, 0.12, 0.25);
        BodyResult body = Body(p);
        foreach (string assumed in new[] { "seal ring thickness", "lid thickness", "lid inset", "lid corner radius" })
        {
            Assert.DoesNotContain(body.Notes, n => n.StartsWith($"assumed {assumed} =", StringComparison.Ordinal));
            Assert.Contains(Body(Abm8g()).Notes, n => n.StartsWith($"assumed {assumed} =", StringComparison.Ordinal));
        }

        // Up from the board: the ceramic to 0.82, the ring to 0.92, the lid to 1.0. L runs along Y.
        List<(double X, double Y, double Z)> points = Points(body.StepText);
        Assert.Equal([0.82, 0.92], points.Select(v => Math.Round(v.Z, 4)).Where(z => z is > 0.5 and < 0.95).Distinct().Order());
        List<(double X, double Y, double Z)> lid = [.. points.Where(v => v.Z > 0.93)];
        Assert.Equal(1.25 - 0.12, lid.Max(v => v.X), 4);
        Assert.Equal(1.6 - 0.12, lid.Max(v => v.Y), 4);
        Assert.Equal(1.6 - 0.12 - 0.25, lid.Where(v => v.X > 1.129).Max(v => v.Y), 4);
        Assert.Equal(1.0, body.Height, 6);
    }

    /// <summary>A lid closer to the edge than the ring's usual 0.05 takes the ring out with it.</summary>
    [Fact]
    public void A_lid_may_come_right_to_the_edge()
    {
        PackageDefinition p = Abm8g();
        (p.Dims["R"], p.Dims["Sl"], p.Dims["Rl"]) = (0, 0.02, 0);
        Assert.Equal(1.23, Points(Body(p).StepText).Where(v => v.Z > 0.93).Max(v => v.X), 4);
    }

    [Theory]
    [InlineData("Ts", 0)]
    [InlineData("Tl", -0.1)]
    [InlineData("Sl", -0.1)]
    [InlineData("Sl", 1.3)]
    [InlineData("Rl", 1.25)]
    public void A_lid_or_ring_size_that_cannot_be_is_an_error(string dim, double value)
    {
        PackageDefinition p = Abm8g();
        p.Dims[dim] = value;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("crystal-4")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{dim}");
    }

    /// <summary>The ceramic takes body.colour; it is black without one, and the lid and gold stay as they are.</summary>
    [Theory]
    [InlineData("crystal-4")]
    [InlineData("crystal-2")]
    public void The_body_colour_paints_the_ceramic(string family)
    {
        PackageDefinition p = family == "crystal-4" ? Abm8g() : Abs07();
        string black = Body(p).StepText;
        Assert.Contains("'black ceramic'", black, StringComparison.Ordinal);
        p.Body = new BodyOptions { Colour = "#E8E4D8" };
        string white = Body(p).StepText;
        Assert.DoesNotContain("'black ceramic'", white, StringComparison.Ordinal);
        Assert.Matches(@"COLOUR_RGB\('body',0\.9098", white);
        Assert.Contains("'nickel lid'", white, StringComparison.Ordinal);
    }
}
