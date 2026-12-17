using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A sot-23 whose leads show pin 1's end (SOT-23-5 and SOT-23-3, params.omit) still marks pin 1
/// on its body, as the six-lead one does (request 20261217-1500: TI DBV0005A, onsemi TSOP-5).
/// </summary>
public class Sot23Pin1MarkTests
{
    private static string Step(string parameters, BodyOptions? body = null)
    {
        PackageDefinition p = PackageFamilyTests.Sot23_6(parameters);
        p.Body = body;
        var issues = new IssueList();
        BodyResult result = BodyGenerator.Generate(p, "SOT", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path.StartsWith("package.body", StringComparison.Ordinal));
        return result.StepText;
    }

    [Theory]
    [InlineData("""{ "pinsPerSide": 3, "omit": [5] }""")]
    [InlineData("""{ "pinsPerSide": 3, "omit": [2, 4, 6] }""")]
    public void The_omitted_forms_mark_pin_1(string parameters)
    {
        string marked = Step(parameters);
        string plain = Step(parameters, new BodyOptions { Pin1Dot = false });
        string sized = Step(parameters, new BodyOptions { Pin1MarkDiameter = 0.3 });
        Assert.NotEqual(plain, marked);
        Assert.NotEqual(marked, sized);
        Assert.Equal(marked, Step(parameters, new BodyOptions { Pin1Dot = true }));
    }

    [Fact]
    public void The_six_lead_body_is_unchanged()
    {
        Assert.NotEqual(Step("""{ "pinsPerSide": 3 }""", new BodyOptions { Pin1Dot = false }), Step("""{ "pinsPerSide": 3 }"""));
    }
}
