using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// No-lead body shapes: a punched body's chamfered corners and a lid on a base flush with the lead
/// frame (request 20261219-2230: TI RTK VQFN-20), and rounded inner terminal ends (20261222-0130
/// item 2: ST UDFN-6, pins 2-6 rounded).
/// </summary>
public class PunchedNoLeadTests
{
    private static PackageDefinition Qfn() => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = 3.0, ["E"] = 3.0, ["A"] = Dimension.Range(0.80, 0.90), ["e"] = 0.5, ["b"] = Dimension.Range(0.20, 0.30), ["L"] = Dimension.Range(0.30, 0.50),
    }, """{ "nd": 3, "ne": 3 }""");

    private static PackageDefinition Udfn6(bool rounded)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(1.45, 0.05), ["E"] = Dimension.Tolerance(1.0, 0.05), ["A"] = Dimension.Range(0.45, 0.55),
        });
        TerminalDefinition T(TerminalSide side, double offset, bool round) => new()
        {
            Side = side, Offset = offset, Width = Dimension.Range(0.15, 0.25), Length = Dimension.Range(0.30, 0.40), RoundedEnd = round ? true : null,
        };
        p.Terminals =
        [
            T(TerminalSide.Left, 0.5, false), T(TerminalSide.Left, 0, rounded), T(TerminalSide.Left, -0.5, rounded),
            T(TerminalSide.Right, -0.5, rounded), T(TerminalSide.Right, 0, rounded), T(TerminalSide.Right, 0.5, rounded),
        ];
        return p;
    }

    private static (string? Step, IssueList Issues) Build(PackageDefinition p)
    {
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues)?.StepText, issues);
    }

    private static void Clean(IssueList issues)
    {
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void A_punched_body_chamfers_its_corners()
    {
        (string? square, _) = Build(Qfn());
        PackageDefinition p = Qfn();
        p.Body = new BodyOptions { CornerChamfer = 0.2 };
        (string? cut, IssueList issues) = Build(p);
        Clean(issues);
        Assert.NotEqual(square, cut);
    }

    [Fact]
    public void Other_bodies_ignore_the_chamfer_with_a_warning()
    {
        PackageDefinition p = PackageFamilyTests.So14();
        p.Body = new BodyOptions { CornerChamfer = 0.2 };
        (_, IssueList issues) = Build(p);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.cornerChamfer");
    }

    [Fact]
    public void A_lid_may_stand_on_a_base_flush_with_the_lead_frame()
    {
        PackageDefinition p = MouldingShapeTests.Lidded("");
        p.Dims["A3"] = 0.2;
        p.Dims["Ab"] = 0.2;
        var issues = new IssueList();
        Assert.NotNull(PackageFamilyTests.Describe(p, issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        (string? step, IssueList built) = Build(p);
        Assert.False(built.HasErrors, string.Join("; ", built.All));
        Assert.NotNull(step);
    }

    [Fact]
    public void Placed_terminals_take_rounded_inner_ends()
    {
        (string? square, IssueList plain) = Build(Udfn6(false));
        (string? round, IssueList issues) = Build(Udfn6(true));
        Clean(plain);
        Clean(issues);
        Assert.NotEqual(square, round);
    }
}
