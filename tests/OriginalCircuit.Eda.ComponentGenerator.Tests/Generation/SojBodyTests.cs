using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// SOJ bodies (request 20261221-2330 item 1, STEP 2e25c97): J leads curled in under the body, each
/// terminal's contact under its curl, inside the span over the leads; Ej the J's inner legs.
/// </summary>
public class SojBodyTests
{
    /// <summary>Alliance's SOJ-28 (300 mil), from its drawing in inches converted.</summary>
    private static PackageDefinition Soj28(Dictionary<string, Dimension>? more = null)
    {
        Dictionary<string, Dimension> dims = new()
        {
            ["D"] = Dimension.Range(18.29, 18.54), ["E1"] = Dimension.Range(7.49, 7.75), ["E"] = Dimension.Range(8.38, 8.64),
            ["A"] = Dimension.Range(3.25, 3.76), ["A1"] = 0.97, ["e"] = 1.27, ["b"] = Dimension.Range(0.41, 0.51), ["T"] = Dimension.Range(0.6, 1.0),
        };
        foreach ((string k, Dimension v) in more ?? [])
        {
            dims[k] = v;
        }

        return PackageFamilyTests.Package("soj", dims, """{ "pinsPerSide": 14 }""");
    }

    [Fact]
    public void An_soj_gets_a_J_lead_body()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Soj28(), "SOJ28", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(28, body.Terminals.Count);

        // Pin 1 at the top of the left row; every contact under its curl, inside the leads' outer faces.
        BodyTerminal one = body.Terminals.Single(t => t.Name == "1");
        Assert.True(one.X < -3 && one.X > -8.51 / 2, $"pin 1 contact at {one.X}");
        Assert.Equal(13 * 1.27 / 2, one.Y, 2);
        Assert.All(body.Terminals, t => Assert.InRange(Math.Abs(t.X), 3.0, 8.51 / 2));
    }

    [Fact]
    public void The_J_span_and_shoulder_reach_the_model()
    {
        var issues = new IssueList();
        string plain = BodyGenerator.Generate(Soj28(), "SOJ28", issues)!.StepText;
        string given = BodyGenerator.Generate(Soj28(new() { ["Ej"] = Dimension.Range(6.48, 6.99), ["b1"] = Dimension.Range(0.66, 0.81), ["c"] = Dimension.Range(0.18, 0.25) }), "SOJ28", issues)!.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain, given);
    }

    [Theory]
    [InlineData("Ej", 9.0)]
    [InlineData("b1", 0.3)]
    public void Bad_J_dimensions_are_refused(string name, double value)
    {
        var issues = new IssueList();
        Assert.Null(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("soj")!.Describe(Soj28(new() { [name] = value }), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith($"dims.{name}", StringComparison.Ordinal));
    }
}
