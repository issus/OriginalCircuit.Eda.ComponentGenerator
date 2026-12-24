using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// IPC-7351 lands for a custom part's surface pads given by their feet (requests 20261223-0405 and
/// 20261223-0525): Samtec's LSHM right-angle connectors, whose two rows of toes point the same way,
/// and an HDMI receptacle's feet beside plated shell slots.
/// </summary>
public class CustomFootTests
{
    private static readonly IReadOnlyList<string> s_levels = ["-L", "-N", "-M"];

    private static ManufacturerPad Foot(string number, FootLeadType type, double toe, Dimension x, Dimension y, Dimension width, Dimension length, FootPoint? at = FootPoint.Toe) =>
        new() { Number = number, Foot = new FootDefinition { LeadType = type, Toe = toe, X = x, Y = y, Width = width, Length = length, At = at } };

    private static List<FootprintResult> Generate(List<ManufacturerPad> pads, out IssueList issues, Dictionary<string, Dimension>? dims = null, Action<ManufacturerLandPattern>? change = null, List<NonPlatedHoleDefinition>? holes = null, BoardEdgeDefinition? edge = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", dims ?? new() { ["D"] = 7.8, ["E"] = 14.7, ["A"] = 5.1 });
        p.Holes = holes;
        p.BoardEdge = edge;
        var mfr = new ManufacturerLandPattern { Pads = pads };
        change?.Invoke(mfr);
        issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(p, issues)!;
        return [.. FootprintGenerator.Generate(g, "X", mfr, Rotation.None, new StyleProfile(), issues)];
    }

    private static Rect2 Land(FootprintResult r, string number) => r.Footprint.Pads.Single(p => p.Designator == number).Bounds;

    private static void Same(Rect2 expected, Rect2 actual, string what)
    {
        double worst = new[] { expected.Min.X - actual.Min.X, expected.Min.Y - actual.Min.Y, expected.Max.X - actual.Max.X, expected.Max.Y - actual.Max.Y }.Max(Math.Abs);
        Assert.True(worst < 1e-6, $"{what}: expected {expected}, got {actual}");
    }

    /// <summary>Two rows of ten of the twenty contacts of LSHM-120-DH, from the print: the body centre 0.25 behind the pegs.</summary>
    private static List<ManufacturerPad> Lshm(FootLeadType type, double far, double near, double farLength, double nearLength) =>
    [
        .. Enumerable.Range(0, 10).SelectMany(i => new[]
        {
            Foot($"{(2 * i) + 1}", type, 90, 2.25 - (0.5 * i), Dimension.Tolerance(far, 0.13), 0.2, Dimension.Tolerance(farLength, 0.13)),
            Foot($"{(2 * i) + 2}", type, 90, 2.25 - (0.5 * i), Dimension.Tolerance(near, 0.13), 0.2, Dimension.Tolerance(nearLength, 0.13)),
        }),
    ];

