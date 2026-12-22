using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>Dual in-line packages: leads through the board at ±eA/2, the profile's through-hole rule where the maker gives no hole pattern.</summary>
public class DipFamilyTests
{
    /// <summary>
    /// TI's P package (R-PDIP-T8, 4040082/E), as the library read it for UCC27524P: leads 0.38–0.53
    /// wide and 0.25 thick; A2 from JEDEC MS-001 (TI gives only A).
    /// </summary>
    internal static PackageDefinition Pdip8(string parameters = """{ "pinsPerSide": 4 }""") => PackageFamilyTests.Package("dip", new()
    {
        ["D"] = Dimension.Range(9.02, 10.16), ["E1"] = Dimension.Range(6.10, 6.60), ["A"] = Dimension.Range(4.0, 5.08), ["A1"] = Dimension.Range(0.51, 0.6),
        ["A2"] = Dimension.Range(2.92, 4.0), ["e"] = 2.54, ["eA"] = 7.62, ["b"] = Dimension.Range(0.38, 0.53), ["b1"] = Dimension.Range(1.14, 1.78),
        ["c"] = 0.25, ["L"] = Dimension.Range(3.18, 3.81),
    }, parameters);

    private static PackageGeometry Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("dip")!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g!;
    }

    private static Vec2 At(PackageGeometry g, string pin) => g.Points.Single(p => p.Designator == pin).Centre;

    [Fact]
    public void Leads_go_down_the_left_and_up_the_right_at_the_row_spacing()
    {
        PackageGeometry g = Describe(Pdip8());
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8"], g.Points.Select(p => p.Designator));
        Assert.Equal(new Vec2(-3.81, 3.81), At(g, "1"));
        Assert.Equal(new Vec2(-3.81, -3.81), At(g, "4"));
        Assert.Equal(new Vec2(3.81, -3.81), At(g, "5"));
        Assert.Equal(new Vec2(3.81, 3.81), At(g, "8"));
    }

    [Fact]
    public void An_empty_place_keeps_its_number_as_DIP_drawings_number_it()
    {
        // DIP-8B: no lead at place 6, so the pins are 1–5, 7 and 8.
        PackageGeometry g = Describe(Pdip8("""{ "pinsPerSide": 4, "omit": [6] }"""));
        Assert.Equal(["1", "2", "3", "4", "5", "7", "8"], g.Points.Select(p => p.Designator));
        Assert.Equal(new Vec2(3.81, 1.27), At(g, "7"));
    }

    [Fact]
    public void Without_a_manufacturer_pattern_the_profile_s_rule_sizes_the_holes_from_the_lead()
    {
        // 0.53 × 0.25 lead: 0.586 across + 0.3 → 0.9 mm drill; + 2 × 0.35 → 1.6 mm pad.
        var issues = new IssueList();
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(Describe(Pdip8()), "PDIP-8", null, Rotation.None, HouseRule.Profile(), issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Footprint f = result.Footprint;
        Assert.Equal(8, f.Pads.Count);
        Assert.All(f.Pads, p => Assert.Equal(0.9, p.Drill?.Diameter));
        Assert.All(f.Pads, p => Assert.Equal(1.6, p.Width, 6));
        Assert.Equal(PadShape.Rectangle, f.Pads.Single(p => p.Designator == "1").Shape);
        Assert.All(f.Pads.Where(p => p.Designator != "1"), p => Assert.Equal(PadShape.Circle, p.Shape));
        Assert.Contains(result.Notes, n => n.StartsWith("House through-hole rule", StringComparison.Ordinal) && n.Contains("0.9 mm holes", StringComparison.Ordinal));

        // The rule is the profile's.
        var profile = HouseRule.Profile();
        profile.Footprint.ThroughHoleAllowance = 0.5;
        Footprint wider = Assert.Single(FootprintGenerator.Generate(Describe(Pdip8()), "PDIP-8", null, Rotation.None, profile, new IssueList())).Footprint;
        Assert.All(wider.Pads, p => Assert.Equal(1.1, p.Drill?.Diameter));
    }

    [Fact]
    public void The_manufacturer_s_pattern_wins_over_the_rule()
    {
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadWidth = 1.8, Drill = 1.0, Shape = PadShapeName.Circle, Pin1Shape = PadShapeName.Rect };
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(Describe(Pdip8()), "PDIP-8", mfr, Rotation.None, HouseRule.Profile(), issues));
        Assert.All(result.Footprint.Pads, p => Assert.Equal(1.0, p.Drill?.Diameter));
        Assert.DoesNotContain(result.Notes, n => n.StartsWith("House", StringComparison.Ordinal));
    }

    [Fact]
    public void Pads_the_rule_makes_too_large_for_the_pitch_are_narrowed_along_the_row()
    {
        // 0.9 mm holes and a 0.8 mm ring: 2.5 mm pads at 2.54 pitch, narrowed along the row to
        // 2.54 - 0.2 = 2.3 mm (a 0.7 mm ring along it).
        var profile = HouseRule.Profile();
        profile.Footprint.ThroughHoleAnnularRing = 0.8;
        var issues = new IssueList();
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(Describe(Pdip8()), "PDIP-8", null, Rotation.None, profile, issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "landPatterns.manufacturer" && i.Message.Contains("2.5 x 2.3 mm obrounds", StringComparison.Ordinal));
        Pad pad2 = result.Footprint.Pads.Single(p => p.Designator == "2");
        Assert.Equal(PadShape.Obround, pad2.Shape);
        Assert.Equal(2.5, pad2.Width, 6);
        Assert.Equal(2.3, pad2.Height, 6);
        Assert.Equal(PadShape.Rectangle, result.Footprint.Pads.Single(p => p.Designator == "1").Shape);
    }

    [Fact]
    public void Pads_too_large_to_narrow_are_an_error()
    {
        var profile = HouseRule.Profile();
        profile.Footprint.ThroughHoleAnnularRing = 0.8;
        profile.Footprint.ThroughHoleMinAnnularRing = 0.75;
        var issues = new IssueList();
        FootprintGenerator.Generate(Describe(Pdip8()), "PDIP-8", null, Rotation.None, profile, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer" && i.Message.Contains("2.5 mm pads", StringComparison.Ordinal));
    }

    [Fact]
    public void A_dip_needs_no_manufacturer_pattern()
    {
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = Pdip8(),
            Orientation = new OrientationDefinition { Pin1 = Pin1Position.TopLeft },
        };
        definition.Package.Name = "PDIP-8";
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Theory]
    [InlineData("eA", 6.0, "package.dims.eA")]
    [InlineData("b1", 0.3, "package.dims.b1")]
    [InlineData("b1", 2.6, "package.dims.b1")]
    [InlineData("A2", 4.8, "package.dims.A2")]
    public void Dimensions_that_cannot_be_built_are_errors(string dim, double value, string path)
    {
        PackageDefinition p = Pdip8();
        p.Dims[dim] = value;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dip")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Theory]
    [InlineData("""{ "pinsPerSide": 4 }""", new[] { "1", "2", "3", "4", "5", "6", "7", "8" })]
    [InlineData("""{ "pinsPerSide": 4, "omit": [6] }""", new[] { "1", "2", "3", "4", "5", "7", "8" })]
    public void The_body_s_leads_stand_in_the_holes_with_the_footprint_s_numbers(string parameters, string[] pins)
    {
        PackageDefinition p = Pdip8(parameters);
        PackageGeometry g = Describe(p);
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "PDIP", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(pins, body.Terminals.Select(t => t.Name).Order(NaturalComparer.Instance));
        foreach (BodyTerminal t in body.Terminals)
        {
            Vec2 hole = At(g, t.Name);
            Assert.Equal(hole.X, t.X, 3);
            Assert.Equal(hole.Y, t.Y, 3);
        }
    }

    [Fact]
    public void Without_c_the_MS_001_lead_thickness_is_taken_with_a_warning()
    {
        // Winbond PDIP-8 "DA" gives no c (request 20261221-2359 item 1): MS-001's 0.20-0.36.
        PackageDefinition p = Pdip8();
        p.Dims.Remove("c");
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("dip")!.Describe(p, issues);
        Assert.NotNull(g);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.dims.c");
        Assert.Equal(0.36, g!.HoleLead!.Thickness.Max, 6);

        var bodyIssues = new IssueList();
        Assert.NotNull(BodyGenerator.Generate(p, "DIP", bodyIssues));
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
    }
}
