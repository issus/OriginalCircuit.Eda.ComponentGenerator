using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Terminals pulled back from the body edge (L1): TI's RER0016A 16-TQFN, 3 x 3, its terminals
/// (L 0.35/0.40/0.45) ending 0.1 mm inside the body outline. The lands' toe is taken from the
/// terminals' real outer ends, and the body draws them set in.
/// </summary>
public class PullBackTests
{
    private static PackageDefinition Rer0016A(bool pulledBack = true)
    {
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Tolerance(3.0, 0.1), ["E"] = Dimension.Tolerance(3.0, 0.1), ["A"] = Dimension.Range(0.7, 0.8), ["A1"] = Dimension.Range(0, 0.05),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.35, 0.45),
            ["D2"] = Dimension.Tolerance(1.68, 0.1), ["E2"] = Dimension.Tolerance(1.68, 0.1),
        };
        if (pulledBack)
        {
            dims["L1"] = 0.1;
        }

        return PackageFamilyTests.Package("qfn", dims, """{ "nd": 4, "ne": 4 }""");
    }

    private static Footprint Nominal(PackageDefinition p, IssueList issues) =>
        FootprintGenerator.Generate(PackageFamilies.Find("qfn")!.Describe(p, issues)!, "X", null, Rotation.None, new StyleProfile(), issues)
            .Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);

    [Fact]
    public void The_lands_toe_is_taken_from_the_terminals_outer_ends()
    {
        var issues = new IssueList();
        Footprint flush = Nominal(Rer0016A(pulledBack: false), issues);
        Footprint pulled = Nominal(Rer0016A(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path.EndsWith("dims.L1", StringComparison.Ordinal));

        // Pin 1, on the left: its outer edge comes in by the pull-back, its inner edge stays.
        Rect2 a = flush.Pads.Single(p => p.Designator == "1").Bounds, b = pulled.Pads.Single(p => p.Designator == "1").Bounds;
        Assert.Equal(a.Min.X + 0.1, b.Min.X, 2);
        Assert.Equal(a.Max.X, b.Max.X, 2);
    }

    [Fact]
    public void The_body_draws_the_terminals_set_in_and_on_their_lands()
    {
        var issues = new IssueList();
        BodyResult flush = BodyGenerator.Generate(Rer0016A(pulledBack: false), "X", issues)!;
        BodyResult pulled = BodyGenerator.Generate(Rer0016A(), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(flush.StepText, pulled.StepText);

        Footprint n = Nominal(Rer0016A(), issues);
        Assert.All(pulled.Terminals.Where(t => t.Name != "17"), t => Assert.Contains(n.Pads, x => x.Bounds.Contains(new Vec2(t.X, t.Y), 1e-3)));
    }

    [Fact]
    public void A_pull_back_must_leave_the_terminals_inside_the_body()
    {
        var issues = new IssueList();
        PackageDefinition p = Rer0016A();
        p.Dims["L1"] = 1.2;
        Assert.Null(PackageFamilies.Find("qfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith("dims.L1", StringComparison.Ordinal));
    }
}
