using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The rf-transformer family (request 20261222-0130) against Mini-Circuits DB714 (TCP-2-10+, 98-DB
/// Rev. S), MACOM MAPD-011007 (Rev. V7 p.5) and MACOM MABA-011056 (the STEP template's gull-wing
/// example), and its body from the STEP library's RfTransformer template.
/// </summary>
public class RfTransformerFamilyTests
{
    /// <summary>DB714: wrapped strips, numbered clockwise as drawn (1-2-3 along the top, 6 under 1).</summary>
    internal static PackageDefinition Db714(string extra = "") => PackageFamilyTests.Package("rf-transformer", new()
    {
        ["D"] = Dimension.Tolerance(3.81, 0.127), ["E"] = Dimension.Tolerance(4.06, 0.127), ["A"] = 4.06,
        ["b"] = Dimension.Tolerance(0.71, 0.127), ["L"] = new Dimension(0.791, 1.02, 1.147), ["c"] = 0.1, ["e"] = 1.27,
    }, $$"""{ "terminalStyle": "wrapped", "clockwise": true{{extra}} }""");

    /// <summary>MAPD-011007: castellated, 4.25 square, clockwise.</summary>
    internal static PackageDefinition Mapd011007() => PackageFamilyTests.Package("rf-transformer", new()
    {
        ["D"] = Dimension.Tolerance(4.25, 0.2), ["E"] = Dimension.Tolerance(4.25, 0.2), ["A"] = Dimension.Tolerance(2.93, 0.2),
        ["b"] = Dimension.Tolerance(0.89, 0.2), ["L"] = Dimension.Tolerance(1.04, 0.2), ["e"] = 1.27,
    }, """{ "terminalStyle": "castellated", "clockwise": true }""");

    /// <summary>MABA-011056: gull-wing leads, a ring core, place 2 empty and the rest keeping their numbers.</summary>
    internal static PackageDefinition Maba011056() => PackageFamilyTests.Package("rf-transformer", new()
    {
        ["D"] = Dimension.Tolerance(4.22, 0.1), ["E"] = Dimension.Tolerance(5.39, 0.1), ["E1"] = Dimension.Tolerance(3.60, 0.1), ["A"] = 3.63,
        ["b"] = Dimension.Tolerance(0.50, 0.05), ["L"] = Dimension.Tolerance(0.50, 0.1), ["e"] = 1.50,
    }, """{ "terminalStyle": "gull-wing", "omit": [2], "numbering": "places", "core": "ring" }""");

    /// <summary>MACOM MABA-011094 (the STEP template's example): a core along the rows, place 5 empty, pin 2 not connected.</summary>
    internal static PackageDefinition Maba011094() => PackageFamilyTests.Package("rf-transformer", new()
    {
        ["D"] = Dimension.Tolerance(3.81, 0.1), ["E"] = Dimension.Tolerance(3.81, 0.1), ["A"] = 2.79,
        ["b"] = Dimension.Tolerance(0.76, 0.05), ["L"] = Dimension.Tolerance(0.64, 0.1), ["e"] = 1.27,
    }, """{ "terminalStyle": "castellated", "clockwise": true, "omit": [5], "unwired": ["2"], "coreAxis": "along" }""");

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("rf-transformer")!.Describe(p, issues), issues);
    }

    private static Dictionary<string, (double X, double Y)> Places(PackageGeometry g) =>
        g.Rows.SelectMany(r => r.Leads.Select(l => (l.Designator, r.Side, l.Offset, Tip: r.TipDistance.Nominal)))
            .ToDictionary(x => x.Designator, x => x.Side switch
            {
                PackageSide.Left => (-x.Tip, x.Offset),
                PackageSide.Right => (x.Tip, x.Offset),
                PackageSide.Top => (x.Offset, x.Tip),
                _ => (x.Offset, -x.Tip),
            });

    [Fact]
    public void A_clockwise_part_runs_along_the_top_and_back_along_the_bottom()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Db714());
        Assert.True(g is not null, string.Join("; ", issues.All));
        Dictionary<string, (double X, double Y)> at = Places(g);
        Assert.Equal((-1.27, 2.03), at["1"]);
        Assert.Equal((0, 2.03), at["2"]);
        Assert.Equal((1.27, 2.03), at["3"]);
        Assert.Equal((1.27, -2.03), at["4"]);
        Assert.Equal((-1.27, -2.03), at["6"]);

        // The base: D along the rows (X here), E − 2c across them.
        Assert.Equal(3.81, g.BodyLength.Nominal, 6);
        Assert.Equal(3.86, g.BodyWidth.Nominal, 6);
        Assert.All(g.Rows, r => Assert.Equal(LeadType.Chip, r.LeadType));
    }

    [Fact]
    public void By_default_the_rows_are_on_the_left_and_right_numbered_down_the_left()
    {
        (PackageGeometry? g, _) = Describe(Db714(""", "clockwise": false"""));
        Dictionary<string, (double X, double Y)> at = Places(g!);
        Assert.Equal((-2.03, 1.27), at["1"]);
        Assert.Equal((-2.03, -1.27), at["3"]);
        Assert.Equal((2.03, -1.27), at["4"]);
        Assert.Equal((2.03, 1.27), at["6"]);
        Assert.Equal(3.86, g!.BodyLength.Nominal, 6);
    }

    [Fact]
    public void Each_terminal_style_takes_its_own_land_goals()
    {
        Assert.All(Describe(Mapd011007()).Geometry!.Rows, r => Assert.Equal(LeadType.Castellated, r.LeadType));
        PackageGeometry gull = Describe(Maba011056()).Geometry!;
        Assert.All(gull.Rows, r => Assert.Equal(LeadType.GullWing, r.LeadType));
        Assert.Equal(["1", "3", "4", "5", "6"], Places(gull).Keys.Order(StringComparer.Ordinal));
        Assert.Equal(4.25, Describe(Mapd011007()).Geometry!.BodyWidth.Nominal, 6);
    }

    [Theory]
    [InlineData("castellated", """, "terminalStyle": "castellated" }""", "E1", 4.0, null)]
    [InlineData("wrapped", "", "E1", 3.5, null)]
    [InlineData("gull-wing", """, "terminalStyle": "gull-wing" }""", "E1", null, null)]
    [InlineData("A1", "", "A1", null, 0.1)]
    public void Inconsistent_outlines_are_errors(string why, string style, string path, double? e1, double? a1)
    {
        _ = why;
        PackageDefinition p = Db714(style.Length == 0 ? "" : style.TrimEnd('}', ' '));
        if (e1 is double w)
        {
            p.Dims["E1"] = w;
        }

        if (a1 is double s)
        {
            p.Dims["A1"] = s;
        }

        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.Null(g);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{path}");
    }

    [Fact]
    public void A_wrapped_base_width_gives_the_strip_thickness()
    {
        PackageDefinition p = Db714();
        p.Dims.Remove("c");
        p.Dims["E1"] = 3.86;
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.True(g is not null, string.Join("; ", issues.All));
        Assert.Equal(0.1, OriginalCircuit.Eda.ComponentGenerator.Packages.Families.RfTransformerFamily.Thickness(p)!.Value, 6);
    }

    [Fact]
    public void Unknown_unwired_terminals_and_a_missing_pitch_are_errors()
    {
        (_, IssueList unwired) = Describe(Db714(""", "unwired": ["7"]"""));
        Assert.Contains(unwired.All, i => i.Path == "package.params.unwired[0]");
        PackageDefinition p = Db714();
        p.Dims.Remove("e");
        (_, IssueList pitch) = Describe(p);
        Assert.Contains(pitch.All, i => i.Path == "package.dims.e");
        (_, IssueList crowded) = Describe(Db714(""", "pinsPerSide": 4"""));
        Assert.Contains(crowded.All, i => i.Path == "package.dims.D");
    }

    public static TheoryData<string> Bodies => ["db714", "mapd", "maba", "maba-011094"];

    [Theory]
    [MemberData(nameof(Bodies))]
    public void The_body_s_terminals_sit_on_the_lands(string which)
    {
        PackageDefinition p = which switch { "db714" => Db714(), "mapd" => Mapd011007(), "maba" => Maba011056(), _ => Maba011094() };
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.True(body is not null, string.Join("; ", issues.All));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Dictionary<string, (double X, double Y)> lands = Places(Describe(p).Geometry!);
        Assert.Equal(lands.Keys.Order(StringComparer.Ordinal), body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        foreach (BodyTerminal t in body.Terminals)
        {
            // Same side and place: the terminal's centre is on its land's centre line, inside the tip.
            (double x, double y) = lands[t.Name];
            Assert.True(Math.Sign(t.X) == Math.Sign(x) || Math.Abs(x) < 1e-9, $"terminal {t.Name} at ({t.X}, {t.Y}), land at ({x}, {y})");
            Assert.True(Math.Sign(t.Y) == Math.Sign(y) || Math.Abs(y) < 1e-9, $"terminal {t.Name} at ({t.X}, {t.Y}), land at ({x}, {y})");
            Assert.True(Math.Abs(x) < 1e-9 ? Math.Abs(t.X) < 1e-6 : Math.Abs(t.Y - y) < 1e-6 || Math.Abs(t.X - x) < 1e-6, $"terminal {t.Name} at ({t.X}, {t.Y}), land at ({x}, {y})");
        }
    }

    [Fact]
    public void The_pin_1_mark_and_finish_reach_the_body()
    {
        var plain = new IssueList();
        string? unmarked = BodyGenerator.Generate(Db714(), "X", plain)?.StepText;
        PackageDefinition p = Db714(""", "topHatThickness": 0.3""");
        p.Body = new BodyOptions { Pin1Dot = true, Pin1MarkAt = new PointDefinition { X = -0.8, Y = 0.8 }, TerminalFinish = TerminalFinish.Gold, Colour = "#2E7340" };
        var issues = new IssueList();
        string? marked = BodyGenerator.Generate(p, "X", issues)?.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.NotNull(marked);
        Assert.NotEqual(unmarked, marked);
    }

    /// <summary>
    /// MAPD-011007's orientation dot is on the laminate's underside, by pin 6 (request
    /// 20261222-0200): pin1Surface puts it there and implies the mark.
    /// </summary>
    [Fact]
    public void The_pin_1_mark_can_go_on_the_base()
    {
        string? Step(Pin1Surface surface, PointDefinition? at)
        {
            PackageDefinition p = Mapd011007();
            p.Body = new BodyOptions { Pin1Surface = surface, Pin1MarkAt = at };
            var issues = new IssueList();
            string? step = BodyGenerator.Generate(p, "X", issues)?.StepText;
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
            return step;
        }

        string? under = Step(Pin1Surface.BaseUnderside, new PointDefinition { X = -1.27, Y = -0.8 });
        Assert.NotNull(under);
        Assert.NotEqual(under, Step(Pin1Surface.BaseTop, null));
        Assert.NotEqual(under, BodyGenerator.Generate(Mapd011007(), "X", new IssueList())?.StepText);
    }

    /// <summary>
    /// Every body takes the finish: gold terminals on a photorelay (request 20261219-2200), NiPdAu
    /// leads on a SOIC (20261221-2300 item 2), gold balls.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Other_bodies_take_the_terminal_finish(bool grid)
    {
        PackageDefinition Make() => grid ? BgaFamilyTests.Ufbga64() : PackageFamilyTests.So14();
        string? tin = BodyGenerator.Generate(Make(), "X", new IssueList())?.StepText;
        PackageDefinition p = Make();
        p.Body = new BodyOptions { TerminalFinish = TerminalFinish.Gold };
        var issues = new IssueList();
        string? gold = BodyGenerator.Generate(p, "X", issues)?.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.terminalFinish");
        Assert.NotEqual(tin, gold);
        Assert.Contains("gold", gold!, StringComparison.OrdinalIgnoreCase);
    }
}
