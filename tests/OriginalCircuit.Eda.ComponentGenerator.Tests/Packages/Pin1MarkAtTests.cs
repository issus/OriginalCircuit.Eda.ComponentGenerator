using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// body.pin1MarkAt moves the pin-1 mark off its corner (request 20261219-1600 item 3: TTM Xinger's
/// marker in the middle of a short side) on the lga, no-lead and dual-row bodies; elsewhere it is
/// ignored with a warning, and a mark off the top is an error.
/// </summary>
public class Pin1MarkAtTests
{
    private static (string? Step, IssueList Issues) Build(string sample, PointDefinition? at)
    {
        PackageDefinition p = FamilyGenerationTests.Samples[sample]();
        p.Body = at is null ? null : new BodyOptions { Pin1MarkAt = at };
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues)?.StepText, issues);
    }

    [Theory]
    [InlineData("lga", -1.0, 0.0)]
    [InlineData("soic", 0.0, 0.0)]
    public void The_mark_moves(string sample, double x, double y)
    {
        (string? corner, _) = Build(sample, null);
        (string? moved, IssueList issues) = Build(sample, new PointDefinition { X = x, Y = y });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.pin1MarkAt");
        Assert.NotNull(moved);
        Assert.NotEqual(corner, moved);
    }

    [Fact]
    public void A_mark_off_the_top_is_an_error()
    {
        (string? step, IssueList issues) = Build("lga", new PointDefinition { X = -1.6, Y = 0 });
        Assert.Null(step);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package");
    }

    [Fact]
    public void Other_bodies_ignore_it_with_a_warning()
    {
        (string? plain, _) = Build("sod", null);
        (string? step, IssueList issues) = Build("sod", new PointDefinition { X = 0, Y = 0 });
        Assert.Equal(plain, step);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1MarkAt");
    }
}
