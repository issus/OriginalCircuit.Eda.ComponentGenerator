using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// TO-92 (JEDEC TO-226; request 20261211-0630), from TI's LP0003A (4215214/C 04/2025): a
/// D-shaped body on three leads in a row, pin 1 on the left and the flat face toward −Y.
/// </summary>
public class To92Tests
{
    private static PackageDefinition Lp0003a(string parameters = """{ "leads": 3, "form": "formed" }""", bool formed = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("to-92", new()
        {
            ["E"] = Dimension.Range(4.44, 5.21), ["D"] = Dimension.Range(3.17, 4.19), ["A"] = Dimension.Range(4.32, 5.34), ["A1"] = new Dimension(null, null, 4.0),
            ["E1"] = Dimension.Range(3.43, 4.83), ["D1"] = Dimension.Range(2.03, 2.67),
            ["e"] = Dimension.Tolerance(1.27, 0.13), ["b"] = Dimension.Range(0.38, 0.55), ["c"] = Dimension.Range(0.35, 0.43), ["L"] = new Dimension(12.7, null, null),
        }, parameters);
        if (formed)
        {
            p.Dims["e1"] = Dimension.Range(2.4, 2.9);
        }

        return p;
    }

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("to-92")!.Describe(p, issues), issues);
    }

    [Fact]
    public void Formed_leads_stand_at_e1_in_a_row_D1_from_the_round_back()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Lp0003a());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3"], g!.Points.Select(p => p.Designator));

        // e1 2.65 nominal; the row 2.35 in from the back at +1.84: y = −0.51 (TI's land pattern).
        Assert.Equal(-2.65, g.Points[0].Centre.X, 6);
        Assert.Equal(0, g.Points[1].Centre.X, 6);
        Assert.Equal(2.65, g.Points[2].Centre.X, 6);
        Assert.All(g.Points, p => Assert.Equal(-0.51, p.Centre.Y, 6));
        Assert.Equal(4.0, g.Standoff, 6);
        Assert.Equal(9.34, g.Height, 6);
    }

    [Fact]
    public void Straight_leads_stand_at_e_and_two_leads_straddle_the_centre()
    {
        PackageGeometry g = Describe(Lp0003a("""{ "leads": 2 }""", formed: false)).Geometry!;
        Assert.Equal([-0.635, 0.635], g.Points.Select(p => p.Centre.X));
    }

    [Fact]
    public void The_outline_is_D_shaped_with_pin_1_marked_on_the_flat_face()
    {
        IReadOnlyList<Vec2> outline = Describe(Lp0003a()).Geometry!.Outline!;

        // The flat face along −D/2, E1 wide, chamfered at pin 1's (left) end; the back a half
        // circle of diameter E reaching +D/2.
        Assert.Equal(-1.84, outline.Min(v => v.Y), 6);
        Assert.Equal(1.84, outline.Max(v => v.Y), 6);
        Assert.Equal(2.4125, outline.Max(v => v.X), 6);
        Assert.Equal(-2.065, outline[0].X, 6);
        Assert.True(outline[0].Y > -1.84 && outline[1].X > -2.065, "pin 1's flat-face corner is chamfered");
        Assert.Equal(new Vec2(2.065, -1.84), outline[2]);
        Assert.True(Polygon2.SignedArea(outline) > 0, "counter-clockwise");
    }

    [Fact]
    public void The_house_rule_sizes_the_pads_from_the_lead_section()
    {
        (PackageGeometry? g, _) = Describe(Lp0003a());
        var issues = new IssueList();
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(g!, "X", null, Rotation.None, HouseRule.Profile(), issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        // 0.55 × 0.43 max: 0.70 across + 0.3 → 1.0 hole, 1.7 pads (TI's own pattern is 0.9 / 1.4).
        Assert.All(result.Footprint.Pads, p => Assert.Equal(1.0, p.Drill!.Diameter, 6));
        Assert.All(result.Footprint.Pads, p => Assert.Equal(1.7, p.Width, 6));
        Assert.True(result.HouseRule);
    }

    [Theory]
    [InlineData("""{ "leads": 4, "form": "formed" }""", true, "package.params.leads")]
    [InlineData("""{ "form": "formed" }""", false, "package.dims.e1")]
    [InlineData("""{ }""", true, "package.dims.e1")]
    public void Bad_forms_and_lead_counts_are_refused(string parameters, bool formed, string path)
    {
        Assert.Contains(Describe(Lp0003a(parameters, formed)).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Theory]
    [InlineData("D", 2.0)]
    [InlineData("E1", 6.0)]
    [InlineData("D1", 4.0)]
    [InlineData("e1", 1.0)]
    public void Impossible_dimensions_are_refused(string name, double value)
    {
        PackageDefinition p = Lp0003a();
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{name}");
    }

    [Fact]
    public void The_body_stands_on_formed_leads_at_the_pads()
    {
        var issues = new IssueList();
        Bodies.BodyResult body = Assert.IsType<Bodies.BodyResult>(Bodies.BodyGenerator.Generate(Lp0003a(), "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3"], body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Formed_leads_without_A1_seat_the_body_3_mm_up_as_the_model_does()
    {
        PackageDefinition p = Lp0003a();
        p.Dims.Remove("A1");
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.Equal(3.0, g!.Standoff, 6);
        Assert.Contains(issues.All, i => i.Path == "package.dims.A1" && i.Severity == IssueSeverity.Info);

        PackageDefinition straight = Lp0003a("""{ }""", formed: false);
        straight.Dims.Remove("A1");
        Assert.Equal(0, Describe(straight).Geometry!.Standoff, 6);
    }
}
