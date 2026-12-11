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
}
