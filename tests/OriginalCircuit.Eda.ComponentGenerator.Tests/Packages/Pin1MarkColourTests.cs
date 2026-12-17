using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The pin-1 mark's colour and the chip array's mark (request 20261217-0400 item 8: Mini-Circuits
/// CD542's white body, Sunlord SLBL's black square).
/// </summary>
public class Pin1MarkColourTests
{
    private static (string Step, IssueList Issues) Step(PackageDefinition p, BodyOptions? body)
    {
        p.Body = body;
        var issues = new IssueList();
        BodyResult result = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (result.StepText, issues);
    }

    private static PackageDefinition Array() => PackageFamilyTests.Package("chip-array", new()
    {
        ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(1.0, 0.1), ["A"] = Dimension.Tolerance(0.45, 0.05), ["e"] = 0.5,
        ["b"] = Dimension.Tolerance(0.3, 0.05), ["L"] = Dimension.Tolerance(0.2, 0.1),
    }, """{ "pinsPerSide": 4 }""");

    [Fact]
    public void A_light_body_gets_a_dark_mark()
    {
        Assert.Contains("white marking", Step(PackageFamilyTests.So14(), null).Step, StringComparison.Ordinal);
        string light = Step(PackageFamilyTests.So14(), new BodyOptions { Colour = "#E8E8E0" }).Step;
        Assert.Contains("dark marking", light, StringComparison.Ordinal);
        Assert.DoesNotContain("white marking", light, StringComparison.Ordinal);

        // A dark body keeps the white mark.
        Assert.Contains("white marking", Step(PackageFamilyTests.So14(), new BodyOptions { Colour = "#303030" }).Step, StringComparison.Ordinal);
    }

    [Fact]
    public void The_mark_takes_its_given_colour()
    {
        string red = Step(PackageFamilyTests.So14(), new BodyOptions { Colour = "#E8E8E0", Pin1DotColour = "#C00000" }).Step;
        Assert.Contains("pin-1 mark", red, StringComparison.Ordinal);
        Assert.DoesNotContain("dark marking", red, StringComparison.Ordinal);

        var issues = new IssueList();
        PackageDefinition p = PackageFamilyTests.So14();
        p.Body = new BodyOptions { Pin1DotColour = "red" };
        BodyGenerator.Generate(p, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.pin1DotColour");
    }

    [Fact]
    public void A_chip_array_is_marked_only_when_asked()
    {
        string plain = Step(Array(), null).Step;
        string dot = Step(Array(), new BodyOptions { Pin1Dot = true }).Step;
        string square = Step(Array(), new BodyOptions { Pin1Mark = Pin1MarkShape.Square }).Step;
        string sized = Step(Array(), new BodyOptions { Pin1Mark = Pin1MarkShape.Square, Pin1MarkDiameter = 0.2 }).Step;
        Assert.DoesNotContain("white marking", plain, StringComparison.Ordinal);
        Assert.Contains("white marking", dot, StringComparison.Ordinal);
        Assert.Contains("white marking", square, StringComparison.Ordinal);
        Assert.Equal(4, new[] { plain, dot, square, sized }.Distinct().Count());
    }

    [Fact]
    public void Pin1_mark_shape_is_for_chip_arrays()
    {
        (_, IssueList issues) = Step(PackageFamilyTests.So14(), new BodyOptions { Pin1Mark = Pin1MarkShape.Square });
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1Mark");
    }
}
