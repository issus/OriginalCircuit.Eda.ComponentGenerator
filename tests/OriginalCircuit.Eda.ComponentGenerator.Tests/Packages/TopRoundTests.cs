using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>package.body.topRound (request 20261217-1530): a filleted top edge on gull-wing and DIP bodies.</summary>
public class TopRoundTests
{
    private static (BodyResult? Body, IssueList Issues) Build(PackageDefinition p, double? round)
    {
        p.Body = round is null ? null : new BodyOptions { TopRound = round };
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    [Fact]
    public void A_gull_wing_body_takes_its_top_round()
    {
        (BodyResult? plain, IssueList a) = Build(PackageFamilyTests.So14(), null);
        (BodyResult? round, IssueList b) = Build(PackageFamilyTests.So14(), 0.2);
        Assert.False(a.HasErrors || b.HasErrors, string.Join("; ", a.All.Concat(b.All)));
        Assert.NotEqual(plain!.StepText, round!.StepText);
        Assert.DoesNotContain(b.All, i => i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_body_without_one_warns()
    {
        PackageDefinition qfn = PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(4.0, 0.1), ["E"] = Dimension.Tolerance(4.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        }, """{ "nd": 5, "ne": 5 }""");
        (_, IssueList issues) = Build(qfn, 0.1);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_round_must_be_positive()
    {
        (_, IssueList issues) = Build(PackageFamilyTests.So14(), 0);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.topRound");
    }
}
