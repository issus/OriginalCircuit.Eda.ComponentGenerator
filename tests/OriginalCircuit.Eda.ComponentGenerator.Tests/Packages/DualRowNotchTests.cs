using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A dual-row body's end notch (request 20261221-1900 item 3: Allegro MA/LA SOIC-16W, an R0.76
/// notch at the pin-1 end).
/// </summary>
public class DualRowNotchTests
{
    private static (string? Step, IssueList Issues) Build(BodyOptions? body)
    {
        PackageDefinition p = PackageFamilyTests.So14();
        p.Body = body;
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues)?.StepText, issues);
    }

    [Fact]
    public void A_notch_is_cut_on_request_and_sized()
    {
        (string? plain, _) = Build(null);
        (string? notched, IssueList issues) = Build(new BodyOptions { Pin1Notch = true });
        (string? sized, IssueList sizedIssues) = Build(new BodyOptions { Pin1NotchDiameter = 1.52, Pin1Dot = false });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.False(sizedIssues.HasErrors, string.Join("; ", sizedIssues.All));
        Assert.DoesNotContain(issues.All.Concat(sizedIssues.All), i => i.Severity == IssueSeverity.Warning);
        Assert.NotEqual(plain, notched);
        Assert.NotEqual(notched, sized);
    }

    [Fact]
    public void Pin1Notch_false_keeps_a_sized_notch_off()
    {
        (string? plain, _) = Build(null);
        (string? off, _) = Build(new BodyOptions { Pin1Notch = false, Pin1NotchDiameter = 1.0 });
        Assert.Equal(plain, off);
    }

    [Fact]
    public void A_notch_too_wide_for_the_end_is_an_error()
    {
        (_, IssueList issues) = Build(new BodyOptions { Pin1NotchDiameter = 3.0 });
        Assert.True(issues.HasErrors);
    }

    [Fact]
    public void Other_bodies_ignore_the_notch_diameter_with_a_warning()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64();
        p.Body = new BodyOptions { Pin1NotchDiameter = 0.3 };
        var issues = new IssueList();
        _ = BodyGenerator.Generate(p, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1NotchDiameter");
    }
}
