using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A DIP's pin-1 mark (request 20261219-1000: Vishay 83825 and 83833 DIP-6/DIP-8 show a round
/// pin-1 dot and no end notch): pin1Dot gives a moulded dimple in place of the notch, and pin1Notch
/// sets the notch on its own. The default body keeps its notch alone.
/// </summary>
public class DipPin1MarkTests
{
    private static (string Step, IssueList Issues) Build(BodyOptions? body)
    {
        PackageDefinition p = DipFamilyTests.Pdip8();
        p.Body = body;
        var issues = new IssueList();
        BodyResult result = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (result.StepText, issues);
    }

    [Fact]
    public void The_default_body_has_its_notch()
    {
        Assert.Equal(Build(new BodyOptions { Pin1Notch = true }).Step, Build(null).Step);
        Assert.NotEqual(Build(new BodyOptions { Pin1Notch = false }).Step, Build(null).Step);
    }

    [Fact]
    public void A_pin_1_dot_replaces_the_notch_with_a_dimple()
    {
        (string plain, _) = Build(null);
        (string dot, IssueList issues) = Build(new BodyOptions { Pin1Dot = true });
        Assert.NotEqual(plain, dot);
        Assert.Equal(Build(new BodyOptions { Pin1Dot = true, Pin1Notch = false }).Step, dot);
        Assert.DoesNotContain(issues.All, i => i.Path.StartsWith("package.body", StringComparison.Ordinal));

        // A mark diameter alone asks for the dimple too.
        (string sized, _) = Build(new BodyOptions { Pin1MarkDiameter = 1.2 });
        Assert.Equal(Build(new BodyOptions { Pin1MarkDiameter = 1.2, Pin1Notch = false }).Step, sized);
        Assert.NotEqual(dot, sized);
    }

    [Fact]
    public void Pin1Notch_sets_the_notch_either_way()
    {
        (string both, _) = Build(new BodyOptions { Pin1Dot = true, Pin1Notch = true });
        Assert.NotEqual(Build(new BodyOptions { Pin1Dot = true }).Step, both);
        Assert.NotEqual(Build(null).Step, both);
    }

    [Fact]
    public void Other_bodies_warn_about_pin1Notch()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64(); // a dual-row body takes the notch (request 20261221-1900)
        p.Body = new BodyOptions { Pin1Notch = false };
        var issues = new IssueList();
        BodyGenerator.Generate(p, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1Notch");
    }
}
