using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The D2 × E2 pad's chamfer at a corner other than pin 1's (request 20261214-2120: ST
/// SPT02-236DDB's notch at the A2 end).
/// </summary>
public class PadChamferCornerTests
{
    private static PackageDefinition Dfn6(string parameters) => PackageFamilyTests.Package("dfn", new()
    {
        ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(2.0, 0.1), ["A"] = new Dimension(0.7, 0.75, 0.8),
        ["e"] = 0.65, ["b"] = Dimension.Tolerance(0.3, 0.05), ["L"] = Dimension.Tolerance(0.3, 0.05),
        ["D2"] = Dimension.Tolerance(1.6, 0.1), ["E2"] = Dimension.Tolerance(0.9, 0.1),
    }, parameters);

    private static string Step(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body!.StepText;
    }

    [Fact]
    public void The_chamfer_cuts_the_corner_named()
    {
        string pin1 = Step(Dfn6("""{ "pinsPerSide": 3, "exposedPadChamfer": 0.2 }"""));
        Assert.Equal(pin1, Step(Dfn6("""{ "pinsPerSide": 3, "exposedPadChamfer": 0.2, "exposedPadChamferCorner": "top-left" }""")));
        Assert.NotEqual(pin1, Step(Dfn6("""{ "pinsPerSide": 3, "exposedPadChamfer": 0.2, "exposedPadChamferCorner": "bottom-right" }""")));
    }

    [Fact]
    public void All_cuts_every_corner()
    {
        // NXP QFN48 98ASA00616D chamfers all four (request 20261219-2345 item 1).
        string all = Step(Dfn6("""{ "pinsPerSide": 3, "exposedPadChamfer": 0.2, "exposedPadChamferCorner": "all" }"""));
        foreach (string one in new[] { "top-left", "top-right", "bottom-left", "bottom-right" })
        {
            Assert.NotEqual(Step(Dfn6($$"""{ "pinsPerSide": 3, "exposedPadChamfer": 0.2, "exposedPadChamferCorner": "{{one}}" }""")), all);
        }
    }

    [Fact]
    public void A_corner_without_a_chamfer_is_refused()
    {
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(Dfn6("""{ "pinsPerSide": 3, "exposedPadChamferCorner": "bottom-right" }"""), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.exposedPadChamferCorner");
    }
}
