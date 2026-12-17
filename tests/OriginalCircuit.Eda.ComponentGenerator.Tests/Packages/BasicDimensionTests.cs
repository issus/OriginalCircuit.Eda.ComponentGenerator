using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Basic (boxed) dimensions (request 20261217-0400 item 10, #2070 Skyworks MLPD-6's 1.00 BSC
/// body): exact in the IPC calculation, as a lone value is, but without the no-tolerance warning.
/// </summary>
public class BasicDimensionTests
{
    private static IssueList Describe(Dimension d, Dimension e)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = d, ["E"] = e, ["A"] = Dimension.Range(0.28, 0.35), ["e"] = 0.35,
            ["b"] = Dimension.Tolerance(0.15, 0.05), ["L"] = Dimension.Tolerance(0.175, 0.075),
        }, """{ "pinsPerSide": 3 }""");
        var issues = new IssueList();
        Assert.NotNull(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("dfn")!.Describe(p, issues));
        return issues;
    }

    [Fact]
    public void A_basic_body_size_raises_no_tolerance_warning()
    {
        Assert.Contains(Describe(1.0, 1.0).All, i => i.Path == "package.dims.D");
        IssueList basic = Describe(Dimension.BasicValue(1.0), Dimension.BasicValue(1.0));
        Assert.False(basic.HasErrors, string.Join("; ", basic.All));
        Assert.DoesNotContain(basic.All, i => i.Path is "package.dims.D" or "package.dims.E");
    }

    [Fact]
    public void A_basic_dimension_stays_basic_when_scaled_or_shifted()
    {
        Dimension d = Dimension.BasicValue(1.0);
        Assert.True(d.Scale(2).Basic);
        Assert.True(d.Shift(0.1).Basic);
        Assert.Equal(1.0, d.Min);
        Assert.Equal(1.0, d.Max);
    }

    [Fact]
    public void Basic_is_the_one_value()
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse("""{"package":{"family":"dfn","dims":{"D":{"basic":1.0,"tol":0.05}}}}""", issues));
        Assert.True(issues.HasErrors);
    }
}
