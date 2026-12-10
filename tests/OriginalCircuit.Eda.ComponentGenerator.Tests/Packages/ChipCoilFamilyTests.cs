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
/// Wire-wound chip inductors: a 1005 coil as the Murata JELF243A 1.5 to 23 nH drawing (as given in
/// the STEP library's template documentation), whose winding stands out to W1 = 0.6 over a 0.5
/// former.
/// </summary>
public class ChipCoilFamilyTests
{
    internal static PackageDefinition Jelf243a(string parameters = """{ "turns": 6 }""") => PackageFamilyTests.Package("chip-coil", new()
    {
        ["L"] = Dimension.Tolerance(1.0, 0.1), ["W"] = Dimension.Tolerance(0.5, 0.1), ["H"] = Dimension.Tolerance(0.5, 0.1),
        ["T"] = Dimension.Tolerance(0.2, 0.1), ["W1"] = Dimension.Tolerance(0.6, 0.1), ["c"] = Dimension.Tolerance(0.1, 0.05),
        ["d"] = 0.05, ["F"] = 0.2, ["Hc"] = 0.12,
    }, parameters);

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("chip-coil")!.Describe(p, issues), issues);
    }

    private static Footprint Footprint(PackageDefinition p, FootprintVariant variant)
    {
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Footprint f = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == variant);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    [Fact]
    public void A_1005_coil_takes_the_small_chip_lands()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Jelf243a());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(g!.Rows, r => Assert.Equal(LeadType.ChipSmall, r.LeadType));
        Assert.False(g.Polarised);

        // Table 3-6 N: Z = 0.9 + 2 × 0.1 + RSS(0.2, 0.1, 0.05) = 1.329 → 1.35; G = 0.646 + 0.1 − RSS(0.346, …) = 0.382 → 0.35.
        Footprint n = Footprint(Jelf243a(), FootprintVariant.IpcNominal);
        Pad one = n.Pads.Single(p => p.Designator == "1"), two = n.Pads.Single(p => p.Designator == "2");
        Assert.Equal(1.35, Math.Round(two.Centre.X + (two.Width / 2) - (one.Centre.X - (one.Width / 2)), 3), 3);
        Assert.Equal(0.35, Math.Round(two.Centre.X - (two.Width / 2) - (one.Centre.X + (one.Width / 2)), 3), 3);
    }

    [Fact]
    public void A_1608_coil_takes_the_chip_lands_and_bottom_only_terminations_Table_3_8()
    {
        PackageDefinition p1608 = Jelf243a();
        p1608.Dims["L"] = Dimension.Tolerance(1.6, 0.15);
        p1608.Dims["W"] = Dimension.Tolerance(0.8, 0.15);
        p1608.Dims["H"] = Dimension.Tolerance(0.8, 0.15);
        p1608.Dims["T"] = Dimension.Tolerance(0.3, 0.1);
        p1608.Dims["W1"] = Dimension.Tolerance(0.8, 0.15);
        Assert.All(Describe(p1608).Geometry!.Rows, r => Assert.Equal(LeadType.Chip, r.LeadType));
        Assert.All(Describe(Jelf243a("""{ "terminations": "bottom-only" }""")).Geometry!.Rows, r => Assert.Equal(LeadType.BottomOnly, r.LeadType));
    }

    [Fact]
    public void The_body_outline_takes_the_winding_where_it_stands_out()
    {
        Assert.Equal(0.6, Describe(Jelf243a()).Geometry!.BodyWidth.Nominal, 3);
        PackageDefinition inside = Jelf243a();
        inside.Dims.Remove("W1");
        Assert.Equal(0.5, Describe(inside).Geometry!.BodyWidth.Nominal, 3);
    }

    [Fact]
    public void A_coil_is_named_apart_from_a_multilayer_chip_inductor()
    {
        Assert.Equal("INDWW 0402_1005 - 0.6MM", PackageFamilies.Find("chip-coil")!.DefaultPackageName(Jelf243a()));
    }

    [Fact]
    public void Assumed_turns_are_reported_as_a_count()
    {
        BodyResult body = BodyGenerator.Generate(Jelf243a("{}"), "X", new IssueList())!;
        Assert.Contains(body.Notes, n => n.StartsWith("assumed turns = ", StringComparison.Ordinal) && !n.Contains(" mm", StringComparison.Ordinal));
    }

    [Fact]
    public void The_body_draws_the_turns_asked_for()
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(Jelf243a(), "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.Equal(-0.5 + 0.1, body.Terminals.Single(t => t.Name == "1").X, 3);
        Assert.Contains("'turn 6'", body.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("'turn 7'", body.StepText, StringComparison.Ordinal);

        // Without a coat the flanges stand to the full height.
        PackageDefinition open = Jelf243a();
        open.Dims["Hc"] = 0;
        Assert.DoesNotContain("'coat'", BodyGenerator.Generate(open, "X", issues)!.StepText, StringComparison.Ordinal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Theory]
    [InlineData("T", 0.55, "package.dims.T")]
    [InlineData("W1", 0.75, "package.dims.W1")]
    [InlineData("W1", 0.08, "package.dims.W1")]
    [InlineData("F", 0.5, "package.dims.F")]
    [InlineData("Hc", 0.35, "package.dims.Hc")]
    [InlineData("c", 0.0, "package.dims.c")]
    [InlineData("d", 0.0, "package.dims.d")]
    public void Dimensions_the_template_would_refuse_are_refused_at_their_path(string dim, double value, string path)
    {
        PackageDefinition p = Jelf243a();
        p.Dims[dim] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Turns_must_be_at_least_one()
    {
        Assert.Contains(Describe(Jelf243a("""{ "turns": 0 }""")).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.turns");
    }
}
