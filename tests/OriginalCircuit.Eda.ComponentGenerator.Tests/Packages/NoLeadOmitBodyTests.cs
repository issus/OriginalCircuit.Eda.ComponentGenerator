using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// No-lead packages with empty lead places get a 3D body: the filled places go to the STEP
/// template as placed terminals, numbered and placed as the footprint has them.
/// </summary>
public class NoLeadOmitBodyTests
{
    /// <summary>A 4 × 5 mm QFN shaped like ST's STDRIVEG610 (DS14546): no terminals on the top side and the ends of the bottom and right rows empty.</summary>
    private static PackageDefinition Qfn() => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Tolerance(5, 0.1), ["E"] = Dimension.Tolerance(4, 0.1), ["A"] = Dimension.Range(0.927, 1.047), ["A1"] = Dimension.Range(0, 0.05),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
    }, """{ "nd": 8, "ne": 6, "omit": [9, 14, 15, 22, 23, 24, 25, 26, 27, 28] }""");

    private static PackageDefinition Dfn() => PackageFamilyTests.Package("dfn", new()
    {
        ["D"] = Dimension.Tolerance(3, 0.1), ["E"] = Dimension.Tolerance(3, 0.1), ["A"] = Dimension.Range(0.7, 0.8),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
    }, """{ "pinsPerSide": 5, "omit": [3, 8] }""");

    [Theory]
    [InlineData("qfn", 18)]
    [InlineData("dfn", 8)]
    public void Each_filled_place_is_a_body_terminal_where_the_footprint_puts_its_lead(string family, int leads)
    {
        PackageDefinition package = family == "qfn" ? Qfn() : Dfn();
        PackageGeometry geometry = PackageFamilyTests.Describe(package);
        Assert.Equal(leads, geometry.AllLeads.Count());

        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(package, family.ToUpperInvariant(), issues));
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        Assert.Equal(leads, body.Terminals.Count);

        foreach ((LeadRow row, Lead lead) in geometry.AllLeads)
        {
            BodyTerminal t = Assert.Single(body.Terminals, t => t.Name == lead.Designator);
            (double along, double across) = row.Side is PackageSide.Left or PackageSide.Right ? (t.Y, t.X) : (t.X, t.Y);
            Assert.Equal(lead.Offset, along, 3);
            double sign = row.Side is PackageSide.Left or PackageSide.Bottom ? -1 : 1;
            Assert.True(sign * across > 0, $"pin {lead.Designator} is on the {row.Side} side");
        }
    }
}
