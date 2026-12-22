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

    private static string Coverage() => PinHeaderFamily.ThroughHoleReason;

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
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(Describe(Header()), "HDR", HeaderPads(), Rotation.None, HouseRule.Profile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Footprint f = Assert.Single(results).Footprint;
        Assert.Equal(FootprintVariant.Manufacturer, f.Variant);
        Assert.Equal(10, f.Pads.Count);
        Assert.All(f.Pads, p => Assert.Equal(1.1, p.Drill?.Diameter));
        Assert.Equal(PadShape.Rectangle, f.Pads.Single(p => p.Designator == "1").Shape);
        Assert.All(f.Pads.Where(p => p.Designator != "1"), p => Assert.Equal(PadShape.Circle, p.Shape));

        // Courtyard: exactly 0.2 mm beyond the 12.7 mm insulator (along Y), off the courtyard grid.
        var courtyard = f.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }).ToList();
        Assert.Equal(6.55, courtyard.Max(p => p.Y), 6);

        // Pin 1 (top of the left row): a dot outside the insulator and a chamfer under it at its corner.
        Footprints.MarkingTests.AssertPin1Marks(Describe(Header()), f);
    }

    [Fact]
    public void Without_a_manufacturer_pattern_a_through_hole_header_takes_the_house_rule()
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
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Error);

        // The holes come from the 0.64 mm posts' diagonal (0.905) plus the profile's allowance.
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(Describe(Header()), "HDR", null, Rotation.None, HouseRule.Profile(), issues);
        Footprint f = Assert.Single(results).Footprint;
        Assert.True(results[0].HouseRule);
        Assert.Equal(10, f.Pads.Count);
        Assert.All(f.Pads, p => Assert.True(p.Drill!.Diameter >= (0.64 * Math.Sqrt(2)) + HouseRule.Profile().Footprint.ThroughHoleAllowance - 0.05, $"{p.Drill.Diameter} mm hole"));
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
        LandPattern lands = LandPatterns.FromManufacturer(g, mfr, HouseRule.Profile().Footprint, issues);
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
    [InlineData("radial")]
    [InlineData("axial")]
    [InlineData("to-220")]
    public async Task Generates_pcblib_and_step_without_warnings(string which)
    {
        (PackageDefinition package, ManufacturerLandPattern mfr) = which switch
        {
            "header" => (Header(), HeaderPads()),
            "radial" => (Radial(), RadialPads()),
            "axial" => (Axial(), AxialPads()),
            "to-220" => (To220(), To220Pads()),
            _ => Connector(),
        };
        package.Name = "PKG";
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib, OutputKind.Step],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = package,
            LandPatterns = new LandPatternsDefinition { Manufacturer = mfr },
            Orientation = new OrientationDefinition { Pin1 = PackageFamilies.Find(package.Family)!.IsTwoTerminal ? Pin1Position.Left : Pin1Position.TopLeft },
        };

        GenerationResult result = await new ComponentGenerator(HouseRule.Profile()).GenerateAsync(definition);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.NotNull(result.File(GeneratedFileKind.Step));
        Assert.NotNull(result.File(GeneratedFileKind.PcbLib));
    }
    /// <summary>Würth WCAP-ATG5 860020672005: 5 × 11 mm, 2.0 mm lead spacing, 0.5 mm leads (datasheet rev 001.001).</summary>
    internal static PackageDefinition Radial(string parameters = """{ "polarised": true }""") => PackageFamilyTests.Package("radial", new()
    {
        ["D"] = Dimension.Tolerance(5.0, 0.5), ["A"] = Dimension.Tolerance(11.0, 1.5), ["e"] = Dimension.Tolerance(2.0, 0.5), ["b"] = Dimension.Tolerance(0.5, 0.02),
    }, parameters);

    internal static ManufacturerLandPattern RadialPads() => new() { PadWidth = 1.5, PadLength = 2.0, Drill = 0.8, Shape = PadShapeName.Obround };

    /// <summary>Vishay DO-41 (document 88503): body 4.1–5.2 × 2.0–2.7 mm, leads 0.71–0.86 mm, formed to 10.16 mm.</summary>
    internal static PackageDefinition Axial(double spacing = 10.16) => PackageFamilyTests.Package("axial", new()
    {
        ["L"] = Dimension.Range(4.1, 5.2), ["D"] = Dimension.Range(2.0, 2.7), ["e"] = spacing, ["b"] = Dimension.Range(0.71, 0.86),
    }, """{ "polarised": true }""");

    internal static ManufacturerLandPattern AxialPads() => new() { PadWidth = 1.6, Drill = 1.1, Shape = PadShapeName.Circle, Pin1Shape = PadShapeName.Rect };

    [Fact]
    public void Radial_leads_lie_along_X_with_pin_1_on_the_left()
    {
        PackageGeometry g = Describe(Radial());
        Assert.Equal(new Vec2(-1, 0), At(g, "1"));
        Assert.Equal(new Vec2(1, 0), At(g, "2"));
        Assert.True(g.Round);
        Assert.True(g.Polarised);
        Assert.False(Describe(Radial("{}")).Polarised);
    }

    [Fact]
    public void Radial_footprint_has_a_round_outline_and_obround_drilled_pads()
    {
        var issues = new IssueList();
        Footprint f = Assert.Single(FootprintGenerator.Generate(Describe(Radial()), "C", RadialPads(), Rotation.None, HouseRule.Profile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Pad p1 = f.Pads.Single(p => p.Designator == "1");
        Assert.Equal((1.5, 2.0, 0.8), (p1.Width, p1.Height, p1.Drill!.Diameter));

        // Silkscreen: a circle on the body (5 mm nominal) and, being polarised, a filled cathode
        // segment beyond pad 2 (request 20261212-2330) in place of the pin-1 dot.
        FootprintArc circle = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Equal((Vec2.Zero, 2.5), (circle.Centre, circle.Radius));
        FootprintPolygon segment = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
        Assert.All(segment.Points, v => Assert.True(v.X > f.Pads.Single(p => p.Designator == "2").Bounds.Max.X, $"{v}"));
        Assert.Contains(f.On(FootprintLayer.TopAssembly), g => g is FootprintArc { Radius: 2.5 });
    }

    [Theory]
    [InlineData("""{ "b": 2.0 }""", "package.dims.b")]
    [InlineData("""{ "A1": 12 }""", "package.dims.A1")]
    public void Radial_dimensions_that_cannot_be_built_are_errors(string change, string path)
    {
        PackageDefinition p = Radial();
        foreach ((string key, System.Text.Json.JsonElement value) in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, System.Text.Json.JsonElement>>(change)!)
        {
            p.Dims[key] = value.GetDouble();
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("radial")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Axial_leads_must_clear_the_body_to_bend_down()
    {
        // e must be at least L(max) + 2b(nom): 5.2 + 2 × 0.785 = 6.77.
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("axial")!.Describe(Axial(6.5), issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.e");
        Assert.NotNull(PackageFamilies.Find("axial")!.Describe(Axial(7.62), new IssueList()));
    }

    [Fact]
    public void Axial_footprint_marks_pin_1_with_a_bold_bar_on_the_body_s_end()
    {
        var issues = new IssueList();
        Footprint f = Assert.Single(FootprintGenerator.Generate(Describe(Axial()), "D", AxialPads(), Rotation.None, HouseRule.Profile(), issues)).Footprint;
        Assert.Equal(new Vec2(-5.08, 0), f.Pads.Single(p => p.Designator == "1").Centre);
        Assert.Equal(PadShape.Rectangle, f.Pads.Single(p => p.Designator == "1").Shape);
        // The body (4.65 mm nominal) has a polarity bar across its pin-1 end, like the cathode band.
        var style = HouseRule.Profile().Footprint;
        FootprintLine bar = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => l.Width == style.SilkscreenPolarityLineWidth);
        Assert.Equal((-2.325, -2.325), (bar.Start.X, bar.End.X));
        Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
    }

    [Fact]
    public void Axial_body_has_a_band_at_pin_1_and_leads_down_through_both_holes()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Axial(), "DO41", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal([-5.08, 5.08], body.Terminals.OrderBy(t => t.X).Select(t => Math.Round(t.X, 6)));
        Assert.Contains("'band'", body.StepText, StringComparison.Ordinal);
        Assert.Contains(body.Notes, n => n.StartsWith("assumed L1 = 3 mm", StringComparison.Ordinal));
    }

    [Fact]
    public void A_glass_axial_body_is_translucent_amber_with_a_black_band()
    {
        // onsemi 1N914 DO-35 (request 20261214-1600): amber glass, a black cathode band.
        PackageDefinition glass = Axial();
        glass.Params!["material"] = System.Text.Json.JsonSerializer.SerializeToElement("glass");
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(glass, "DO35", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        BodyLens lens = Assert.Single(body.Lenses);
        Assert.Equal(0.6, lens.Opacity);
        Assert.Empty(BodyGenerator.Generate(Axial(), "DO41", new IssueList())!.Lenses);
    }

    [Fact]
    public void The_stripe_colour_paints_an_axial_band()
    {
        PackageDefinition red = Axial();
        red.Body = new BodyOptions { StripeColour = "#C00000" };
        string plain = BodyGenerator.Generate(Axial(), "DO41", new IssueList())!.StepText;
        string painted = BodyGenerator.Generate(red, "DO41", new IssueList())!.StepText;
        Assert.NotEqual(plain, painted);
        Assert.Contains("0.752941", painted, StringComparison.Ordinal);
    }
    /// <summary>ST TO-220 dual gauge, DS0422 Rev 38 Table 19.</summary>
    internal static PackageDefinition To220(string parameters = "{}") => PackageFamilyTests.Package("to-220", new()
    {
        ["A"] = Dimension.Range(4.40, 4.60), ["D"] = Dimension.Range(15.25, 15.75), ["E"] = Dimension.Range(10.0, 10.40), ["F"] = Dimension.Range(1.23, 1.32),
        ["H1"] = Dimension.Range(6.20, 6.60), ["J1"] = Dimension.Range(2.40, 2.72), ["Q"] = Dimension.Range(2.65, 2.95), ["P"] = Dimension.Range(3.75, 3.85),
        ["e"] = Dimension.Range(2.40, 2.70), ["b"] = Dimension.Range(0.61, 0.88), ["b1"] = Dimension.Range(1.14, 1.70), ["c"] = Dimension.Range(0.48, 0.70),
        ["L"] = Dimension.Range(13.0, 14.0), ["L1"] = Dimension.Range(3.50, 3.93),
    }, parameters);

    internal static ManufacturerLandPattern To220Pads() => new() { PadWidth = 2.4, PadLength = 1.8, Drill = 1.3, Shape = PadShapeName.Obround, Pin1Shape = PadShapeName.Rect };

    [Fact]
    public void To220_leads_run_down_Y_from_pin_1_at_the_top_in_front_of_the_tab()
    {
        // x = A/2 − J1 − c/2 = 2.25 − 2.56 − 0.295 = −0.605; e = 2.55 (nominal of 2.40–2.70).
        PackageGeometry g = Describe(To220());
        Assert.Equal(new Vec2(-0.605, 2.55), At(g, "1"));
        Assert.Equal(new Vec2(-0.605, 0), At(g, "2"));
        Assert.Equal(new Vec2(-0.605, -2.55), At(g, "3"));
        Assert.Equal(3.715, g.Standoff, 6);
        Assert.Equal(3.715 + 15.75, g.Height, 6);
    }

    [Fact]
    public void To220_omitted_places_are_skipped_in_the_numbering()
    {
        PackageGeometry g = Describe(To220("""{ "omit": [2] }"""));
        Assert.Equal(["1", "2"], g.Points.Select(p => p.Designator));
        Assert.Equal(-2.55, At(g, "2").Y, 6);
    }

    [Theory]
    [InlineData("J1", 4.5, "package.dims.J1")]
    [InlineData("Q", 7.0, "package.dims.Q")]
    [InlineData("F", 5.0, "package.dims.F")]
    public void To220_dimensions_that_cannot_be_built_are_errors(string dim, double value, string path)
    {
        PackageDefinition p = To220();
        p.Dims[dim] = value;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("to-220")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void To220_body_stands_on_its_shoulders_with_its_leads_through_the_board()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(To220(), "TO220", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(3, body.Terminals.Count);
        Assert.All(body.Terminals, t => Assert.Equal(-0.605, t.X, 6));

        // The STEP template (5a08af0) assumes only its cosmetic top chamfer and lead bend radius.
        Assert.All(body.Notes.Where(n => n.StartsWith("assumed", StringComparison.Ordinal)), n => Assert.Matches("^assumed (top chamfer|bend radius)", n));
    }
}
