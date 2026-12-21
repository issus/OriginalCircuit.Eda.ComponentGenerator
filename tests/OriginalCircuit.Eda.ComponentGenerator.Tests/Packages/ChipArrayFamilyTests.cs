using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Chip arrays (request 20261214-1300): wider end terminations (b1), terminations that meet at
/// their tolerance limits, tolerances that stack past each other, and the flat terminal style.
/// </summary>
public class ChipArrayFamilyTests
{
    /// <summary>YAGEO YC124 (4 × 0402): 2.0 × 1.0, pitch 0.50, H1 0.30 inner, H 0.40 end, W1 0.30 underside, B 0.20 top.</summary>
    private static PackageDefinition Yc124(string style = "convex", bool end = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(1.0, 0.1), ["A"] = Dimension.Tolerance(0.45, 0.05), ["e"] = 0.5,
            ["b"] = Dimension.Tolerance(0.30, 0.05), ["L"] = Dimension.Tolerance(0.30, 0.10), ["L1"] = Dimension.Tolerance(0.20, 0.10),
        }, $$"""{ "pinsPerSide": 4, "style": "{{style}}" }""");
        if (end)
        {
            p.Dims["b1"] = Dimension.Tolerance(0.40, 0.05);
        }

        return p;
    }

    /// <summary>YAGEO YC164 (4 × 0603): 3.2 × 1.6, pitch 0.80, 0.50 inner, 0.65 end.</summary>
    private static PackageDefinition Yc164(bool end) => PackageFamilyTests.Package("chip-array", end
        ? new()
        {
            ["D"] = Dimension.Tolerance(3.2, 0.15), ["E"] = Dimension.Tolerance(1.6, 0.15), ["A"] = Dimension.Tolerance(0.55, 0.1), ["e"] = 0.8,
            ["b"] = Dimension.Tolerance(0.50, 0.10), ["L"] = Dimension.Tolerance(0.30, 0.15), ["b1"] = Dimension.Tolerance(0.65, 0.10),
        }
        : new()
        {
            ["D"] = Dimension.Tolerance(3.2, 0.15), ["E"] = Dimension.Tolerance(1.6, 0.15), ["A"] = Dimension.Tolerance(0.55, 0.1), ["e"] = 0.8,
            ["b"] = Dimension.Tolerance(0.50, 0.10), ["L"] = Dimension.Tolerance(0.30, 0.15),
        }, """{ "pinsPerSide": 4 }""");

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("chip-array")!.Describe(p, issues), issues);
    }

    /// <summary>Each IPC nominal land's size along the row (Y), by designator.</summary>
    private static Dictionary<string, double> LandWidths(PackageDefinition p)
    {
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.True(g is not null, string.Join("; ", issues.All));
        IpcLandPattern pattern = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        LandPattern lands = LandPatterns.FromIpc(g, pattern, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return lands.Pads.ToDictionary(x => x.Designator, x => Math.Round(x.Bounds.Height, 6));
    }

    [Fact]
    public void The_end_terminations_take_their_own_width()
    {
        Dictionary<string, double> widths = LandWidths(Yc164(end: true));
        Dictionary<string, double> plain = LandWidths(Yc164(end: false));
        foreach (string pin in new[] { "1", "4", "5", "8" })
        {
            Assert.True(widths[pin] > plain[pin], $"pin {pin}: {widths[pin]} vs {plain[pin]}; {string.Join(", ", widths)}");
        }

        foreach (string pin in new[] { "2", "3", "6", "7" })
        {
            Assert.Equal(plain[pin], widths[pin]);
        }
    }

    [Fact]
    public void Flat_terminals_are_sized_as_convex_ones()
    {
        Assert.Equal(LandWidths(Yc124("convex")), LandWidths(Yc124("flat")));
    }

    [Fact]
    public void Terminations_that_meet_at_their_tolerance_limits_are_accepted()
    {
        // YAGEO YC102: W1 0.15 ±0.10 under W2 0.60 ±0.10, so 2 × 0.25 = 0.50 = E min.
        PackageDefinition p = PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(1.0, 0.1), ["E"] = Dimension.Tolerance(0.6, 0.1), ["A"] = Dimension.Tolerance(0.35, 0.05), ["e"] = 0.65,
            ["b"] = Dimension.Tolerance(0.3, 0.05), ["L"] = Dimension.Tolerance(0.15, 0.10),
        }, """{ "pinsPerSide": 2 }""");
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.NotNull(g);
        Assert.DoesNotContain(issues.All, i => i.Path == "package.dims.L");
    }

    [Fact]
    public void Tolerances_that_stack_past_each_other_take_l_max_as_half_e_min()
    {
        // CTS 741X083: C 0.25 ±0.20 under E 1.00 ±0.20, so 2 × 0.45 = 0.90 > 0.80.
        PackageDefinition p = PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(1.0, 0.2), ["A"] = Dimension.Tolerance(0.45, 0.1), ["e"] = 0.5,
            ["b"] = Dimension.Tolerance(0.30, 0.05), ["L"] = Dimension.Tolerance(0.25, 0.20), ["b1"] = Dimension.Tolerance(0.40, 0.05),
        }, """{ "pinsPerSide": 4 }""");
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.NotNull(g);
        Assert.Contains(issues.All, i => i.Path == "package.dims.L" && i.Severity == IssueSeverity.Warning && i.Message.Contains("taken as 0.4", StringComparison.Ordinal));
        Assert.All(g.Rows, r => Assert.Equal((0.05, 0.25, 0.40), (Math.Round(r.TerminalLength.Min, 6), Math.Round(r.TerminalLength.Nominal, 6), Math.Round(r.TerminalLength.Max, 6))));
    }

    [Fact]
    public void Terminations_that_meet_at_nominal_are_refused()
    {
        PackageDefinition p = Yc124();
        p.Dims["L"] = Dimension.Tolerance(0.5, 0.05);
        Assert.Contains(Describe(p).Issues.All, i => i.Path == "package.dims.L" && i.Severity == IssueSeverity.Error);
    }

    [Theory]
    [InlineData("b1", 0.75)]
    [InlineData("L1", 0.6)]
    public void Impossible_end_or_top_terminations_are_refused(string name, double value)
    {
        PackageDefinition p = Yc124();
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Path == $"package.dims.{name}" && i.Severity == IssueSeverity.Error);
    }

    [Fact]
    public void A_wider_end_land_keeps_its_gap_to_the_next_land_and_grows_toward_the_body_end()
    {
        // YC164's inner lands meet the 0.80 pitch less the 0.2 mm minimum gap; the end lands grow outward.
        (PackageGeometry? g, IssueList issues) = Describe(Yc164(end: true));
        IpcLandPattern pattern = IpcCalculator.Calculate(g!, FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        LandPattern lands = LandPatterns.FromIpc(g!, pattern, new FootprintStyle(), issues);
        Pad Land(string d) => lands.Pads.Single(x => x.Designator == d);
        Assert.Equal(new FootprintStyle().MinPadSpacing, Math.Round(Land("1").Bounds.Min.Y - Land("2").Bounds.Max.Y, 6));
        Assert.Equal(new FootprintStyle().MinPadSpacing, Math.Round(Land("3").Bounds.Min.Y - Land("4").Bounds.Max.Y, 6));
        Assert.True(Land("1").Centre.Y > 1.2 && Land("4").Centre.Y < -1.2, $"{Land("1").Centre} {Land("4").Centre}");
        Assert.Equal(Land("1").Centre.Y, -Land("4").Centre.Y, 6);
    }

    [Theory]
    [InlineData("convex")]
    [InlineData("flat")]
    [InlineData("concave")]
    public void The_body_takes_the_end_width_and_top_length(string style)
    {
        var issues = new IssueList();
        Bodies.BodyResult? body = Bodies.BodyGenerator.Generate(Yc124(style), "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(body);
        Assert.Equal(8, body.Terminals.Count);
        PackageDefinition plain = Yc124(style, end: false);
        plain.Dims.Remove("L1");
        Bodies.BodyResult? without = Bodies.BodyGenerator.Generate(plain, "X", issues);
        Assert.NotEqual(without!.StepText, body.StepText);
    }

    [Fact]
    public void End_terminations_past_the_body_ends_are_cut_off_rather_than_refused()
    {
        // Panasonic EXB14V: two terminations 0.35 wide at 0.50 pitch on a 0.80 body reach 0.025 past each end.
        PackageDefinition p = PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(0.8, 0.1), ["E"] = Dimension.Tolerance(0.6, 0.1), ["A"] = Dimension.Tolerance(0.35, 0.1), ["e"] = 0.5,
            ["b"] = Dimension.Tolerance(0.35, 0.05), ["L"] = Dimension.Tolerance(0.15, 0.1),
        }, """{ "pinsPerSide": 2 }""");
        var issues = new IssueList();
        Bodies.BodyResult? body = Bodies.BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(4, body!.Terminals.Count);
    }

    /// <summary>
    /// topRound rounds a chip array's ceramic edges (request 20261219-2000: TDK HHM2293A1), convex
    /// or concave, and STEP refuses one too large for the part.
    /// </summary>
    [Theory]
    [InlineData("convex")]
    [InlineData("concave")]
    public void TopRound_rounds_the_ceramic_edges(string style)
    {
        (string? Step, IssueList Issues) Build(double? round)
        {
            PackageDefinition p = Yc124(style);
            p.Body = round is null ? null : new BodyOptions { TopRound = round };
            var issues = new IssueList();
            return (OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(p, "X", issues)?.StepText, issues);
        }

        (string? square, _) = Build(null);
        (string? rounded, IssueList issues) = Build(0.05);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
        Assert.NotEqual(square, rounded);
        Assert.True(Build(0.3).Issues.HasErrors);
    }
}
