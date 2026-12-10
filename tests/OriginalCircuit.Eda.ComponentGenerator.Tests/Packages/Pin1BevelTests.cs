using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A dual-row body's bevelled pin-1 edge (package.body.pin1Bevel) and the dot left off
/// (pin1Dot: false), as NXP marks SOT96-1 (SO8, JEDEC MS-012): a 45 degree bevel along the top
/// edge over pins 1-4, no dot (request 20261211-0200).
/// </summary>
public class Pin1BevelTests
{
    private static PackageDefinition Sot96(BodyOptions? body = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("soic", new()
        {
            ["D"] = Dimension.Range(4.8, 5.0), ["E1"] = Dimension.Range(3.8, 4.0), ["E"] = Dimension.Range(5.8, 6.2), ["A"] = new Dimension(null, 1.75, 1.75),
            ["A1"] = Dimension.Range(0.10, 0.25), ["e"] = 1.27, ["b"] = Dimension.Range(0.36, 0.49), ["c"] = Dimension.Range(0.19, 0.25), ["L"] = Dimension.Range(0.4, 1.0),
        }, """{ "pinsPerSide": 4 }""");
        p.Body = body;
        return p;
    }

    [Fact]
    public void The_bevel_and_the_missing_dot_reach_the_body()
    {
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Sot96(), "X", issues)!;
        BodyResult bevel = BodyGenerator.Generate(Sot96(new BodyOptions { Pin1Bevel = 0.25 }), "X", issues)!;
        BodyResult only = BodyGenerator.Generate(Sot96(new BodyOptions { Pin1Bevel = 0.25, Pin1Dot = false }), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, new[] { plain.StepText, bevel.StepText, only.StepText }.Distinct().Count());
        Assert.Equal(8, only.Terminals.Count);
    }

    [Fact]
    public void A_bad_bevel_is_refused_and_other_bodies_warn()
    {
        var issues = new IssueList();
        BodyGenerator.Generate(Sot96(new BodyOptions { Pin1Bevel = 0 }), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.pin1Bevel");

        // One past the middle of the top is the template's to refuse.
        issues = new IssueList();
        Assert.Null(BodyGenerator.Generate(Sot96(new BodyOptions { Pin1Bevel = 3 }), "X", issues));
        Assert.True(issues.HasErrors);

        issues = new IssueList();
        PackageDefinition coil = ChipCoilFamilyTests.Jelf243a();
        coil.Body = new BodyOptions { Pin1Bevel = 0.2, Pin1Dot = false };
        Assert.NotNull(BodyGenerator.Generate(coil, "X", issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1Bevel");
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1Dot");
    }
}
