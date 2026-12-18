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
/// A φ6.3 V-chip can: C 7.3 ± 0.3 over the terminals, P 2.2 ± 0.2 between them. The terminal
/// length is derived from C and P, so stacking S from L and 2 × T counts C's tolerance twice (S min
/// 1.4); P is the gap itself, so S is taken from it (S min 2.0).
/// </summary>
public class AluminiumElectrolyticTests
{
    private static readonly PackageDefinition s_can = PackageFamilyTests.Package("aluminium-electrolytic", new()
    {
        ["D"] = Dimension.Tolerance(6.3, 0.5), ["H"] = Dimension.Tolerance(5.8, 0.3), ["A"] = Dimension.Tolerance(6.6, 0.2),
        ["C"] = Dimension.Tolerance(7.3, 0.3), ["W"] = Dimension.Range(0.5, 0.8), ["P"] = Dimension.Tolerance(2.2, 0.2),
    });

    [Fact]
    public void The_gap_between_the_lands_is_taken_from_P_not_from_C_twice()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(s_can, issues)!;
        Assert.All(g.Rows, r => Assert.Equal(2.0, r.InnerGap!.Value.Min, 6));
        Footprint n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        // Table 3-12 N (JT 0.35, JH 0.35): Z = 7.0 + 0.7 + RSS(0.6, 0.1, 0.05) = 8.31 → 8.4, unchanged;
        // G = S max 2.327 − 0.7 − RSS(0.327, 0.1, 0.05) = 1.281 → 1.2 (1.4 − … → 0.6 from the C stack).
        Pad one = n.Pads.Single(p => p.Designator == "1"), two = n.Pads.Single(p => p.Designator == "2");
        Assert.Equal(8.4, Math.Round(two.Centre.X + (two.Width / 2) - (one.Centre.X - (one.Width / 2)), 3), 3);
        Assert.Equal(1.2, Math.Round(two.Centre.X - (two.Width / 2) - (one.Centre.X + (one.Width / 2)), 3), 3);
    }

    private static Footprint Nominal(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues)!;
        Footprint n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return n;
    }

    [Fact]
    public void The_silkscreen_draws_the_seat_plate_the_can_and_the_negative_mark()
    {
        // Request 20261213-2100 (Nichicon UWT): the plate (6.6 square) with both positive corners
        // chamfered (12 % of A, as the 3D body), the can (φ6.3) inside it, and a filled segment
        // on the negative side (pin 2, right); no bold bar, nothing outside the plate.
        var style = new StyleProfile().Footprint;
        Footprint n = Nominal(s_can);
        var lines = n.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().ToList();
        Assert.All(lines, l => Assert.Equal(style.SilkscreenLineWidth, l.Width, 6));
        Assert.All(lines.SelectMany(l => new[] { l.Start, l.End }), v => Assert.True(Math.Abs(v.X) <= 3.3 + 1e-6 && Math.Abs(v.Y) <= 3.3 + 1e-6, $"{v} is outside the plate"));

        // The chamfers: diagonal lines at the positive (left) end only, 0.792 along each edge.
        var diagonal = lines.Where(l => Math.Abs(l.Start.X - l.End.X) > 1e-6 && Math.Abs(l.Start.Y - l.End.Y) > 1e-6).ToList();
        Assert.Equal(2, diagonal.Count);
        Assert.All(diagonal, l => Assert.Equal(0.792, Math.Abs(l.Start.X - l.End.X), 3));
        Assert.All(diagonal, l => Assert.True(l.Start.X < 0 && l.End.X < 0));

        // The can: arcs of its radius, broken at the pads.
        Assert.All(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>(), a => Assert.Equal(3.15, a.Radius, 6));
        Assert.NotEmpty(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());

        // The mark: filled, inside the can, from a tenth of its radius out on the negative side, clear of the pads.
        var fill = n.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>().ToList();
        Assert.NotEmpty(fill);
        Assert.All(fill.SelectMany(p => p.Points), v => Assert.True(v.X >= 0.315 - 1e-6 && v.Length <= 3.15 + 1e-6, $"{v} is outside the mark"));
        foreach (Pad pad in n.Pads)
        {
            Rect2 keep = pad.Bounds.Inflate(style.SilkscreenToPadClearance - 1e-6);
            Assert.All(fill.SelectMany(p => p.Points), v => Assert.False(v.X > keep.Min.X && v.X < keep.Max.X && v.Y > keep.Min.Y && v.Y < keep.Max.Y, $"{v} is within pad {pad.Designator}'s clearance"));
        }
    }

    [Fact]
    public void The_assembly_layer_draws_the_chamfered_plate_and_the_can()
    {
        Footprint n = Nominal(s_can);
        var lines = n.On(FootprintLayer.TopAssembly).OfType<FootprintLine>().ToList();
        Assert.Equal(6, lines.Count);
        Assert.Equal(2, lines.Count(l => Math.Abs(l.Start.X - l.End.X) > 1e-6 && Math.Abs(l.Start.Y - l.End.Y) > 1e-6 && l.Start.X < 0));
        Assert.Contains(n.On(FootprintLayer.TopAssembly), g => g is FootprintArc { Radius: 3.15, SweepAngle: 360 });
    }

    [Fact]
    public void A_can_without_a_package_name_takes_the_v2_name_by_plate_and_height()
    {
        Assert.Equal("CAP ALSMD 6.6MM H5.8MM", PackageFamilies.Find("aluminium-electrolytic")!.DefaultPackageName(s_can));
    }

    private static PackageDefinition Can8(string? vent) => PackageFamilyTests.Package("aluminium-electrolytic", new()
    {
        ["D"] = Dimension.Tolerance(8.0, 0.5), ["H"] = Dimension.Tolerance(10.5, 0.5), ["A"] = Dimension.Tolerance(8.3, 0.2),
        ["C"] = Dimension.Tolerance(9.0, 0.3), ["W"] = Dimension.Range(0.7, 1.1), ["P"] = Dimension.Tolerance(3.1, 0.2),
    }, vent is null ? null : $$"""{ "vent": "{{vent}}" }""");

    private static int Faces(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body.StepText.Split("ADVANCED_FACE").Length;
    }

    [Fact]
    public void A_can_has_a_vent_only_when_asked()
    {
        int plain = Faces(Can8("none"));
        // No vent unless asked, even on a large can (request 20261216-2340).
        Assert.Equal(plain, Faces(Can8(null)));
        Assert.True(Faces(Can8("cross")) > plain);
        Assert.True(Faces(Can8("y")) > plain);
        Assert.True(Faces(Can8("k")) > plain);

        // Below 8 mm too.
        Assert.Equal(Faces(s_can), Faces(PackageFamilyTests.Package("aluminium-electrolytic", new(s_can.Dims), """{ "vent": "none" }""")));
    }

    [Fact]
    public void An_unknown_vent_is_refused()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("aluminium-electrolytic")!.Describe(Can8("star"), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.vent");
    }

    /// <summary>A body size given as a maximum alone (Vishay 182 CPHZ, 184 CPNS; request 20261216-2300) is warned about, as one with no tolerance is.</summary>
    [Theory]
    [InlineData(null, 7.6, "a maximum")]
    [InlineData(7.0, null, "a minimum")]
    public void A_one_sided_dimension_is_warned_about(double? min, double? max, string which)
    {
        PackageDefinition p = PackageFamilyTests.Package("aluminium-electrolytic", new(s_can.Dims) { ["C"] = new Dimension(min, null, max) });
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.dims.C" && i.Message.Contains($"gives only {which}", StringComparison.Ordinal));

        // A range, as s_can gives C, is not.
        var clean = new IssueList();
        Assert.NotNull(PackageFamilies.Find("aluminium-electrolytic")!.Describe(s_can, clean));
        Assert.DoesNotContain(clean.All, i => i.Path == "package.dims.C");
    }

    // KEMET A783 MN (anti-vibration φ10 × 10.4): plate 10.3 across, 10.8 along; C 11.2, P 4.6, J 3.2.
    internal static PackageDefinition AntiVibration(string parameters = """{ "antiVibration": true }""", bool span = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("aluminium-electrolytic", new()
        {
            ["D"] = Dimension.Tolerance(10.0, 0.5), ["H"] = Dimension.Tolerance(10.4, 0.5), ["A"] = Dimension.Tolerance(10.3, 0.2),
            ["B"] = Dimension.Tolerance(10.8, 0.2), ["C"] = Dimension.Tolerance(11.2, 0.2), ["W"] = Dimension.Range(0.9, 1.2),
            ["P"] = Dimension.Tolerance(4.6, 0.2),
        }, parameters);
        if (span)
        {
            p.Dims["J"] = Dimension.Tolerance(3.2, 0.2);
        }

        return p;
    }

    [Fact]
    public void An_anti_vibration_can_s_lands_span_its_dummy_terminals()
    {
        var issues = new IssueList();
        PackageDefinition p = AntiVibration();
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues)!;
        Assert.Equal(10.8, g.BodyLength.Nominal, 6);
        Assert.Equal(10.3, g.BodyWidth.Nominal, 6);
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        // The dummies, 0.15 beside the terminal, come back as terminals D1 to D4: their lands merge
        // into the terminal lands, so the pads stay 1 and 2.
        List<BodyTerminal> dummies = [.. body.Terminals.Where(t => t.Dummy)];
        Assert.Equal(4, dummies.Count);
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            Assert.Equal(["1", "2"], f.Pads.Select(x => x.Designator).Order(StringComparer.Ordinal));
            Assert.All(f.Pads, x => Assert.True(x.Height >= 3.2, $"{f.Name}: pad {x.Designator} is {x.Height} across"));
            Assert.All(dummies, t => Assert.Contains(f.Pads, x => x.Bounds.Contains(new Vec2(t.X, t.Y), 1e-3)));
        }
    }

    [Fact]
    public void An_anti_vibration_can_is_named_apart()
    {
        Assert.Equal("CAP ALSMD 10.3X10.8 H10.4 AV", PackageFamilies.Find("aluminium-electrolytic")!.DefaultPackageName(AntiVibration()));
    }

    [Fact]
    public void Dummies_far_from_the_terminals_get_lands_of_their_own()
    {
        // Dummies 1.0 wide at the plate's corners (J 8.0): far enough from the terminal lands for
        // their own, four pads MP, each over its dummy.
        var issues = new IssueList();
        PackageDefinition p = AntiVibration();
        p.Dims["J"] = Dimension.Tolerance(8.0, 0.2);
        p.Dims["Wd"] = Dimension.Tolerance(1.0, 0.1);
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues)!;
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        foreach (Footprint f in results.Where(r => r.Footprint.Variant != FootprintVariant.Manufacturer).Select(r => r.Footprint))
        {
            List<Pad> mp = [.. f.Pads.Where(x => x.Designator == "MP")];
            Assert.Equal(4, mp.Count);
            Assert.All(mp, x => Assert.Equal(PadRole.Mechanical, x.Role));
            Assert.All(body.Terminals.Where(t => t.Dummy), t => Assert.Contains(mp, x => x.Bounds.Contains(new Vec2(t.X, t.Y), 1e-3)));
            Assert.All(f.Pads.Where(x => x.Designator != "MP"), x => Assert.True(x.Height < 3, $"{f.Name}: pad {x.Designator} is {x.Height} across"));
        }

        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Message.Contains("pads MP", StringComparison.Ordinal));
    }

    [Fact]
    public void An_anti_vibration_can_s_dummies_default_as_the_body_draws_them()
    {
        var issues = new IssueList();
        PackageDefinition p = AntiVibration(span: false);
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues)!;
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        Footprint n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(body.Terminals.Where(t => t.Dummy), t => Assert.Contains(n.Pads, x => x.Bounds.Contains(new Vec2(t.X, t.Y), 1e-3)));
    }

    [Fact]
    public void Dummy_dims_on_a_plain_can_are_ignored_with_a_warning()
    {
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("aluminium-electrolytic")!.Describe(AntiVibration("{}"), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.dims.J");
        Assert.DoesNotContain(BodyGenerator.Generate(AntiVibration("{}"), "X", issues)!.Terminals, t => t.Dummy);
    }

    [Fact]
    public void The_polarity_mark_takes_its_own_colour()
    {
        var issues = new IssueList();
        PackageDefinition red = Can8(null);
        red.Body = new BodyOptions { MarkColour = "#C0282D" };
        Assert.NotEqual(BodyGenerator.Generate(Can8(null), "X", issues)!.StepText, BodyGenerator.Generate(red, "X", issues)!.StepText);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        red.Body = new BodyOptions { MarkColour = "red" };
        BodyGenerator.Generate(red, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.markColour");
    }

    [Fact]
    public void A_dummy_may_end_flush_with_the_plate()
    {
        // Nichicon PCR as drawn: the dummies reach the plate's ends (Sd / 2 + Ld = B / 2 = 5.4).
        var issues = new IssueList();
        PackageDefinition p = AntiVibration();
        p.Dims["Ld"] = Dimension.Tolerance(1.0, 0.1);
        p.Dims["Sd"] = Dimension.Tolerance(8.8, 0.2);
        PackageGeometry g = PackageFamilies.Find("aluminium-electrolytic")!.Describe(p, issues)!;
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(4, body.Terminals.Count(t => t.Dummy));
        Footprint n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.All(body.Terminals.Where(t => t.Dummy), t => Assert.Contains(n.Pads, x => x.Bounds.Contains(new Vec2(t.X, t.Y), 1e-3)));
    }

    /// <summary>A narrower top mark, as on Chemi-Con cans (request 20261216-2300): its chord further from the axis.</summary>
    [Fact]
    public void The_top_mark_s_chord_can_be_set()
    {
        static string Body(PackageDefinition p)
        {
            var issues = new IssueList();
            BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            return body.StepText;
        }

        string plain = Body(Can8(null));
        PackageDefinition narrow = PackageFamilyTests.Package("aluminium-electrolytic", new(Can8(null).Dims), """{ "topMarkInset": 2.0 }""");
        Assert.NotEqual(plain, Body(narrow));

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("aluminium-electrolytic")!.Describe(PackageFamilyTests.Package("aluminium-electrolytic", new(Can8(null).Dims), """{ "topMarkInset": 5.0 }"""), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.topMarkInset");
    }
}
