using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A soic or sop's body thickness A2 (request 20261221-2000 item 6, ST SCLT3-8B HTSSOP-38: A 1.2
/// maximum, A2 0.8 to 1.05): without A1 it gives the standoff A - A2.
/// </summary>
public class SopBodyThicknessTests
{
    private static PackageDefinition Htssop(Dimension? a1, Dimension a2) => PackageFamilyTests.Package("sop", new Dictionary<string, Dimension>
    {
        ["D"] = Dimension.Range(9.6, 9.8), ["E1"] = Dimension.Range(4.3, 4.5), ["E"] = Dimension.Range(6.2, 6.6),
        ["A"] = Dimension.Exact(1.2), ["e"] = 0.5, ["b"] = Dimension.Range(0.17, 0.27), ["L"] = Dimension.Range(0.45, 0.75),
        ["A2"] = a2,
    }.Concat(a1 is { } d ? [new KeyValuePair<string, Dimension>("A1", d)] : []).ToDictionary(), """{ "pinsPerSide": 19 }""");

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("sop")!.Describe(p, issues), issues);
    }

    [Fact]
    public void Without_A1_the_standoff_is_A_less_A2()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Htssop(null, Dimension.Range(0.8, 1.05)));
        Assert.False(issues.HasErrors, string.Join("\n", issues.All));
        Assert.Equal(0.15, g!.Standoff, 6);
    }

    [Fact]
    public void A1_and_A2_must_fit_under_A()
    {
        (_, IssueList issues) = Describe(Htssop(Dimension.Range(0.2, 0.3), Dimension.Range(0.8, 1.05)));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.A2");
    }
}
