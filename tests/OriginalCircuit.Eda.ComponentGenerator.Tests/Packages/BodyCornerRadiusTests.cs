using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// body.cornerRadius rounds a dual-row moulding's corners in plan (request 20261219-1800 item 2:
/// Mini-Circuits CD542, a sot-flat-lead); other bodies ignore it with a warning.
/// </summary>
public class BodyCornerRadiusTests
{
    private static (BodyResult? Body, IssueList Issues) Build(PackageDefinition p, double? radius)
    {
        p.Body = radius is null ? null : new BodyOptions { CornerRadius = radius };
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    public static TheoryData<string> Dual => ["sot-flat-lead", "flat-lead", "soic"];

    private static PackageDefinition Sample(string which) => which switch
    {
        "sot-flat-lead" => MouldingShapeTests.FlatSot(""),
        "flat-lead" => FlatLeadFamilyTests.PowerDi5(),
        _ => FamilyGenerationTests.Samples[which](),
    };

    [Theory]
    [MemberData(nameof(Dual))]
    public void A_dual_row_moulding_takes_the_radius(string which)
    {
        (BodyResult? square, _) = Build(Sample(which), null);
        // 0.3: the PowerDI5's draft insets its top 0.16, and a smaller radius fails upstream for now
        // (reported to the STEP library).
        (BodyResult? round, IssueList issues) = Build(Sample(which), 0.3);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.cornerRadius");
        Assert.NotNull(round);
        Assert.Contains(square!.Notes, n => n.StartsWith("assumed corner radius", StringComparison.Ordinal));
        Assert.DoesNotContain(round.Notes, n => n.StartsWith("assumed corner radius", StringComparison.Ordinal));
        Assert.NotEqual(square.StepText, round.StepText);
    }

    [Fact]
    public void A_radius_of_zero_is_an_error()
    {
        (_, IssueList issues) = Build(MouldingShapeTests.FlatSot(""), 0);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.cornerRadius");
    }

    [Fact]
    public void Other_bodies_ignore_it_with_a_warning()
    {
        (BodyResult? plain, _) = Build(FamilyGenerationTests.Samples["sod"](), null);
        (BodyResult? body, IssueList issues) = Build(FamilyGenerationTests.Samples["sod"](), 0.15);
        Assert.Equal(plain!.StepText, body!.StepText);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.cornerRadius");
    }
}
