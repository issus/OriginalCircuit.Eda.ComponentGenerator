using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Breakaway pin headers on the STEP library's template: vertical and right angle, through-hole and
/// surface mount. Rows run down Y, row 1 on the left and pin 1 at its top; a right-angle insulator
/// lies to the right of its holes, and one row's surface-mount feet alternate, pin 1's to the right.
/// </summary>
public class PinHeaderStyleTests
{
    private static PackageDefinition Header(Dictionary<string, Dimension> dims, string parameters) => PackageFamilyTests.Package("pin-header", dims, parameters);

    private static PackageDefinition RightAngle(int rows = 2) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 5.08, ["L"] = 3.0, ["L1"] = 6.0, ["L2"] = 1.5, ["E"] = 2.54 },
        $$"""{ "pins": 5, "rows": {{rows}}, "style": "right-angle" }""");

    private static PackageDefinition SurfaceMount(int rows, double span) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["E1"] = span },
        $$"""{ "pins": 6, "rows": {{rows}}, "mount": "smd" }""");

    private static PackageGeometry Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g!;
    }

    private static Footprint Generate(PackageDefinition p, ManufacturerLandPattern? pads = null)
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(Describe(p), "HDR", pads, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        // The manufacturer's pads when given, or the house rule, or else IPC nominal.
        return (results.FirstOrDefault(r => r.Footprint.Variant == FootprintVariant.Manufacturer) ?? results.Single(r => r.Footprint.Variant == FootprintVariant.IpcNominal)).Footprint;
    }

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "HDR", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body;
    }

    /// <summary>Every body terminal's contact lies on the footprint's pad of the same number.</summary>
    private static void TerminalsOnPads(BodyResult body, Footprint f)
    {
        Assert.Equal(f.Pads.Count, body.Terminals.Count);
        Assert.All(body.Terminals, t => Assert.True(
            f.Pads.Single(p => p.Designator == t.Name).Bounds.Contains(new Vec2(t.X, t.Y), 1e-3),
            $"terminal {t.Name} at ({t.X}, {t.Y}) is off its pad"));
    }

    [Fact]
    public void A_right_angle_header_lies_right_of_its_holes_and_the_courtyard_takes_in_its_posts()
    {
        PackageGeometry g = Describe(RightAngle());

        // The nearest holes are at x 1.27: the insulator's rear 1.5 beyond, 2.54 deep, the posts 6.0 further.
        Assert.Equal(2.77, g.Outline!.Min(v => v.X), 6);
        Assert.Equal(5.31, g.Outline!.Max(v => v.X), 6);
        Assert.Equal(6.35, g.Outline!.Max(v => v.Y), 6);
        Footprint f = Generate(RightAngle());
        FootprintLine[] courtyard = [.. f.Graphics.OfType<FootprintLine>().Where(l => l.Layer == FootprintLayer.TopCourtyard)];
        Assert.True(courtyard.Max(l => Math.Max(l.Start.X, l.End.X)) >= 11.31 - 1e-6, "the courtyard reaches past the posts' tips");
        Assert.Equal(new Vec2(-1.27, 5.08), f.Pads.Single(p => p.Designator == "1").Centre);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_right_angle_header_s_body_terminals_sit_on_their_holes(int rows)
    {
        PackageDefinition p = RightAngle(rows);
        TerminalsOnPads(Body(p), Generate(p));
    }

    [Fact]
    public void Several_rows_of_vertical_posts_are_named_by_place()
    {
        PackageDefinition p = ThroughHoleFamilyTests.Header();
        TerminalsOnPads(Body(p), Generate(p, ThroughHoleFamilyTests.HeaderPads()));
    }

    [Fact]
    public void One_row_of_surface_mount_feet_alternates_pin_1_to_the_right()
    {
        PackageGeometry g = Describe(SurfaceMount(1, 5.0));
        LeadRow right = g.Rows.Single(r => r.Side == PackageSide.Right), left = g.Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(["1", "3", "5"], right.Leads.Select(l => l.Designator).Order(StringComparer.Ordinal));
        Assert.Equal(["2", "4", "6"], left.Leads.Select(l => l.Designator).Order(StringComparer.Ordinal));

        // The feet reach E1/2 out; each foot's flat runs from its post's outer face to the tip.
        Assert.Equal(2.5, right.TipDistance.Nominal, 6);
        Assert.Equal(2.5 - 0.32, right.TerminalLength.Nominal, 6);

        PackageDefinition p = SurfaceMount(1, 5.0);
        Footprint f = Generate(p, new ManufacturerLandPattern { PadWidth = 1.0, PadLength = 3.0, RowSpacing = 3.0 });
        Assert.Equal(new Vec2(1.5, 6.35), f.Pads.Single(x => x.Designator == "1").Centre);
        Assert.Equal(new Vec2(-1.5, 3.81), f.Pads.Single(x => x.Designator == "2").Centre);
        TerminalsOnPads(Body(p), f);
    }

    [Fact]
    public void Two_rows_of_surface_mount_feet_run_outward()
    {
        PackageDefinition p = SurfaceMount(2, 7.5);
        Footprint f = Generate(p, new ManufacturerLandPattern { PadWidth = 1.0, PadLength = 2.5, RowSpacing = 5.5 });
        Assert.Equal(new Vec2(-2.75, 6.35), f.Pads.Single(x => x.Designator == "1").Centre);
        Assert.Equal(new Vec2(2.75, 6.35), f.Pads.Single(x => x.Designator == "2").Centre);
        TerminalsOnPads(Body(p), f);
    }

    [Theory]
    [InlineData("""{ "pins": 4, "rows": 3, "rowMounts": ["through-hole", "smd", "through-hole"] }""", null, "package.params.rowMounts")]
    [InlineData("""{ "pins": 4, "rows": 2, "rowMounts": ["smd"] }""", null, "package.params.rowMounts")]
    [InlineData("""{ "pins": 4, "rows": 2, "mount": "smd", "rowMounts": ["smd", "smd"] }""", null, "package.params.rowMounts")]
    [InlineData("""{ "pins": 4 }""", "Dc", "package.dims.Ec")]
    [InlineData("""{ "pins": 4, "style": "right-angle" }""", "Dc", "package.dims.Dc")]
    [InlineData("""{ "pins": 4 }""", "L3", "package.dims.L3")]
    [InlineData("""{ "pins": 4, "rows": 3, "mount": "smd" }""", null, "package.params.rows")]
    [InlineData("""{ "pins": 4, "mount": "smd" }""", null, "package.dims.L")]
    [InlineData("""{ "pins": 4, "style": "right-angle" }""", null, "package.dims.A2")]
    [InlineData("""{ "pins": 4 }""", "L1", "package.dims.L1")]
    [InlineData("""{ "pins": 4 }""", "E1", "package.dims.E1")]
    public void Dimensions_and_styles_that_don_t_go_together_are_refused(string parameters, string? extra, string path)
    {
        var dims = new Dictionary<string, Dimension> { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0 };
        if (extra is not null)
        {
            dims[extra] = 6.0;
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(Header(dims, parameters), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_surface_mount_header_gets_ipc_gull_wing_lands_from_its_feet()
    {
        var issues = new IssueList();
        PackageDefinition p = SurfaceMount(1, 5.0);
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(Describe(p), "HDR", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal([FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost], results.Select(r => r.Footprint.Variant));

        // Nominal: Z 5.812 → 6.0 over the toes (JT 0.35), G 0.2 between the rows' heels, which
        // stay under the insulator, where the feet start: not clipped at its edge.
        Footprint f = results[1].Footprint;
        Pad one = f.Pads.Single(x => x.Designator == "1");
        Assert.Equal(new Vec2(1.55, 6.35), one.Centre);
        Assert.Equal(2.9, one.Width, 6);
        Assert.Equal(new Vec2(-1.55, 3.81), f.Pads.Single(x => x.Designator == "2").Centre);
        Assert.All(results, r => TerminalsOnPads(Body(p), r.Footprint));
    }

    private static PackageDefinition RightAngleSmd(int rows, double? foot = null) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 5.08, ["E"] = 2.54, ["L1"] = 6.0, ["L2"] = 1.5, ["L3"] = foot ?? 1.0 },
        $$"""{ "pins": 5, "rows": {{rows}}, "mount": "smd", "style": "right-angle" }""");

    [Fact]
    public void One_row_of_right_angle_feet_runs_away_from_the_insulator()
    {
        PackageGeometry g = Describe(RightAngleSmd(1));
        LeadRow row = Assert.Single(g.Rows);
        Assert.Equal(PackageSide.Left, row.Side);
        Assert.Equal(5, row.Leads.Count);
        Assert.Equal(1.0, row.TipDistance.Nominal, 6);
        Assert.Null(g.ManufacturerOnly);
        PackageDefinition p = RightAngleSmd(1);
        Footprint f = Generate(p);
        Assert.True(f.Pads.All(x => x.Centre.X < 0 && x.Drill is null), "the lands lie left of the posts");
        TerminalsOnPads(Body(p), f);
    }

    [Fact]
    public void Two_rows_of_right_angle_feet_run_outward_short_of_the_insulator()
    {
        PackageDefinition p = RightAngleSmd(2);
        Footprint f = Generate(p);
        Assert.True(f.Pads.Single(x => x.Designator == "1").Centre.X < -1.27);
        Assert.True(f.Pads.Single(x => x.Designator == "2").Centre.X > 1.27);
        TerminalsOnPads(Body(p), f);

        // The last row's feet run toward the insulator, 1.5 behind them: a 1.4 foot would reach it.
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(RightAngleSmd(2, 1.4), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L3");
    }

    private static PackageDefinition Mixed(string mounts, int rows) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["L"] = 3.0, ["L3"] = 3.0 },
        $$"""{ "pins": 5, "rows": {{rows}}, "rowMounts": {{mounts}} }""");

    /// <summary>The manufacturer's pads for a mixed header: feet lands and holes, row 1 on the left.</summary>
    private static ManufacturerLandPattern MixedPads(PackageGeometry g) => new()
    {
        Pads =
        [
            .. g.AllLeads.Select(x => new ManufacturerPad
            {
                Number = x.Lead.Designator,
                X = x.Row.TipCentre(x.Lead, x.Row.TipDistance.Nominal - 1.25).X,
                Y = x.Row.TipCentre(x.Lead, x.Row.TipDistance.Nominal - 1.25).Y,
                Width = 2.5,
                Height = 1.0,
            }),
            .. g.Points.Select(x => new ManufacturerPad { Number = x.Designator, X = x.Centre.X, Y = x.Centre.Y, Width = 1.6, Height = 1.6, Drill = 1.0, Shape = PadShapeName.Circle }),
        ],
    };

    [Theory]
    [InlineData("""["smd", "through-hole"]""", 2)]
    [InlineData("""["smd", "through-hole", "smd"]""", 3)]
    public void A_mixed_header_s_outer_rows_are_feet_and_the_rest_holes(string mounts, int rows)
    {
        PackageDefinition p = Mixed(mounts, rows);
        PackageGeometry g = Describe(p);
        Assert.Equal(5 * (rows - 1), g.AllLeads.Count());
        Assert.Equal(5, g.Points.Count);
        Assert.All(g.Points, x => Assert.Equal(rows == 2 ? 1.27 : 0, x.Centre.X, 6));
        Assert.NotNull(g.ManufacturerOnly);

        // No IPC land pattern for the holes: the manufacturer's pattern, pad by pad.
        var issues = new IssueList();
        FootprintGenerator.Generate(g, "HDR", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");
        Footprint f = Generate(p, MixedPads(g));
        Assert.Equal(5, f.Pads.Count(x => x.Drill is not null));
        TerminalsOnPads(Body(p), f);
    }

    [Fact]
    public void A_pick_and_place_cap_sets_the_height_and_takes_in_the_courtyard()
    {
        PackageDefinition p = Header(
            new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0, ["Dc"] = 5.0, ["Ec"] = 7.0, ["Ac"] = 7.0 },
            """{ "pins": 2, "rows": 2 }""");
        PackageGeometry g = Describe(p);
        Assert.Equal(9.54, g.Height, 6);
        Assert.Equal(new Rect2(new Vec2(-3.5, -2.54), new Vec2(3.5, 2.54)), g.Extent);
        Footprint f = Generate(p);
        FootprintLine[] courtyard = [.. f.Graphics.OfType<FootprintLine>().Where(l => l.Layer == FootprintLayer.TopCourtyard)];
        Assert.True(courtyard.Max(l => Math.Max(l.Start.X, l.End.X)) >= 3.5, "the courtyard takes in the cap");
        PackageDefinition bare = Header(new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0 }, """{ "pins": 2, "rows": 2 }""");
        Assert.True(Body(p).StepText.Length > Body(bare).StepText.Length, "the body carries the cap");

        // The cap's top must clear the posts.
        var issues = new IssueList();
        p.Dims["Ac"] = 5.0;
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.Ac");
    }

    /// <summary>The posts take body.terminalFinish in place of their gold (request 20261222-0300 item 1).</summary>
    [Fact]
    public void The_posts_take_the_terminal_finish()
    {
        string? gold = OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(ThroughHoleFamilyTests.Header(), "X", new IssueList())?.StepText;
        PackageDefinition p = ThroughHoleFamilyTests.Header();
        p.Body = new BodyOptions { TerminalFinish = TerminalFinish.Tin };
        var issues = new IssueList();
        string? tin = OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(p, "X", issues)?.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(gold, tin);
        Assert.Contains("matte tin", tin!, StringComparison.Ordinal);
    }

    /// <summary>R sets a right-angle header's bend behind the insulator (request 20261222-0300 item 2), and only there.</summary>
    [Fact]
    public void A_right_angle_header_takes_its_bend_radius()
    {
        PackageDefinition bent = RightAngle();
        bent.Dims["R"] = 1.0;
        Assert.NotEqual(Body(RightAngle()).StepText, Body(bent).StepText);

        var issues = new IssueList();
        PackageDefinition vertical = Header(new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0, ["R"] = 1.0 }, """{ "pins": 2 }""");
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(vertical, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.R");
    }

    /// <summary>Gold where the posts mate and tin on the tails (request 20261222-0230 item 1, STEP 4ee9bc9).</summary>
    [Fact]
    public void The_posts_take_mating_and_tail_finishes()
    {
        PackageDefinition p = ThroughHoleFamilyTests.Header();
        string gold = Body(p).StepText;
        p.Body = new BodyOptions { MatingFinish = TerminalFinish.Gold, TailFinish = TerminalFinish.Tin };
        string split = Body(p).StepText;
        Assert.NotEqual(gold, split);
        Assert.Contains("matte tin", split, StringComparison.Ordinal);
    }

    /// <summary>One row's feet all to one side (Sullins VWTD; request 20261222-0230 item 3): IPC lands on that side.</summary>
    [Theory]
    [InlineData("right")]
    [InlineData("left")]
    public void One_row_s_feet_run_to_one_side(string side)
    {
        PackageDefinition p = Header(
            new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["E1"] = 5.0 },
            $$"""{ "pins": 6, "mount": "smd", "footDirections": ["{{side}}"] }""");
        Footprint f = Generate(p);
        Assert.All(f.Pads, pad => Assert.True(side == "right" ? pad.Centre.X > 0 : pad.Centre.X < 0, $"pad {pad.Designator} at {pad.Centre.X}"));
        TerminalsOnPads(Body(p), f);
    }

    /// <summary>
    /// Two right-angle SMD rows both running away from the insulator (Harwin M22-543): the second
    /// row's feet turn in under the header, so the footprint is the maker's.
    /// </summary>
    [Fact]
    public void Feet_turned_in_under_the_header_take_the_maker_s_pattern()
    {
        PackageDefinition p = Header(
            new() { ["e"] = 2.0, ["eR"] = 2.0, ["b"] = 0.5, ["A"] = 4.5, ["L1"] = 4.0, ["L2"] = 1.5, ["E"] = 3.0, ["L3"] = 1.0 },
            """{ "pins": 4, "rows": 2, "mount": "smd", "style": "right-angle", "footDirections": ["left", "left"] }""");
        var issues = new IssueList();
        FootprintGenerator.Generate(Describe(p), "HDR", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("turned in", StringComparison.Ordinal));
        Assert.Equal(8, Body(p).Terminals.Count);
    }

    [Theory]
    [InlineData("""{ "pins": 6, "mount": "smd", "footDirections": ["left", "right"] }""")]
    [InlineData("""{ "pins": 6, "rows": 2, "mount": "smd", "footDirections": ["alternating", "right"] }""")]
    [InlineData("""{ "pins": 6, "footDirections": ["left"] }""")]
    [InlineData("""{ "pins": 6, "mount": "smd", "footDirections": ["up"] }""")]
    public void Bad_foot_directions_are_refused(string parameters)
    {
        Dictionary<string, Dimension> dims = new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18 };
        dims[parameters.Contains("smd", StringComparison.Ordinal) ? "E1" : "L"] = parameters.Contains("smd", StringComparison.Ordinal) ? 7.5 : 3.0;
        PackageDefinition p = Header(dims, parameters);
        var issues = new IssueList();
        PackageFamilies.Find("pin-header")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.StartsWith("package.params.footDirections", StringComparison.Ordinal));
    }

    /// <summary>Locating pegs in the header's non-plated holes (request 20261222-0230 item 2, STEP c03a7d3).</summary>
    [Fact]
    public void Pegs_go_in_their_holes()
    {
        PackageDefinition plain = SurfaceMount(2, 7.5);
        PackageDefinition p = SurfaceMount(2, 7.5);
        p.Holes = [new NonPlatedHoleDefinition { X = 0, Y = 4.5, Diameter = 1.1, Peg = new PegDefinition { Diameter = 1.0, Length = 1.5, TipChamfer = 0.2 } }];
        Footprint f = Generate(p);
        Pad hole = Assert.Single(f.Pads, pad => pad.Drill is { Plated: false });
        Assert.Equal(new Vec2(0, 4.5), hole.Centre);
        Assert.NotEqual(Body(plain).StepText, Body(p).StepText);

        // A peg wider than its hole is refused.
        var issues = new IssueList();
        p.Holes[0].Peg!.Diameter = 1.2;
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.holes[0].peg");
    }

    /// <summary>Feet bent round from their posts (request 20261222-0300 item 2, STEP 2a69b60): the insulator stands above the bends.</summary>
    [Fact]
    public void Feet_bend_round_from_their_posts()
    {
        PackageDefinition p = SurfaceMount(1, 5.0);
        p.Dims["Rf"] = 0.6;
        Assert.Equal(0.92, Describe(p).Standoff, 6);
        BodyResult body = Body(p);
        Assert.NotEqual(Body(SurfaceMount(1, 5.0)).StepText, body.StepText);
        TerminalsOnPads(body, Generate(p));

        var issues = new IssueList();
        p.Dims["Rf"] = 0.3;
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.Rf");
    }

    /// <summary>
    /// The feet's span keeps its tolerance in the IPC calculation, and a single row's alternating
    /// lands, never facing each other, are not pushed apart to the pad spacing (request 20261222-0300 item 4).
    /// </summary>
    [Fact]
    public void Smd_lands_keep_the_span_tolerance_and_alternate_freely()
    {
        PackageDefinition p = Header(
            new() { ["e"] = 1.27, ["b"] = Dimension.Range(0.38, 0.42), ["A"] = 6.0, ["A2"] = 2.5, ["E1"] = Dimension.Range(4.9, 5.3) },
            """{ "pins": 6, "mount": "smd" }""");
        var issues = new IssueList();
        FootprintResult n = FootprintGenerator.Generate(Describe(p), "HDR", null, Rotation.None, new StyleProfile(), issues).Single(r => r.Footprint.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(n.Notes, x => x.Contains("L=4.9..5.3", StringComparison.Ordinal));
        Assert.DoesNotContain(n.Notes, x => x.Contains("G raised", StringComparison.Ordinal));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void A_right_angle_header_draws_each_post_seen_from_above()
    {
        // Request 20261222-0225 (Sullins GRPB, Harwin M20): the tails from the far row back to the
        // insulator's rear (2.77) and the mating posts from its front (5.31) to the tips (11.31),
        // 0.64 wide, chamfered 0.15 at the tip; one outline a place for the two rows.
        PackageGeometry g = Describe(RightAngle());
        Assert.Equal(10, g.LeadOutlines.Count);
        Assert.Contains(g.LeadOutlines, o => o.SequenceEqual([new Vec2(2.77, 0.32), new Vec2(-1.59, 0.32), new Vec2(-1.59, -0.32), new Vec2(2.77, -0.32)]));
        Assert.Contains(g.LeadOutlines, o => o.SequenceEqual([new Vec2(5.31, 0.32), new Vec2(11.16, 0.32), new Vec2(11.31, 0.17), new Vec2(11.31, -0.17), new Vec2(11.16, -0.32), new Vec2(5.31, -0.32)]));

        Footprint f = Generate(RightAngle());
        var style = new StyleProfile().Footprint;
        List<FootprintLine> silk = [.. f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>()];
        Assert.Contains(silk, l => l.Start == new Vec2(5.31, 0.32) && l.End == new Vec2(11.16, 0.32));
        Assert.Contains(silk, l => l.Start.Y == 0.32 && l.Start.X == 2.77 && l.End.X < 2.77 && l.End.X > 1.27);

        // Nothing on the silkscreen comes within the pad clearance.
        Assert.All(silk, l => Assert.All(f.Pads, p =>
        {
            Rect2 keep = p.Bounds.Inflate(style.SilkscreenToPadClearance + (l.Width / 2) - 1e-6);
            Assert.False(keep.Contains((l.Start + l.End) * 0.5, 0) || keep.Contains(l.Start, 0) || keep.Contains(l.End, 0), $"silk {l.Start}-{l.End} on pad {p.Designator}");
        }));

        // The assembly drawing carries the posts whole: the tail runs under the far row's pad.
        List<FootprintLine> assembly = [.. f.On(FootprintLayer.TopAssembly).OfType<FootprintLine>()];
        Assert.Contains(assembly, l => l.Start == new Vec2(2.77, 0.32) && l.End == new Vec2(-1.59, 0.32));
    }

    [Fact]
    public void A_vertical_header_shows_no_posts_beyond_its_pads()
    {
        Assert.Empty(Describe(SurfaceMount(2, 7.0)).LeadOutlines);
        Assert.Empty(Describe(Header(new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["L"] = 3.0 }, """{ "pins": 4, "rows": 1 }""")).LeadOutlines);
    }

    [Fact]
    public void A_surface_mount_right_angle_header_draws_its_posts_clear_of_the_lands()
    {
        PackageDefinition p = Header(new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 5.08, ["L1"] = 6.0, ["L2"] = 1.5, ["E"] = 2.54 }, """{ "pins": 4, "rows": 1, "style": "right-angle", "mount": "smd" }""");
        Assert.Equal(8, Describe(p).LeadOutlines.Count);
        Footprint f = Generate(p);
        double clear = new StyleProfile().Footprint.SilkscreenToPadClearance;
        List<FootprintLine> silk = [.. f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>()];
        Assert.Contains(silk, l => l.Start.X > 5 && l.Start.Y == 0.32 + 1.27);
        Assert.All(silk, l => Assert.All(f.Pads, pad => Assert.False(pad.Bounds.Inflate(clear + (l.Width / 2) - 1e-6).Contains((l.Start + l.End) * 0.5, 0), $"silk {l.Start}-{l.End} on pad {pad.Designator}")));
    }
}
