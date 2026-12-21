using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The bga body's options: pin1MarkAt (request 20261221-2345: ST WLCSP-8's dot on the left edge
/// level with row C), topRound on a moulded cap (20261221-2330 item 2), and a wafer-level die's
/// backside coating A3 (20261221-2300 item 1: Renesas CS16-11A, A3 REF).
/// </summary>
public class BgaBodyOptionTests
{
    private const string Wafer = """{ "rows": 8, "columns": 8, "kind": "wafer-level" }""";

    private static (BodyResult? Body, IssueList Issues) Build(PackageDefinition p)
    {
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void The_mark_moves(bool wafer)
    {
        PackageDefinition Make() => wafer ? BgaFamilyTests.Ufbga64(Wafer) : BgaFamilyTests.Ufbga64();
        (BodyResult? corner, _) = Build(Make());
        PackageDefinition p = Make();
        p.Body = new BodyOptions { Pin1MarkAt = new PointDefinition { X = -1.8, Y = 0.75 } };
        (BodyResult? moved, IssueList issues) = Build(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.pin1MarkAt");
        Assert.NotEqual(corner!.StepText, moved!.StepText);
    }

    [Fact]
    public void A_moulded_cap_takes_the_top_round_and_a_die_does_not()
    {
        (BodyResult? square, _) = Build(BgaFamilyTests.Ufbga64());
        PackageDefinition p = BgaFamilyTests.Ufbga64();
        p.Body = new BodyOptions { TopRound = 0.05 };
        (BodyResult? round, IssueList issues) = Build(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
        Assert.NotEqual(square!.StepText, round!.StepText);

        PackageDefinition die = BgaFamilyTests.Ufbga64(Wafer);
        die.Body = new BodyOptions { TopRound = 0.05 };
        (_, IssueList dieIssues) = Build(die);
        Assert.Contains(dieIssues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_wafer_level_coating_tops_the_die_up_to_A()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64(Wafer);
        p.Dims["A1"] = 0.18;
        p.Dims["A2"] = 0.39;
        p.Dims["A3"] = 0.03;
        var issues = new IssueList();
        Assert.NotNull(new BgaFamily().Describe(p, issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        (BodyResult? body, IssueList built) = Build(p);
        Assert.False(built.HasErrors, string.Join("; ", built.All));
        Assert.DoesNotContain(built.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(0.6, body!.Height, 3);
        Assert.Contains("'coating'", body.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_coating_past_A_is_an_error()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64(Wafer);
        p.Dims["A1"] = 0.18;
        p.Dims["A2"] = 0.39;
        p.Dims["A3"] = 0.1;
        var issues = new IssueList();
        _ = new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.A3");
    }
}
