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

public class BgaFamilyTests
{
    /// <summary>ST UFBGA64 (A019): DS12232 Rev 5, Table 85.</summary>
    internal static PackageDefinition Ufbga64(string parameters = """{ "rows": 8, "columns": 8 }""", double ball = 0.28, double pitch = 0.5, double size = 5.0) =>
        PackageFamilyTests.Package("bga", new()
        {
            ["D"] = size, ["E"] = size, ["A"] = new Dimension(null, null, 0.6),
            ["b"] = new Dimension(ball - 0.05, ball, ball + 0.05), ["e"] = pitch,
        }, parameters);

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (new BgaFamily().Describe(p, issues), issues);
    }

    [Theory]
    [InlineData(0, "A")]
    [InlineData(7, "H")]
    [InlineData(8, "J")]
    [InlineData(19, "Y")]
    [InlineData(20, "AA")]
    [InlineData(39, "AY")]
    [InlineData(40, "BA")]
    public void Rows_are_lettered_without_I_O_Q_S_X_and_Z(int index, string name)
    {
        // IPC-7351 (2005) §14.2.5 and JEDEC: the letters I, O, Q, S, X and Z are not used.
        Assert.Equal(name, BgaFamily.RowName(index));
        Assert.Equal(index, BgaFamily.RowIndex(name));
    }

    [Fact]
    public void Ball_names_parse_to_row_and_column()
    {
        Assert.Equal((21, 11), BgaFamily.Parse("AB12"));
        Assert.Equal((0, 0), BgaFamily.Parse("a1"));
        Assert.Null(BgaFamily.Parse("I3"));
        Assert.Null(BgaFamily.Parse("A0"));
        Assert.Null(BgaFamily.Parse("12"));
        Assert.Null(BgaFamily.Parse("A"));
    }

    [Fact]
    public void A1_is_at_the_top_left_with_rows_down_and_columns_right()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ufbga64());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(g?.Grid);
        Assert.Equal(64, g.Points.Count);
        Assert.Equal(new Vec2(-1.75, 1.75), g.Points.Single(b => b.Designator == "A1").Centre);
        Assert.Equal(new Vec2(1.75, 1.75), g.Points.Single(b => b.Designator == "A8").Centre);
        Assert.Equal(new Vec2(-1.75, 1.25), g.Points.Single(b => b.Designator == "B1").Centre);
        Assert.Equal(new Vec2(1.75, -1.75), g.Points.Single(b => b.Designator == "H8").Centre);
        Assert.Equal("A1", g.Pin1Designator);
        Assert.Equal(new Vec2(-1.75, 1.75), g.Pin1Position);
        Assert.Equal(5.0, g.BodyLength.Nominal);
        Assert.Equal(0.6, g.Height);
    }

    [Fact]
    public void Omit_takes_names_and_rectangles()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ufbga64("""{ "rows": 8, "columns": 8, "omit": ["C3:F6", "H8"] }"""));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        var names = g!.Designators.ToHashSet();
        Assert.Equal(64 - 16 - 1, names.Count);
        Assert.DoesNotContain("C3", names);
        Assert.DoesNotContain("F6", names);
        Assert.DoesNotContain("H8", names);
        Assert.Contains("B3", names);
        Assert.Contains("G6", names);
    }

    [Theory]
    [InlineData("""{ "rows": 8, "columns": 8, "omit": ["I3"] }""", "package.params.omit[0]")]
    [InlineData("""{ "rows": 8, "columns": 8, "omit": ["J1"] }""", "package.params.omit[0]")]
    [InlineData("""{ "rows": 8, "columns": 8, "omit": ["A1:H8"] }""", "package.params.omit")]
    [InlineData("""{ "rows": 11, "columns": 8 }""", "package.params.rows")]
    [InlineData("""{ "rows": 0, "columns": 8 }""", "package.params.rows")]
    [InlineData("""{ "columns": 8 }""", "package.params.rows")]
    public void Bad_grids_are_errors_at_their_path(string parameters, string path)
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ufbga64(parameters));
        Assert.Null(g);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Errors_elsewhere_in_the_definition_do_not_hide_the_package_checks()
    {
        var issues = new IssueList();
        issues.Error("pins[0].role", "An earlier error.");
        Assert.Null(new BgaFamily().Describe(Ufbga64("""{ "rows": 8, "columns": 8, "omit": ["I3"] }"""), issues));
        Assert.Contains(issues.All, i => i.Path == "package.params.omit[0]");
    }

    [Fact]
    public void More_balls_than_pins_allowed_is_an_error()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Ufbga64("""{ "rows": 70, "columns": 70 }""", ball: 0.3, pitch: 0.5, size: 36));
        Assert.Null(g);
        Assert.Contains(issues.All, i => i.Message.Contains("4096", StringComparison.Ordinal));
    }

    [Theory]
    // IPC-7351 (2005) Table 14-3 (nominal land) and Table 14-5 (land at LMC and MMC).
    [InlineData(0.50, 1.0, 0.35, 0.40, 0.45)]
    [InlineData(0.25, 0.4, 0.17, 0.20, 0.20)]
    [InlineData(0.30, 0.5, 0.20, 0.25, 0.25)]
    // Not listed: the nearest ball's reduction (0.30 mm, 20%) → 0.224 → 0.22, with that ball's spread
    // (MMC at the nominal, LMC 0.05 below).
    [InlineData(0.28, 0.5, 0.17, 0.22, 0.22)]
    // EPC's 0.264 mm bumps (library parts 1482, 1471): as 0.25 mm, 20% → 0.21, MMC at the nominal and
    // LMC 0.03 below, 0.24 apart at 0.45 pitch rather than 0.19.
    [InlineData(0.264, 0.5, 0.18, 0.21, 0.21)]
    public void Lands_follow_IPC_7351_tables_14_3_and_14_5(double ball, double pitch, double least, double nominal, double most)
    {
        PackageGeometry g = Describe(Ufbga64(ball: ball, pitch: pitch, size: (pitch * 8) + 1)).Geometry!;
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "BGA", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal([least, nominal, most], results.Select(r => r.Footprint.Pads[0].Width));
        Assert.All(results, r => Assert.All(r.Footprint.Pads, p => Assert.Equal(PadShape.Circle, p.Shape)));
        Assert.All(results, r => Assert.Equal(64, r.Footprint.Pads.Count));
    }

    [Fact]
    public void Lands_keep_the_minimum_spacing_at_fine_pitch()
    {
        // NXP 98ASA00676D (request 20261219-2345 item 2): a 0.26 mm ball at 0.4 pitch takes 0.21
        // lands at N and M, 0.19 apart; they are cut to 0.20, L's 0.18 left as it is.
        PackageGeometry g = Describe(Ufbga64(ball: 0.26, pitch: 0.4, size: 4.2)).Geometry!;
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "BGA", null, Rotation.None, new StyleProfile(), issues);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal([0.18, 0.2, 0.2], results.Select(r => r.Footprint.Pads[0].Width));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "package.dims.b" && i.Message.Contains("cut to 0.2", StringComparison.Ordinal));
    }

    [Fact]
    public void Footprint_has_courtyard_a_pin_1_dot_and_a_chamfer_beside_A1()
    {
        PackageGeometry g = Describe(Ufbga64()).Geometry!;
        var style = new StyleProfile();
        Footprint n = FootprintGenerator.Generate(g, "BGA", null, Rotation.None, style, new IssueList())[1].Footprint;

        // Courtyard: the 5 mm body grown by the 0.25 mm area-array excess (nominal).
        var courtyard = n.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }).ToList();
        Assert.Equal(2.75, courtyard.Max(p => p.X), 6);
        Assert.Equal(-2.75, courtyard.Min(p => p.Y), 6);

        // The dot left of the body level with row A, and a chamfer in the A1 corner, clear of ball A1.
        Footprints.MarkingTests.AssertPin1Marks(g, n);
        FootprintArc dot = Assert.Single(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Equal(1.75, dot.Centre.Y, 6);
        Assert.True(dot.Centre.X < -2.5 - style.Footprint.SilkscreenLineWidth, $"{dot.Centre}");
    }

    [Fact]
    public void Manufacturer_lands_are_round_at_every_ball_and_close_lands_are_noted_not_warned()
    {
        // ST WLCSP25: Dpad 0.225 mm at 0.4 mm pitch (DS12232 Rev 5, Table 77) leaves 0.175 mm.
        PackageGeometry g = Describe(Ufbga64("""{ "rows": 5, "columns": 5 }""", ball: 0.25, pitch: 0.4, size: 2.4)).Geometry!;
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadWidth = 0.225 };
        Footprint m = FootprintGenerator.Generate(g, "WLCSP", mfr, Rotation.None, new StyleProfile(), issues)[0].Footprint;
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Assert.Equal(25, m.Pads.Count);
        Assert.All(m.Pads, p => Assert.Equal((0.225, 0.225, PadShape.Circle), (p.Width, p.Height, p.Shape)));
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        Assert.Contains(issues.All, i => i.Message.Contains("40 pairs", StringComparison.Ordinal));
    }

    [Fact]
    public void Body_puts_a_terminal_under_every_ball()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Ufbga64("""{ "rows": 8, "columns": 8, "omit": ["D4:E5"] }"""), "BGA", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(60, body.Terminals.Count);
        BodyTerminal a1 = body.Terminals.Single(t => t.Name == "A1");
        Assert.Equal((-1.75, 1.75), (a1.X, a1.Y));
        Assert.Equal(0.6, body.Height, 6);
        Assert.Contains("'cap'", body.StepText, StringComparison.Ordinal);
        Assert.Contains("substrate", body.StepText, StringComparison.Ordinal);

        BodyResult wafer = BodyGenerator.Generate(Ufbga64("""{ "rows": 8, "columns": 8, "kind": "wafer-level" }"""), "WLCSP", new IssueList())!;
        Assert.Contains("'die'", wafer.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("substrate", wafer.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void F_and_G_place_the_grid_off_the_body_centre()
    {
        // Request 20261211-0710: ST gives the first row and column from the body's edges.
        PackageDefinition p = Ufbga64();
        p.Dims["F"] = 0.8;
        p.Dims["G"] = 0.72;
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        PointTerminal a1 = g!.Points.Single(x => x.Designator == "A1"), h8 = g.Points.Single(x => x.Designator == "H8");
        Assert.Equal(-2.5 + 0.8, a1.Centre.X, 6);
        Assert.Equal(2.5 - 0.72, a1.Centre.Y, 6);
        Assert.Equal(-1.7 + 3.5, h8.Centre.X, 6);
        Assert.Equal(1.78 - 3.5, h8.Centre.Y, 6);

        var bodyIssues = new IssueList();
        Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", bodyIssues));
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
    }

    [Theory]
    [InlineData("F", 0.1)]
    [InlineData("F", 1.4)]
    [InlineData("G", 0.1)]
    public void An_offset_putting_balls_off_the_body_is_refused(string name, double value)
    {
        PackageDefinition p = Ufbga64();
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{name}");
    }

    [Fact]
    public void A2_sets_the_body_thickness_apart_from_the_balls()
    {
        // ST VFBGA (DS14791 Table 133; request 20261211-2215): A 1.00 max, A1 0.21, A2 0.51-0.62.
        PackageDefinition p = Ufbga64();
        p.Dims["A"] = new Dimension(null, null, 1.0);
        p.Dims["A1"] = 0.21;
        p.Dims["A2"] = Dimension.Range(0.51, 0.62);
        var issues = new IssueList();
        Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        p.Dims["A2"] = 0.9;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.A2");
    }

    /// <summary>
    /// ST WLCSP68 B0JP (DS14861 Table 137; request 20261211-2215): 68 balls staggered on a 15-row
    /// by 9-column half-pitch grid, rows 0.175 and columns 0.30375 apart, nearest balls 0.35 apart.
    /// </summary>
    private static PackageDefinition B0jp() => PackageFamilyTests.Package("bga", new()
    {
        ["D"] = 3.11, ["E"] = 3.17, ["A"] = new Dimension(null, null, 0.58), ["A1"] = 0.175,
        ["b"] = Dimension.Tolerance(0.23, 0.03), ["e"] = 0.30375, ["eD"] = 0.175,
    }, """{ "rows": 15, "columns": 9, "staggered": true, "kind": "wafer-level" }""");

    [Fact]
    public void A_staggered_array_holds_balls_at_alternate_places_from_A1()
    {
        (PackageGeometry? g, IssueList issues) = Describe(B0jp());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(68, g!.Points.Count);
        Assert.Contains(g.Points, x => x.Designator == "A1");
        Assert.Contains(g.Points, x => x.Designator == "B2");
        Assert.DoesNotContain(g.Points, x => x.Designator is "A2" or "B1");
        Assert.Contains(g.Points, x => x.Designator == "R9");
    }

    [Fact]
    public void A_staggered_array_gets_ipc_lands_and_a_body()
    {
        (PackageGeometry? g, _) = Describe(B0jp());
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, results.Count);
        Assert.All(results, r => Assert.Equal(68, r.Footprint.Pads.Count));

        var bodyIssues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(B0jp(), "X", bodyIssues));
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
        Assert.Equal(68, body.Terminals.Select(t => t.Name).Distinct().Count());
    }

    [Fact]
    public void A_staggered_array_still_refuses_balls_wider_than_their_neighbours_distance()
    {
        PackageDefinition p = B0jp();
        p.Dims["b"] = 0.36;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.b");
    }

    [Fact]
    public void A_negative_mask_expansion_makes_a_solder_mask_defined_ball_land()
    {
        // TI YCJ0008 (request 20261219-2330): a 0.18 mask opening over 0.25 copper.
        (PackageGeometry? g, _) = Describe(Ufbga64());
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadWidth = 0.25, Shape = PadShapeName.Circle, MaskExpansion = -0.035 };
        Footprint f = FootprintGenerator.Generate(g!, "X", mfr, Rotation.None, new StyleProfile(), issues).Single(r => r.Footprint.Variant == FootprintVariant.Manufacturer).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(f.Pads, p => Assert.Equal(0.18, p.Width + (2 * p.SolderMaskExpansion!.Value), 6));
    }

    [Fact]
    public void A_uniform_manufacturer_pattern_carries_its_mask_and_paste_expansion()
    {
        // ST VFBGA178 (DS14791 Table 135; request 20261211-2215): Dpad 0.40, Dsm 0.470.
        (PackageGeometry? g, _) = Describe(Ufbga64());
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadWidth = 0.40, MaskExpansion = 0.035, PasteExpansion = 0.0375 };
        Footprint f = FootprintGenerator.Generate(g!, "X", mfr, Rotation.None, new StyleProfile(), issues).Single(r => r.Footprint.Variant == FootprintVariant.Manufacturer).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(f.Pads, p => Assert.Equal(0.035, p.SolderMaskExpansion));
        Assert.All(f.Pads, p => Assert.Equal(0.0375, p.PasteExpansion));

        Footprint plain = FootprintGenerator.Generate(g!, "X", new ManufacturerLandPattern { PadWidth = 0.40 }, Rotation.None, new StyleProfile(), new IssueList())
            .Single(r => r.Footprint.Variant == FootprintVariant.Manufacturer).Footprint;
        Assert.All(plain.Pads, p => Assert.NotEqual(0.035, p.SolderMaskExpansion));
        Assert.All(plain.Pads, p => Assert.NotEqual(0.0375, p.PasteExpansion));
    }

    /// <summary>
    /// ST WLCSP-208 B0KC (DS14102 Rev 5 §6.5; request 20261212-0030): 208 balls staggered on 16 rows
    /// by 26 half-pitch columns, row A on the even columns, so A1 is empty and A2 is the corner ball.
    /// </summary>
    private static PackageDefinition B0kc(string parameters = """{ "rows": 16, "columns": 26, "staggered": true, "staggerStart": "A2", "kind": "wafer-level" }""") =>
        PackageFamilyTests.Package("bga", new()
        {
            ["D"] = Dimension.Tolerance(5.6, 0.02), ["E"] = Dimension.Tolerance(5.8, 0.02), ["A"] = new Dimension(null, null, 0.58), ["A1"] = 0.17,
            ["b"] = Dimension.Tolerance(0.23, 0.03), ["e"] = 0.175, ["eD"] = 0.3031,
        }, parameters);

    [Fact]
    public void A_staggered_array_can_start_at_A2()
    {
        (PackageGeometry? g, IssueList issues) = Describe(B0kc());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(208, g!.Points.Count);
        Assert.Contains(g.Points, x => x.Designator == "A2");
        Assert.Contains(g.Points, x => x.Designator == "B1");
        Assert.DoesNotContain(g.Points, x => x.Designator is "A1" or "B2");

        var bodyIssues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(B0kc(), "X", bodyIssues));
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
        Assert.Equal(g.Points.Select(x => x.Designator).Order(StringComparer.Ordinal), body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_stagger_start_needs_a_staggered_array()
    {
        Assert.Contains(Describe(B0kc("""{ "rows": 16, "columns": 26, "staggerStart": "A2" }""")).Issues.All,
            i => i.Severity == IssueSeverity.Error && i.Path == "package.params.staggerStart");
    }
}
