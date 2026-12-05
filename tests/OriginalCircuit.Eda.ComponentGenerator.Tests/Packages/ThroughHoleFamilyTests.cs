using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

public class ThroughHoleFamilyTests
{
    /// <summary>Würth WR-PHD 61301021121 (2 × 5, 2.54 mm), datasheet rev 001.001.</summary>
    internal static PackageDefinition Header(string parameters = """{ "pins": 5, "rows": 2 }""") =>
        PackageFamilyTests.Package("pin-header", new()
        {
            ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0, ["D"] = 12.7, ["E"] = 5.08,
        }, parameters);

    internal static ManufacturerLandPattern HeaderPads() => new() { PadWidth = 1.6, Drill = 1.1, Shape = PadShapeName.Circle, Pin1Shape = PadShapeName.Rect };

    /// <summary>A three-pin connector body 7.9 × 4.5 mm with its pins 0.55 mm above the body centre (drawn from pin 2).</summary>
    internal static (PackageDefinition Package, ManufacturerLandPattern Pads) Connector()
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = 4.5, ["E"] = 7.9, ["A"] = 6.0, ["L"] = 3.4 });
        var mfr = new ManufacturerLandPattern
        {
            OffsetY = 0.55,
            Pads =
            [
                new ManufacturerPad { Number = "1", X = -2, Y = 0, Width = 1.5, Height = 2.5, Shape = PadShapeName.Obround, Drill = 0.7 },
                new ManufacturerPad { Number = "2", X = 0, Y = 0, Width = 1.5, Height = 2.5, Shape = PadShapeName.Obround, Drill = 0.7 },
                new ManufacturerPad { Number = "3", X = 2, Y = 0, Width = 1.5, Height = 2.5, Shape = PadShapeName.Obround, Drill = 0.7 },
                new ManufacturerPad { Number = "MP", X = 0, Y = -3, Width = 1.0, Height = 1.0 },
            ],
        };
        return (p, mfr);
    }

    private static PackageGeometry Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g!;
    }

    private static Vec2 At(PackageGeometry g, string pin) => g.Points.Single(p => p.Designator == pin).Centre;

    [Fact]
    public void Zigzag_puts_pin_2_beside_pin_1_with_rows_down_Y()
    {
        PackageGeometry g = Describe(Header());
        Assert.Equal(10, g.Points.Count);
        Assert.Equal(new Vec2(-1.27, 5.08), At(g, "1"));
        Assert.Equal(new Vec2(1.27, 5.08), At(g, "2"));
        Assert.Equal(new Vec2(-1.27, 2.54), At(g, "3"));
        Assert.Equal(new Vec2(1.27, -5.08), At(g, "10"));
        Assert.Equal(5.08, g.BodyLength.Nominal);
        Assert.Equal(12.7, g.BodyWidth.Nominal);
        Assert.Equal(Coverage(), g.ManufacturerOnly);
    }

    private static string Coverage() => new PinHeaderFamily().ManufacturerOnly!;

    [Theory]
    [InlineData("rows", "6", -1.27, -5.08 + 2.54 * 0)]
    [InlineData("dip", "6", 1.27, -5.08)]
    [InlineData("dip", "10", 1.27, 5.08)]
    [InlineData("rows", "10", 1.27, -5.08)]
    public void Other_numberings_place_pins_as_named(string numbering, string pin, double x, double y)
    {
        // "rows": 1–5 down row 1, 6–10 down row 2; "dip": down row 1, back up row 2.
        PackageGeometry g = Describe(Header($$"""{ "pins": 5, "rows": 2, "numbering": "{{numbering}}" }"""));
        Vec2 expected = numbering == "rows" && pin == "6" ? new Vec2(1.27, 5.08) : new Vec2(x, y);
        Assert.Equal(expected, At(g, pin));
    }

    [Fact]
    public void Single_row_defaults_to_default_sizes()
    {
        PackageDefinition p = PackageFamilyTests.Package("pin-header", new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0 }, """{ "pins": 3 }""");
        PackageGeometry g = Describe(p);
        Assert.Equal(new Vec2(0, 2.54), At(g, "1"));
        Assert.Equal(new Vec2(0, -2.54), At(g, "3"));
        Assert.Equal(2.54, g.BodyLength.Nominal);
        Assert.Equal(7.62, g.BodyWidth.Nominal, 6);
    }

    [Fact]
    public void Header_footprint_is_the_manufacturers_only_with_drilled_pads_and_a_marked_pin_1()
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(Describe(Header()), "HDR", HeaderPads(), Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Footprint f = Assert.Single(results).Footprint;
        Assert.Equal(FootprintVariant.Manufacturer, f.Variant);
        Assert.Equal(10, f.Pads.Count);
        Assert.All(f.Pads, p => Assert.Equal(1.1, p.Drill?.Diameter));
        Assert.Equal(PadShape.Rectangle, f.Pads.Single(p => p.Designator == "1").Shape);
        Assert.All(f.Pads.Where(p => p.Designator != "1"), p => Assert.Equal(PadShape.Circle, p.Shape));

        // Courtyard: the 12.7 mm insulator (along Y) grown by the profile's 0.25 mm.
        var courtyard = f.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }).ToList();
        Assert.Equal(6.6, courtyard.Max(p => p.Y), 6);
    }

    [Fact]
    public void Without_a_manufacturer_pattern_a_header_footprint_is_an_error()
    {
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = Header(),
            Orientation = new OrientationDefinition { Pin1 = Pin1Position.TopLeft },
        };
        definition.Package.Name = "HDR";
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");
    }

    [Theory]
    [InlineData("drill", "landPatterns.manufacturer.drill")]
    [InlineData("pad", "landPatterns.manufacturer.pads[0].x")]
    public void Out_of_range_land_pattern_numbers_are_errors(string what, string path)
    {
        (PackageDefinition package, ManufacturerLandPattern mfr) = Connector();
        if (what == "drill")
        {
            mfr.Drill = 1e9;
        }
        else
        {
            mfr.Pads![0].X = double.PositiveInfinity;
        }

        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = package,
            LandPatterns = new LandPatternsDefinition { Manufacturer = mfr },
            Orientation = new OrientationDefinition { Pin1 = Pin1Position.TopLeft },
        };
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Custom_pads_move_by_the_offset_and_the_body_has_a_pin_under_each()
    {
        (PackageDefinition package, ManufacturerLandPattern mfr) = Connector();
        PackageGeometry g = Describe(package);
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(g, mfr, new StyleProfile().Footprint, issues);
        Assert.False(issues.HasErrors);
        Assert.Equal(new Vec2(-2, 0.55), lands.Pads.Single(p => p.Designator == "1").Centre);
        Assert.Equal(new Vec2(0, -2.45), lands.Pads.Single(p => p.Designator == "MP").Centre);

        BodyResult body = BodyGenerator.Generate(package, "CONN", issues, lands.Pads)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(4, body.Terminals.Count);
        BodyTerminal pin1 = body.Terminals.Single(t => t.Name == "1");
        Assert.Equal((-2.0, 0.55), (pin1.X, pin1.Y));
        Assert.Contains(body.Notes, n => n.Contains("0.7 × the 0.7 mm drill", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("header")]
    [InlineData("custom")]
    public async Task Generates_pcblib_and_step_without_warnings(string which)
    {
        (PackageDefinition package, ManufacturerLandPattern mfr) = which == "header" ? (Header(), HeaderPads()) : Connector();
        package.Name = "PKG";
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib, OutputKind.Step],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = package,
            LandPatterns = new LandPatternsDefinition { Manufacturer = mfr },
            Orientation = new OrientationDefinition { Pin1 = Pin1Position.TopLeft },
        };

        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.NotNull(result.File(GeneratedFileKind.Step));
        Assert.NotNull(result.File(GeneratedFileKind.PcbLib));
    }
}
