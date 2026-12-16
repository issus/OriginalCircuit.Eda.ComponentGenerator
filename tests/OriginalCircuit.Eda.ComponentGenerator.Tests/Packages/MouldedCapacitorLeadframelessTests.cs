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
/// Vishay's leadframeless polymer tantalums and their framed stacks (T54 doc 40212; request
/// 20261216-2310): plated caps (EE), L-shaped plates with a notch under each end (EL), and
/// rows × columns of chips in an end frame (E6, M2). The lands stay IPC-7351 Table 3-11's.
/// </summary>
public class MouldedCapacitorLeadframelessTests
{
    private static PackageDefinition Case7343(string parameters, double? notchWidth = null, double? notchDepth = null)
    {
        var dims = new Dictionary<string, Dimension>
        {
            ["L"] = Dimension.Tolerance(7.3, 0.3), ["W"] = Dimension.Tolerance(4.3, 0.3), ["H"] = new Dimension(null, null, 4.3),
            ["F"] = Dimension.Tolerance(2.4, 0.2), ["S"] = Dimension.Tolerance(1.3, 0.2),
        };
        if (notchWidth is double b)
        {
            dims["B"] = b;
        }

        if (notchDepth is double d)
        {
            dims["D"] = d;
        }

        return PackageFamilyTests.Package("moulded-capacitor", dims, parameters);
    }

    /// <summary>T54 E6 8089-133: three EE chips high, two across.</summary>
    private static PackageDefinition E6(string parameters = """{ "dielectric": "polymer", "rows": 3, "columns": 2 }""") =>
        PackageFamilyTests.Package("moulded-capacitor", new()
        {
            ["L"] = Dimension.Tolerance(8.0, 0.38), ["W"] = Dimension.Tolerance(8.9, 0.3), ["H"] = Dimension.Tolerance(13.3, 0.38),
            ["F"] = Dimension.Tolerance(7.4, 0.3), ["S"] = Dimension.Tolerance(1.9, 0.38),
        }, parameters);

    private static string Step(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body.StepText;
    }

    private static Footprint Nominal(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find(p.Family)!.Describe(p, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
    }

    private static void Refused(PackageDefinition p, string path)
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find(p.Family)!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    private static int Count(string step, string text) => step.Split(text).Length - 1;

    [Theory]
    [InlineData("plated-cap")]
    [InlineData("l-shape")]
    public void Leadframeless_parts_keep_the_wraparound_lands(string terminations)
    {
        Footprint wrap = Nominal(Case7343("""{ "terminations": "wraparound" }"""));
        Footprint leadframeless = Nominal(Case7343($$"""{ "terminations": "{{terminations}}" }"""));
        Assert.Equal(wrap.Pads.Select(p => (p.Centre, p.Width, p.Height)), leadframeless.Pads.Select(p => (p.Centre, p.Width, p.Height)));
    }

    [Fact]
    public void Each_termination_form_draws_its_own_body()
    {
        string wrap = Step(Case7343("""{ "terminations": "wraparound" }"""));
        string capped = Step(Case7343("""{ "terminations": "plated-cap" }"""));
        string plated = Step(Case7343("""{ "terminations": "l-shape" }"""));
        string notched = Step(Case7343("""{ "terminations": "l-shape" }""", 1.1, 0.35));
        Assert.Equal(4, new[] { wrap, capped, plated, notched }.Distinct().Count());
    }

    [Fact]
    public void A_stack_draws_each_chip_and_its_caps_in_two_frames()
    {
        string e6 = Step(E6());
        Assert.Contains("'chip 6'", e6, StringComparison.Ordinal);
        Assert.DoesNotContain("'chip 7'", e6, StringComparison.Ordinal);
        Assert.Contains("'chip 6 cap 2'", e6, StringComparison.Ordinal);

        // M2: two plain chips, no caps of their own.
        string m2 = Step(E6("""{ "rows": 2, "chips": "plain" }"""));
        Assert.Contains("'chip 2'", m2, StringComparison.Ordinal);
        Assert.DoesNotContain("'chip 3'", m2, StringComparison.Ordinal);
        Assert.Equal(0, Count(m2, "cap 1'"));
    }

    [Fact]
    public void A_stack_keeps_the_wraparound_lands()
    {
        Footprint stack = Nominal(E6());
        Footprint single = Nominal(E6("""{ "dielectric": "polymer" }"""));
        Assert.Equal(single.Pads.Select(p => (p.Centre, p.Width, p.Height)), stack.Pads.Select(p => (p.Centre, p.Width, p.Height)));
    }

    [Fact]
    public void A_notch_needs_l_shaped_plates_both_sizes_and_room()
    {
        Refused(Case7343("""{ "terminations": "plated-cap" }""", 1.1, 0.35), "package.dims.B");
        Refused(Case7343("""{ "terminations": "l-shape" }""", 1.1), "package.dims.D");
        Refused(Case7343("""{ "terminations": "l-shape" }""", 2.5, 0.35), "package.dims.B");
        Refused(Case7343("""{ "terminations": "l-shape" }""", 1.1, 1.3), "package.dims.B");
    }

    [Fact]
    public void A_stack_needs_chips_its_own_frames_and_no_centre_terminal()
    {
        Refused(E6("""{ "rows": 0 }"""), "package.params.rows");
        Refused(E6("""{ "rows": 2, "terminations": "l-shape" }"""), "package.params.terminations");
        Refused(Case7343("""{ "chips": "plain" }"""), "package.params.chips");

        PackageDefinition centre = E6("""{ "rows": 2 }""");
        centre.ExposedPads = [new ExposedPadDefinition { Width = 1.0, Height = 1.0 }];
        Refused(centre, "package.exposedPads");
    }
}
