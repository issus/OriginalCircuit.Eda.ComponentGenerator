using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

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
}
