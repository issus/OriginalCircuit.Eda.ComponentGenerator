using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// package.body.pin1MarkDiameter sizes the pin-1 dot on the bodies that draw one: Skyworks
/// Si5344's QFN-44 laser mark is 1.4 mm (datasheet p.55), against the template's smaller default.
/// </summary>
public class Pin1MarkTests
{
    private static PackageDefinition Qfn(double? mark)
    {
        PackageDefinition p = PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(7.0, 0.1), ["E"] = Dimension.Tolerance(7.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9), ["A1"] = Dimension.Range(0, 0.05),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        }, """{ "nd": 11, "ne": 11 }""");
        p.Body = mark is double d ? new BodyOptions { Pin1MarkDiameter = d } : null;
        return p;
    }

    [Fact]
    public void A_given_pin_1_mark_is_drawn_at_its_size()
    {
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Qfn(null), "X", issues)!;
        BodyResult marked = BodyGenerator.Generate(Qfn(1.4), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(plain.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
        Assert.DoesNotContain(marked.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
        Assert.NotEqual(plain.StepText, marked.StepText);
    }

    [Fact]
    public void A_body_without_a_dot_warns_and_a_bad_size_is_refused()
    {
        var issues = new IssueList();
        PackageDefinition coil = ChipCoilFamilyTests.Jelf243a();
        coil.Body = new BodyOptions { Pin1MarkDiameter = 0.5 };
        Assert.NotNull(BodyGenerator.Generate(coil, "X", issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1MarkDiameter");

        BodyGenerator.Generate(Qfn(-1), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.pin1MarkDiameter");
    }
}
