using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Panasonic SP-Cap GX-L: a 7343-19 polymer chip with a centre cathode terminal under the body,
/// given as an exposed pad. The 3D body draws it as its third terminal.
/// </summary>
public class MouldedCapacitorCentreTerminalTests
{
    private static PackageDefinition GxL(params ExposedPadDefinition[] pads)
    {
        PackageDefinition p = PackageFamilyTests.Package("moulded-capacitor", new()
        {
            ["L"] = Dimension.Tolerance(7.3, 0.2), ["W"] = Dimension.Tolerance(4.3, 0.2), ["H"] = Dimension.Tolerance(1.8, 0.1),
            ["F"] = Dimension.Tolerance(2.4, 0.1), ["S"] = Dimension.Tolerance(1.3, 0.2),
        }, """{ "dielectric": "polymer", "terminations": "bottom-only" }""");
        p.ExposedPads = [.. pads];
        return p;
    }

    private static ExposedPadDefinition Centre(double x = 0, double y = 0) =>
        new() { Width = Dimension.Tolerance(0.8, 0.1), Height = Dimension.Tolerance(2.4, 0.1), X = x, Y = y };

    [Fact]
    public void The_body_draws_the_centre_terminal_as_pin_3()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(GxL(Centre(x: 0.2)), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        BodyTerminal three = Assert.Single(body.Terminals, t => t.Name == "3");
        Assert.Equal(0.2, three.X, 3);
        Assert.Equal(0, three.Y, 3);
        Assert.DoesNotContain(BodyGenerator.Generate(GxL(), "X", issues)!.Terminals, t => t.Name == "3");
    }

    [Fact]
    public void A_pad_off_the_axis_is_not_drawn_and_says_so()
    {
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("moulded-capacitor")!.Describe(GxL(Centre(y: 0.5)), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "package.exposedPads");
        Assert.DoesNotContain(BodyGenerator.Generate(GxL(Centre(y: 0.5)), "X", issues)!.Terminals, t => t.Name == "3");
    }
}
