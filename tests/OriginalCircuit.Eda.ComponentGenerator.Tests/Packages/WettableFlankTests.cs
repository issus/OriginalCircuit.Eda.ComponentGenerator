using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A flat no-lead body's wettable-flank step and corner-lead chamfer (package.body), as Skyworks
/// draws SKY62101A-A-GFR's QFN-56 8 x 8: step-cut terminals and a 0.17 x 45 degree chamfer on the
/// corner leads. The land pattern is unaffected.
/// </summary>
public class WettableFlankTests
{
    private static PackageDefinition Qfn56(BodyOptions? body = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(8.0, 0.1), ["E"] = Dimension.Tolerance(8.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9), ["A1"] = Dimension.Range(0, 0.05),
            ["A3"] = 0.2, ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        }, """{ "nd": 14, "ne": 14 }""");
        p.Body = body;
        return p;
    }

    [Fact]
    public void The_step_and_the_chamfer_reach_the_body()
    {
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Qfn56(), "X", issues)!;
        BodyResult flank = BodyGenerator.Generate(Qfn56(new BodyOptions { WettableFlank = new WettableFlank { Depth = 0.1 } }), "X", issues)!;
        BodyResult chamfer = BodyGenerator.Generate(Qfn56(new BodyOptions { CornerLeadChamfer = 0.17 }), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain.StepText, flank.StepText);
        Assert.NotEqual(plain.StepText, chamfer.StepText);
        Assert.Contains(flank.Notes, n => n.StartsWith("assumed wettable flank height = 0.1", StringComparison.Ordinal));
        Assert.Equal(56, flank.Terminals.Count);
    }

    [Fact]
    public void Bad_values_are_refused_and_other_bodies_warn()
    {
        var issues = new IssueList();
        BodyGenerator.Generate(Qfn56(new BodyOptions { WettableFlank = new WettableFlank { Depth = 0 } }), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.wettableFlank.depth");

        issues = new IssueList();
        BodyGenerator.Generate(Qfn56(new BodyOptions { CornerLeadChamfer = -0.1 }), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.cornerLeadChamfer");

        // A step as deep as the terminal's run is the template's to refuse.
        issues = new IssueList();
        Assert.Null(BodyGenerator.Generate(Qfn56(new BodyOptions { WettableFlank = new WettableFlank { Depth = 0.6 } }), "X", issues));
        Assert.True(issues.HasErrors);

        issues = new IssueList();
        PackageDefinition coil = ChipCoilFamilyTests.Jelf243a();
        coil.Body = new BodyOptions { CornerLeadChamfer = 0.1 };
        Assert.NotNull(BodyGenerator.Generate(coil, "X", issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.cornerLeadChamfer");
    }
}
