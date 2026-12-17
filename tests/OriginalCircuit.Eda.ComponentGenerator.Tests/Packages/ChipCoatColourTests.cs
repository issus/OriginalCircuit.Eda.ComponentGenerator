using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Core;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A chip resistor's protective coat takes body.colour (request 20261217-1700: KOA SG73P and SG73S
/// are dark green); black by default. The alumina substrate keeps its colour.
/// </summary>
public class ChipCoatColourTests
{
    private static string Step(BodyOptions? body)
    {
        PackageDefinition p = ChipFamilyTests.Resistor0603();
        p.Body = body;
        var issues = new IssueList();
        BodyResult result = BodyGenerator.Generate(p, "R", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return result.StepText;
    }

    [Fact]
    public void The_coat_takes_the_body_colour()
    {
        string plain = Step(null);
        Assert.Contains("black overcoat", plain, StringComparison.Ordinal);

        string green = Step(new BodyOptions { Colour = "#1F4D2B" });
        Assert.DoesNotContain("black overcoat", green, StringComparison.Ordinal);
        Assert.Contains("alumina", green, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("0.12156", green, StringComparison.Ordinal); // 0x1F / 255, the coat's red
    }
}