    /// <summary>Feet given one by one get exactly the lands their family gives them, at every level.</summary>
    [Fact]
    public void Feet_of_a_standard_package_get_the_familys_lands()
    {
        foreach (PackageDefinition family in new[] { PackageFamilyTests.So14(), PackageFamilyTests.Qfp(8, 8) })
        {
            var issues = new IssueList();
            PackageGeometry g = PackageFamilies.Find(family.Family)!.Describe(family, issues)!;
            List<FootprintResult> expected = [.. FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues)];

            var pads = new List<ManufacturerPad>();
            foreach ((LeadRow row, Lead lead) in g.AllLeads)
            {
                double toe = row.Side switch { PackageSide.Right => 0, PackageSide.Top => 90, PackageSide.Left => 180, _ => 270 };
                Dimension tip = row.TipDistance, place = toe >= 180 ? new Dimension(-tip.Max, -tip.Nominal, -tip.Min) : tip;
                bool alongX = toe is 0 or 180;
                pads.Add(Foot(lead.Designator, FootLeadType.GullWing, toe, alongX ? place : lead.Offset, alongX ? lead.Offset : place, lead.Width ?? row.TerminalWidth, row.TerminalLength));
            }

            Dimension d = g.BodyWidth, e = g.BodyLength;
            List<FootprintResult> actual = Generate(pads, out IssueList found, new() { ["D"] = d, ["E"] = e, ["A"] = 1.6 });
            Assert.False(found.HasErrors, string.Join("; ", found.All));
            Assert.Equal(expected.Select(r => r.Footprint.Name), actual.Select(r => r.Footprint.Name));
            foreach ((FootprintResult want, FootprintResult got) in expected.Zip(actual))
            {
                foreach (Pad pad in want.Footprint.Pads)
                {
                    Same(pad.Bounds, Land(got, pad.Designator), $"{family.Family} {want.Footprint.Name} pad {pad.Designator}");
                }
            }
        }
    }

    /// <summary>
    /// Both rows' toes to the back: every land runs past its own toe by the toe goal and its heel by
    /// the heel goal. The near row at N, by hand: Z/2 = 2.12 + 0.35 + √(0.52² + 0.1² + 0.05²)/2 = 2.736,
    /// up to 2.8; heel 1.258 − 0.15 − √(0.637² + 0.1² + 0.05²)/2 = 0.785, down to 0.75.
    /// </summary>
    [Fact]
    public void Rows_whose_toes_point_the_same_way_are_each_measured_from_their_own_ends()
    {
        List<FootprintResult> results = Generate(Lshm(FootLeadType.GullWing, far: 5.10, near: 2.25, farLength: 1.12, nearLength: 1.05), out IssueList issues);
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        Assert.Equal(s_levels.Select(l => "X" + l), results.Select(r => r.Footprint.Name));

        (double Lo, double Hi, double Width)[] near = [(0.85, 2.6, 0.25), (0.75, 2.8, 0.3), (0.65, 3.0, 0.3)];
        for (int i = 0; i < 3; i++)
        {
            Rect2 land = Land(results[i], "2");
            Assert.Equal(near[i].Lo, land.Min.Y, 6);
            Assert.Equal(near[i].Hi, land.Max.Y, 6);
            Assert.Equal(near[i].Width, land.Width, 6);
            Assert.Equal(2.25, land.Centre.X, 6);

            // The far row's feet start outside the body's back face (3.9), so their heels stop at it.
            Assert.Equal(3.9, Land(results[i], "1").Min.Y, 6);
            Assert.True(Land(results[i], "1").Max.Y > 5.10 + new[] { 0.15, 0.35, 0.55 }[i], "the toe goal is past the toe");
        }

        Assert.Contains(results[1].Notes, n => n.Contains("Table 3-3", StringComparison.Ordinal) && n.Contains("pads 2, 4,", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(180)]
    [InlineData(270)]
    public void Turning_a_foot_turns_its_lands(int toe)
    {
        Dictionary<string, Dimension> square = new() { ["D"] = 4, ["E"] = 4, ["A"] = 2 };
        List<FootprintResult> up = Generate([Foot("1", FootLeadType.Butt, 90, 0.7, Dimension.Tolerance(1.1, 0.1), Dimension.Tolerance(0.4, 0.05), Dimension.Tolerance(0.6, 0.1), FootPoint.Centre)], out _, square);
        Rotation turn = Rotation.FromDegrees(toe - 90);
        Vec2 at = turn.Apply(new Vec2(0.7, 1.1));
        Dimension Along(double v) => Dimension.Tolerance(v, 0.1);
        bool alongX = toe is 0 or 180;
        List<FootprintResult> turned = Generate([Foot("1", FootLeadType.Butt, toe, alongX ? Along(at.X) : at.X, alongX ? at.Y : Along(at.Y), Dimension.Tolerance(0.4, 0.05), Dimension.Tolerance(0.6, 0.1), FootPoint.Centre)], out _, square);
        for (int i = 0; i < 3; i++)
        {
            Same(Rect2.Bounding([.. Land(up[i], "1").Corners.Select(turn.Apply)]), Land(turned[i], "1"), $"{toe} degrees, level {i}");
        }
    }

    /// <summary>
    /// LSHM-RH's upright legs end in 0.75 x 0.20 faces at 0.50 pitch: Table 3-10's side goals don't
    /// fit between them, which is a warning, and its toe and heel goals nearly meet between the rows,
    /// which are kept the least copper gap apart.
    /// </summary>
    [Fact]
    public void Butt_goals_that_do_not_fit_are_cut_and_said()
    {
        List<FootprintResult> results = Generate(Lshm(FootLeadType.Butt, far: 4.425, near: 1.545, farLength: 0.75, nearLength: 0.75), out IssueList issues);
        Issue warning = Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("Table 3-10's side fillets", warning.Message, StringComparison.Ordinal);
        foreach (FootprintResult r in results)
        {
            Rect2 near = Land(r, "2"), far = Land(r, "1");
            Assert.Equal(0.3, near.Width, 6);
            Assert.True(far.Min.Y - near.Max.Y >= 0.2 - 1e-6, $"{r.Footprint.Name}: {far.Min.Y - near.Max.Y} between the rows");
            Assert.True(near.Max.Y >= 1.545 && far.Min.Y <= 3.675, "each land still covers its foot");
        }

        Assert.Contains(issues.All, i => i.Message.Contains("cut back to keep 0.2 mm", StringComparison.Ordinal));
    }

    [Fact]
    public void Pad_sizes_beside_the_feet_make_the_makers_pattern_too_and_copper_alone_stays()
    {
        List<ManufacturerPad> pads = Lshm(FootLeadType.GullWing, 5.10, 2.25, 1.12, 1.05);
        foreach (ManufacturerPad p in pads)
        {
            (p.X, p.Y, p.Width, p.Height) = (p.Foot!.X!.Value.Nominal, p.Foot.Y!.Value.Nominal, 0.28, 1.6);
        }

        pads.Add(new ManufacturerPad { Number = "S", X = 7, Y = -2, Width = 1.2, Height = 0.8 });
        pads.Add(new ManufacturerPad { Number = "MP", X = -7, Y = -2, Width = 1.5, Height = 1.5, Drill = 0.9, Lead = 0.7, Shape = PadShapeName.Circle });
        List<FootprintResult> results = Generate(pads, out IssueList issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["X", "X-L", "X-N", "X-M"], results.Select(r => r.Footprint.Name));
        Assert.Equal(1.6, Land(results[0], "2").Height, 6);
        Assert.Equal(2.05, Land(results[2], "2").Height, 6);
        foreach (FootprintResult r in results)
        {
            Same(Rect2.Centred(new Vec2(7, -2), 1.2, 0.8), Land(r, "S"), r.Footprint.Name);
        }

        // The drilled pad takes the through-hole levels in the same footprints.
        Assert.Equal([0.9, 0.85, 0.9, 0.95], results.Select(r => r.Footprint.Pads.Single(p => p.Designator == "MP").Drill!.Diameter), (a, b) => Math.Abs(a - b) < 1e-6);
    }

    [Fact]
    public void The_drawings_offset_moves_the_feet()
    {
        List<FootprintResult> plain = Generate(Lshm(FootLeadType.GullWing, 5.10, 2.25, 1.12, 1.05), out _);
        List<FootprintResult> moved = Generate(Lshm(FootLeadType.GullWing, 5.35, 2.50, 1.12, 1.05), out _, change: m => m.OffsetY = -0.25);
        for (int i = 0; i < 3; i++)
        {
            Same(Land(plain[i], "1"), Land(moved[i], "1"), "far row");
            Same(Land(plain[i], "2"), Land(moved[i], "2"), "near row");
        }
    }

    [Fact]
    public void A_land_too_near_a_peg_hole_is_warned_about()
    {
        // 0.9 mm below the near row's feet: clear of the feet, not of their lands.
        Generate(Lshm(FootLeadType.GullWing, 5.10, 2.25, 1.12, 1.05), out IssueList issues, holes: [new NonPlatedHoleDefinition { X = 0.25, Y = 0.1, Diameter = 1.1 }]);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("less than the 0.2 mm minimum", StringComparison.Ordinal));
    }

    /// <summary>
    /// Amphenol SV 9311-60039 (request 20261224-0607), an edge-launch connector whose legs run from the
    /// board edge at y -2.5019: no foot type's land goes past the edge, and the rest of the land stays.
    /// </summary>
    [Theory]
    [InlineData(FootLeadType.FlatLug)]
    [InlineData(FootLeadType.GullWing)]
    [InlineData(FootLeadType.BottomOnly)]
    [InlineData(FootLeadType.Butt)]
    public void Lands_are_cut_at_the_board_edge(FootLeadType type)
    {
        const double at = -2.5019;
        List<ManufacturerPad> pads =
        [
            Foot("1", type, 270, -1.8034, Dimension.Tolerance(-3.4925, 0.127), 0.3048, Dimension.Tolerance(0.9906, 0.127)),
            Foot("2", type, 270, 1.8034, Dimension.Tolerance(-3.4925, 0.127), 0.3048, Dimension.Tolerance(0.9906, 0.127)),
        ];
        Dictionary<string, Dimension> body = new() { ["D"] = 3, ["E"] = 16.9672, ["A"] = 1.9558 };
        List<FootprintResult> whole = Generate(pads, out _, body), cut = Generate(pads, out IssueList issues, body, edge: new BoardEdgeDefinition { Y = at });
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        for (int i = 0; i < 3; i++)
        {
            Rect2 before = Land(whole[i], "1"), after = Land(cut[i], "1");
            Assert.True(before.Max.Y > at + 0.05, $"{s_levels[i]} ended at {before.Max.Y}, short of the edge");
            Same(new Rect2(before.Min, before.Max with { Y = at }), after, s_levels[i]);
            Assert.Contains(cut[i].Notes, n => n.Contains("cut at the board edge (y = -2.502)", StringComparison.Ordinal));
            Assert.DoesNotContain(whole[i].Notes, n => n.Contains("board edge", StringComparison.Ordinal));
        }
    }

    /// <summary>The edge cuts a toe's fillet or a side's too, whichever way round the board lies, and a land clear of it stays.</summary>
    [Fact]
    public void The_board_edge_cuts_whichever_end_or_side_of_a_land_runs_past_it()
    {
        List<ManufacturerPad> pads =
        [
            Foot("1", FootLeadType.FlatLug, 180, -2.5, -1, 0.5, 1),
            Foot("2", FootLeadType.FlatLug, 90, -2.3, 1.5, 0.4, 1),
            Foot("3", FootLeadType.FlatLug, 0, 2.5, -1, 0.5, 1),
        ];
        List<FootprintResult> whole = Generate(pads, out _), cut = Generate(pads, out IssueList issues, edge: new BoardEdgeDefinition { X = -2.52 });
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        for (int i = 0; i < 3; i++)
        {
            foreach (string number in new[] { "1", "2" })
            {
                Rect2 before = Land(whole[i], number);
                Same(before with { Min = before.Min with { X = Math.Max(before.Min.X, -2.52) } }, Land(cut[i], number), $"{s_levels[i]} pad {number}");
            }

            Same(Land(whole[i], "3"), Land(cut[i], "3"), $"{s_levels[i]} pad 3");
        }

        Assert.Equal(-2.52, Land(cut[2], "1").Min.X, 6);
        Assert.Equal(-2.52, Land(cut[2], "2").Min.X, 6);
    }

    [Fact]
    public void A_foot_past_the_board_edge_is_warned_about_once_and_keeps_its_land()
    {
        List<ManufacturerPad> pads =
        [
            Foot("1", FootLeadType.FlatLug, 270, -1, -3, 0.4, 1),
            Foot("2", FootLeadType.FlatLug, 270, 1, -3, 0.4, 1),
            Foot("3", FootLeadType.FlatLug, 90, 0, 3, 0.4, 1),
        ];
        List<FootprintResult> whole = Generate(pads, out _), cut = Generate(pads, out IssueList issues, edge: new BoardEdgeDefinition { Y = -1.9 });
        Issue warning = Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal("package.boardEdge", warning.Path);
        Assert.StartsWith("The feet of pads 3 are not on the same side of the board edge (y = -1.9)", warning.Message, StringComparison.Ordinal);
        Same(Land(whole[1], "3"), Land(cut[1], "3"), "pad 3");
        Assert.Equal(-1.9, Land(cut[1], "1").Max.Y, 6);
    }

    [Fact]
    public void Opposite_feet_keep_the_least_gap_between_their_heels()
    {
        // Bottom-only heel goals would close 0.5 mm between the feet.
        List<FootprintResult> results = Generate(
        [
            Foot("1", FootLeadType.BottomOnly, 180, -1.25, 0, 0.8, 1.0),
            Foot("2", FootLeadType.BottomOnly, 0, 1.25, 0, 0.8, 1.0),
        ], out IssueList issues, new() { ["D"] = 1.6, ["E"] = 2.5, ["A"] = 1 });
        Assert.False(issues.HasErrors);
        foreach (FootprintResult r in results)
        {
            Assert.Equal(0.2, Land(r, "2").Min.X - Land(r, "1").Max.X, 6);
        }
    }

    [Theory]
    [InlineData("leadType", "foot.leadType")]
    [InlineData("toe", "foot.toe")]
    [InlineData("x", "foot.x")]
    [InlineData("across", "foot.x")]
    [InlineData("width", "foot.width")]
    [InlineData("length", "foot.length")]
    [InlineData("drill", "pads[0].drill")]
    [InlineData("rotation", "pads[0].rotation")]
    [InlineData("half", "pads[0].height")]
    [InlineData("some", "pads[1].width")]
    [InlineData("turned", "manufacturer.rotation")]
    [InlineData("family", "pads[0].foot")]
    public void A_foot_that_cannot_be_read_is_an_error(string wrong, string path)
    {
        List<ManufacturerPad> pads = [.. Lshm(FootLeadType.GullWing, 5.10, 2.25, 1.12, 1.05).Take(2)];
        FootDefinition foot = pads[0].Foot!;
        var mfr = new ManufacturerLandPattern { Pads = pads };
        PackageDefinition package = PackageFamilyTests.Package("custom", new() { ["D"] = 7.8, ["E"] = 14.7, ["A"] = 5.1 });
        switch (wrong)
        {
            case "leadType": foot.LeadType = null; break;
            case "toe": foot.Toe = 45; break;
            case "x": foot.X = null; break;
            case "across": foot.X = Dimension.Tolerance(1, 0.1); break;
            case "width": foot.Width = 0; break;
            case "length": foot.Length = null; break;
            case "drill": pads[0].Drill = 0.5; break;
            case "rotation": pads[0].Rotation = 45; break;
            case "half": pads[0].Width = 1; break;
            case "some": (pads[0].Width, pads[0].Height) = (1, 1); break;
            case "turned": mfr.Rotation = 90; break;
            default: package = PackageFamilyTests.So14(); break;
        }

        var issues = new IssueList();
        DefinitionValidator.Validate(new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Package = package,
            LandPatterns = new LandPatternsDefinition { Manufacturer = mfr },
            Orientation = new OrientationDefinition { Rotation = 0 },
        }, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(path, StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_definition_with_feet_alone_makes_the_three_levels_and_a_body_on_its_feet()
    {
        const string Json = """
            {
              "outputs": ["pcblib", "step"],
              "part": { "manufacturer": "Samtec", "partNumber": "FEET", "category": "Connectors" },
              "package": { "family": "custom", "name": "FEET", "dims": { "D": 4, "E": 6, "A": 2 } },
              "landPatterns": { "manufacturer": { "pads": [
                { "number": "1", "foot": { "leadType": "gull-wing", "toe": 90, "at": "toe", "x": -1, "y": { "nom": 2.8, "tol": 0.1 }, "width": 0.4, "length": { "nom": 1, "tol": 0.1 } } },
                { "number": "2", "foot": { "leadType": "gull-wing", "toe": 90, "x": 1, "y": 2.3, "width": 0.4, "length": 1 } }
              ] } },
              "orientation": { "rotation": 0 }
            }
            """;
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.Equal(["SAMTEC FEET-L", "SAMTEC FEET-N", "SAMTEC FEET-M"], result.Manifest!.Footprints.Select(f => f.Name));
        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("pin 1 1", step, StringComparison.Ordinal);
        Assert.Contains("pin 2 2", step, StringComparison.Ordinal);
    }
}
