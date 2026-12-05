using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

public class JLeadFamilyTests
{
    private static PackageDefinition Soj26() => PackageFamilyTests.Package("soj", new()
    {
        ["D"] = Dimension.Range(17.02, 17.27), ["E1"] = Dimension.Range(7.49, 7.75), ["E"] = Dimension.Range(8.38, 8.64),
        ["A"] = new Dimension(null, null, 3.76), ["e"] = 1.27, ["b"] = Dimension.Range(0.38, 0.51), ["T"] = Dimension.Range(0.6, 1.0),
    }, """{ "pinsPerSide": 13 }""");

    private static PackageDefinition Plcc28(string parameters = """{ "nd": 7, "ne": 7 }""") => PackageFamilyTests.Package("plcc", new()
    {
        ["D"] = Dimension.Range(12.32, 12.57), ["D1"] = Dimension.Range(11.43, 11.58), ["E"] = Dimension.Range(12.32, 12.57), ["E1"] = Dimension.Range(11.43, 11.58),
        ["A"] = new Dimension(null, null, 4.57), ["e"] = 1.27, ["b"] = Dimension.Range(0.33, 0.53), ["T"] = Dimension.Range(0.6, 1.0),
    }, parameters);

    private static IReadOnlyList<FootprintResult> Footprints(PackageDefinition p, IssueList issues)
    {
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return FootprintGenerator.Generate(g!, "J", null, Rotation.None, new StyleProfile(), issues);
    }

    [Fact]
    public void Soj_nominal_lands_follow_IPC_7351_table_3_4()
    {
        // Worked by hand from Table 3-4 (JT 0.35, JH −0.20, JS 0.03; Z and G to 0.2, X to 0.05), F 0.1, P 0.05:
        // Z = 8.38 + 0.7 + RSS(0.26, 0.1, 0.05) = 9.363 → 9.4; Smax = 6.38 + RSS(0.26, 0.4, 0.4) = 7.003;
        // G = 7.003 + 0.4 − RSS(0.623, 0.1, 0.05) = 6.770 → 6.6; X = 0.38 + 0.06 + RSS(0.13, 0.1, 0.05) = 0.611 → 0.65.
        var issues = new IssueList();
        Footprint n = Footprints(Soj26(), issues)[1].Footprint;
        Pad p1 = n.Pads.Single(p => p.Designator == "1");
        Assert.Equal(26, n.Pads.Count);
        Assert.Equal(-4.0, p1.Centre.X, 6);
        Assert.Equal(1.4, p1.Width, 6);
        Assert.Equal(0.65, p1.Height, 6);
        Assert.Equal(7.62, p1.Centre.Y, 6);
        Assert.Equal(4.0, n.Pads.Single(p => p.Designator == "14").Centre.X, 6);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Theory]
    // Pin 1 at the top centre, counter-clockwise: along the top to the left, down the left, along the bottom, up the right, back along the top.
    [InlineData("1", 0, 1)]
    [InlineData("2", -1.27, 1)]
    [InlineData("4", -3.81, 1)]
    [InlineData("5", -1, 3.81)]
    [InlineData("11", -1, -3.81)]
    [InlineData("12", -3.81, -1)]
    [InlineData("18", 3.81, -1)]
    [InlineData("19", 1, -3.81)]
    [InlineData("25", 1, 3.81)]
    [InlineData("26", 3.81, 1)]
    [InlineData("28", 1.27, 1)]
    public void Plcc_pin_1_is_at_the_top_centre_numbered_counter_clockwise(string pin, double x, double y)
    {
        // ±1 marks the side: the pad's coordinate across its row is only checked for its sign.
        Footprint n = Footprints(Plcc28(), new IssueList())[1].Footprint;
        Assert.Equal(28, n.Pads.Count);
        Vec2 c = n.Pads.Single(p => p.Designator == pin).Centre;
        if (Math.Abs(x) == 1)
        {
            Assert.Equal(Math.Sign(x), Math.Sign(c.X));
            Assert.Equal(y, c.Y, 6);
        }
        else
        {
            Assert.Equal(x, c.X, 6);
            Assert.Equal(Math.Sign(y), Math.Sign(c.Y));
        }
    }

    [Fact]
    public void Plcc_needs_an_odd_count_on_the_top_and_bottom()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("plcc")!.Describe(Plcc28("""{ "nd": 7, "ne": 8 }"""), issues));
        Assert.Contains(issues.All, i => i.Path == "package.params.ne");
    }

    [Fact]
    public void Terminals_meeting_across_the_package_are_an_error()
    {
        PackageDefinition p = Soj26();
        p.Dims["T"] = Dimension.Range(4.0, 4.5);
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("soj")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.T");
    }
}
