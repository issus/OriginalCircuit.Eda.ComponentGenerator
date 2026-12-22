using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A TSOC's leads formed in under the body (request 20261222-0230 item 9, STEP e96ef09): ADI/Maxim
/// 21-0382 Rev E variation A, a 0.152 standoff too low for a J curl.
/// </summary>
public class FormedUnderTests
{
    private static PackageDefinition Tsoc(string parameters = """{ "pinsPerSide": 3, "leads": "formed-under" }""") => PackageFamilyTests.Package("soj", new()
    {
        ["D"] = Dimension.Range(3.86, 4.00), ["E1"] = Dimension.Range(3.63, 3.89), ["E"] = Dimension.Range(4.14, 4.45),
        ["A"] = Dimension.Range(1.27, 1.50), ["A1"] = 0.192, ["e"] = 1.27, ["b"] = Dimension.Range(0.38, 0.49),
        ["T"] = Dimension.Range(0.64, 0.99), ["c"] = 0.18, ["Ae"] = 0.926, ["R"] = 0.2,
    }, parameters);

    [Fact]
    public void The_feet_rest_on_the_board_under_the_body()
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(Tsoc(), "TSOC", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(6, body!.Terminals.Count);

        // The feet reach in from the span's half, 2.145, to inside the body's side at 1.88.
        Assert.All(body.Terminals, t => Assert.InRange(Math.Abs(t.X), 1.3, 2.2));
        PackageDefinition j = Tsoc("""{ "pinsPerSide": 3 }""");
        j.Dims.Remove("Ae");
        j.Dims.Remove("R");
        Assert.NotEqual(body.StepText, BodyGenerator.Generate(j, "TSOC", new IssueList())?.StepText);
    }

    [Theory]
    [InlineData("""{ "pinsPerSide": 3, "leads": "formed-under" }""", "Ej")]
    [InlineData("""{ "pinsPerSide": 3 }""", "Ae")]
    public void Each_form_takes_its_own_dimensions(string parameters, string dim)
    {
        PackageDefinition p = Tsoc(parameters);
        p.Dims["Ej"] = 3.0;
        if (dim == "Ej")
        {
            p.Dims.Remove("Ae");
            p.Dims.Remove("R");
        }
        else
        {
            p.Dims.Remove("Ej");
        }

        var issues = new IssueList();
        new SojFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{dim}");
    }
}
