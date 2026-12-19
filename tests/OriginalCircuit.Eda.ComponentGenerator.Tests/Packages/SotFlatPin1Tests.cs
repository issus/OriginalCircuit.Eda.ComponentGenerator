using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A sot-flat-lead body's pin-1 mark (request 20261219-1200: Panasonic AQY221 SSOP4): the template
/// has none of its own, so pin1Dot or pin1MarkDiameter gives it the moulded dimple; unasked, it stays
/// plain.
/// </summary>
public class SotFlatPin1Tests
{
    private static string Step(BodyOptions? body)
    {
        PackageDefinition p = MouldingShapeTests.FlatSot("");
        p.Body = body;
        var issues = new IssueList();
        BodyResult result = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return result.StepText;
    }

    [Fact]
    public void Pin1Dot_marks_the_body()
    {
        string plain = Step(null);
        string dot = Step(new BodyOptions { Pin1Dot = true });
        Assert.NotEqual(plain, dot);
        Assert.Equal(plain, Step(new BodyOptions { Pin1Dot = false }));
    }

    [Fact]
    public void A_mark_diameter_alone_marks_and_sizes_it()
    {
        string sized = Step(new BodyOptions { Pin1MarkDiameter = 0.3 });
        Assert.NotEqual(Step(null), sized);
        Assert.NotEqual(Step(new BodyOptions { Pin1Dot = true }), sized);
        Assert.Equal(Step(null), Step(new BodyOptions { Pin1MarkDiameter = 0.3, Pin1Dot = false }));
    }
}
