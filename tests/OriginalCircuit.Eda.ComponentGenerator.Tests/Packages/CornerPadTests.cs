using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A QFN's mechanical corner pads (params.cornerPadSize, cornerPadInset), as TI draws RGE0024P
/// (4224751/A): four 0.25 mm square pads A1-A4, centres 0.25 mm in from the 4 x 4 body's sides,
/// soldered and connected to nothing. Pads MP in the IPC patterns, terminals on the body.
/// </summary>
public class CornerPadTests
{
    private static PackageDefinition Rge0024P(string corners = """, "cornerPadSize": 0.25, "cornerPadInset": 0.25""") => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Range(3.9, 4.1), ["E"] = Dimension.Range(3.9, 4.1), ["A"] = Dimension.Range(0.8, 0.9), ["A1"] = Dimension.Range(0, 0.05),
        ["A3"] = 0.2, ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        ["D2"] = Dimension.Tolerance(2.7, 0.1), ["E2"] = Dimension.Tolerance(2.7, 0.1),
    }, $$"""{ "nd": 6, "ne": 6{{corners}} }""");

    [Fact]
    public void The_corner_pads_are_mechanical_lands_in_the_ipc_patterns_and_terminals_on_the_body()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(Rge0024P());
        Assert.Equal(["25", "MP", "MP", "MP", "MP"], g.ExposedPads.Select(p => p.Designator));
        Assert.Equal([new Vec2(-1.75, 1.75), new Vec2(1.75, 1.75), new Vec2(1.75, -1.75), new Vec2(-1.75, -1.75)], g.ExposedPads.Skip(1).Select(p => p.Centre));

        IpcLandPattern pattern = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        LandPattern lands = LandPatterns.FromIpc(g, pattern, new FootprintStyle(), issues);
        var mp = lands.Pads.Where(p => p.Designator == "MP").ToList();
        Assert.Equal(4, mp.Count);
        Assert.All(mp, p =>
        {
            Assert.Equal(PadRole.Mechanical, p.Role);
            Assert.Equal(0.25, p.Width, 6);
            Assert.Equal(0.25, p.Height, 6);
            Assert.True(p.PasteEnabled);
        });

        BodyResult plain = BodyGenerator.Generate(Rge0024P(""), "X", issues)!;
        BodyResult body = BodyGenerator.Generate(Rge0024P(), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(plain.Terminals.Count + 4, body.Terminals.Count);
        Assert.Equal(4, body.Terminals.Count(t => t.Name == "MP"));
        Assert.Contains(body.Terminals, t => t.Name == "25");
    }

    [Theory]
    [InlineData(""", "cornerPadSize": 0.25""", "package.params.cornerPadInset")]
    [InlineData(""", "cornerPadSize": 0, "cornerPadInset": 0.25""", "package.params.cornerPadSize")]
    [InlineData(""", "cornerPadSize": 0.25, "cornerPadInset": 0.1""", "package.params.cornerPadInset")]
    public void Wrong_corner_pads_are_refused(string corners, string path)
    {
        var issues = new IssueList();
        PackageDefinition p = Rge0024P(corners);
        PackageFamilies.Find("qfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
