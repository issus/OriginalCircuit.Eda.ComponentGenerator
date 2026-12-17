using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// An lga with lands on two sides only (ne 0) and a centre pad: Skyworks MCM-6 (203923G p.8,
/// request 20261217-0400 item 1, #2054). The STEP library's perimeter check once compared the pad
/// with the empty rows and refused it.
/// </summary>
public class LgaCentrePadTests
{
    private static PackageDefinition Mcm6() => PackageFamilyTests.Package("lga", new()
    {
        ["D"] = Dimension.Tolerance(1.7, 0.025), ["E"] = Dimension.Tolerance(2.3, 0.025), ["A"] = Dimension.Range(0.6, 0.8),
        ["e"] = 0.54, ["b"] = Dimension.Tolerance(0.275, 0.025), ["L"] = Dimension.Tolerance(0.31, 0.075), ["L1"] = 0.1,
        ["D2"] = 1.4, ["E2"] = 1.08,
    }, """{ "nd": 3, "ne": 0 }""");

    [Fact]
    public void The_body_builds_with_its_centre_pad()
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(Mcm6(), "MCM6", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(body);
        Assert.Equal(7, body.Terminals.Count);
    }

    [Fact]
    public void Every_level_keeps_the_centre_pad()
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(PackageFamilyTests.Describe(Mcm6()), "MCM6", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, results.Count);
        Assert.All(results, r =>
        {
            Pad centre = r.Footprint.Pads.Single(p => p.Designator == "7");
            Assert.True(centre.Width > 0.5 && centre.Height > 0.5, $"{r.Footprint.Name}: centre pad {centre.Width} x {centre.Height}");
        });
    }
}
