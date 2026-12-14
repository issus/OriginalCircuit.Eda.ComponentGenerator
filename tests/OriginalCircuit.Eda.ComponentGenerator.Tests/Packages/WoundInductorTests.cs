using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>The wound-inductor family's terminations, set apart from its body style (request 20261212-0030).</summary>
public class WoundInductorTests
{
    /// <summary>Bourns SRN6045 (datasheet REV. 01/20 p.1): a semi-shielded drum with bottom-only terminals.</summary>
    private static PackageDefinition Srn6045(string parameters) => PackageFamilyTests.Package("wound-inductor", new()
    {
        ["L"] = Dimension.Tolerance(6.0, 0.2), ["W"] = Dimension.Tolerance(6.0, 0.2), ["H"] = new Dimension(null, null, 4.5),
        ["b"] = Dimension.Tolerance(6.0, 0.2), ["T"] = Dimension.Tolerance(1.75, 0.1),
    }, parameters);

    [Theory]
    [InlineData("{}", LeadType.Chip)]
    [InlineData("""{ "style": "unshielded" }""", LeadType.BottomOnly)]
    [InlineData("""{ "terminations": "bottom-only" }""", LeadType.BottomOnly)]
    [InlineData("""{ "style": "unshielded", "terminations": "wraparound" }""", LeadType.Chip)]
    public void Terminations_default_from_the_style_and_can_be_set_apart(string parameters, LeadType expected)
    {
        PackageGeometry g = PackageFamilyTests.Describe(Srn6045(parameters));
        Assert.All(g.Rows, r => Assert.Equal(expected, r.LeadType));
    }

    private const string Srn = """{ "style": "semi-shielded" }""";

    private static PackageDefinition Srn6045Shaped()
    {
        PackageDefinition p = Srn6045(Srn);
        p.Dims["R"] = 3.4;
        p.Dims["H1"] = 1.35;
        p.Dims["H2"] = 0.99;
        p.Dims["S"] = 1.4;
        p.Dims["S1"] = 0.3;
        return p;
    }

    [Fact]
    public void A_semi_shielded_drum_has_bottom_only_terminals_and_its_own_body()
    {
        PackageGeometry g = PackageFamilyTests.Describe(Srn6045Shaped());
        Assert.All(g.Rows, r => Assert.Equal(LeadType.BottomOnly, r.LeadType));

        foreach (PackageDefinition p in new[] { Srn6045(Srn), Srn6045Shaped() })
        {
            var issues = new IssueList();
            BodyResult? body = BodyGenerator.Generate(p, "X", issues);
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            Assert.True(body is not null, string.Join("; ", issues.All));
            Assert.Equal(["1", "2"], body!.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
        }
    }

    [Theory]
    [InlineData(Srn, "R", 3.0)]
    [InlineData(Srn, "R", 4.3)]
    [InlineData(Srn, "H1", 3.6)]
    [InlineData(Srn, "S1", 0.3)]
    [InlineData("""{ "style": "shielded" }""", "R", 3.4)]
    public void Wrong_semi_shielded_dims_are_refused(string parameters, string name, double value)
    {
        PackageDefinition p = Srn6045(parameters);
        p.Dims[name] = value;
        var issues = new IssueList();
        PackageFamilies.Find("wound-inductor")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{name}");
    }

    /// <summary>
    /// An ABRACON ASPI-0315FS-like drum (request 20261214-1800): a 3.0 square bottom flange, a 2.6
    /// square top one, and square notches at the flange corners where the wire leaves.
    /// </summary>
    private static PackageDefinition Aspi0315(string parameters = Srn)
    {
        PackageDefinition p = PackageFamilyTests.Package("wound-inductor", new()
        {
            ["L"] = Dimension.Tolerance(3.0, 0.2), ["W"] = Dimension.Tolerance(3.0, 0.2), ["H"] = new Dimension(null, null, 1.5),
            ["b"] = Dimension.Tolerance(1.2, 0.1), ["T"] = Dimension.Tolerance(0.8, 0.1),
            ["L2"] = 2.6, ["W2"] = 2.6, ["N"] = 0.5, ["N1"] = 0.4,
        }, parameters);
        return p;
    }

    [Fact]
    public void Corner_notches_and_a_smaller_top_flange_shape_the_semi_shielded_body()
    {
        string Step(PackageDefinition p)
        {
            var issues = new IssueList();
            BodyResult? body = BodyGenerator.Generate(p, "X", issues);
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            return body!.StepText;
        }

        PackageDefinition plain = Aspi0315();
        foreach (string name in new[] { "L2", "W2", "N", "N1" })
        {
            plain.Dims.Remove(name);
        }

        string shaped = Step(Aspi0315());
        Assert.NotEqual(Step(plain), shaped);
    }

    [Theory]
    [InlineData("L2", 3.2, "package.dims.L2")]
    [InlineData("N1only", 0.4, "package.dims.N1")]
    [InlineData("N", 1.4, "package.dims.N")]
    public void Notches_and_top_flanges_that_cannot_be_drawn_are_refused(string name, double value, string path)
    {
        PackageDefinition p = Aspi0315();
        if (name == "N1only")
        {
            p.Dims.Remove("N");
        }
        else
        {
            p.Dims[name] = value;
        }

        var issues = new IssueList();
        PackageFamilies.Find("wound-inductor")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_bottom_flange_notch_over_full_width_terminals_is_refused_unless_only_the_top_is_notched()
    {
        PackageDefinition p = Srn6045(Srn);
        p.Dims["N"] = 0.8;
        var issues = new IssueList();
        PackageFamilies.Find("wound-inductor")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.N");

        PackageDefinition top = Srn6045("""{ "style": "semi-shielded", "notchFlanges": "top" }""");
        top.Dims["N"] = 0.8;
        var ok = new IssueList();
        Assert.NotNull(PackageFamilies.Find("wound-inductor")!.Describe(top, ok));
        Assert.False(ok.HasErrors, string.Join("; ", ok.All));
    }

    [Fact]
    public void Notches_and_top_flanges_belong_to_the_semi_shielded_style()
    {
        PackageDefinition p = Aspi0315("{}");
        var issues = new IssueList();
        PackageFamilies.Find("wound-inductor")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L2");
    }
}
