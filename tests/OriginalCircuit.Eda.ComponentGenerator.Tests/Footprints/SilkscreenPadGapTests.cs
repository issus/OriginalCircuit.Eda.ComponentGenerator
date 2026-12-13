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
/// The house rule for chip resistors and MLCCs (requests 20261212-2100 and 2130): silkscreen
/// within 0.10 mm of the pads at EIA 0402 and smaller (request 20261213-0900), and the long-edge bars at 0.20 mm from the
/// pads on larger parts where the body edge is further out, unless that is well inside a large body.
/// </summary>
public class SilkscreenPadGapTests
{
    private const double Line = 0.15;

    private static PackageGeometry Chip(string family, Dimension l, Dimension w, Dimension h, Dimension t) =>
        PackageFamilyTests.Describe(PackageFamilyTests.Package(family, new() { ["L"] = l, ["W"] = w, ["H"] = h, ["T"] = t }));

    private static IReadOnlyList<Footprint> Generate(PackageGeometry g, ManufacturerLandPattern? lands = null, StyleProfile? profile = null)
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", lands, Rotation.None, profile ?? new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. results.Select(r => r.Footprint)];
    }

    /// <summary>The long-edge bars' centre lines: the horizontal silkscreen lines' |y|.</summary>
    private static List<double> Bars(Footprint f) =>
        [.. f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().Where(l => Math.Abs(l.Start.Y - l.End.Y) < 1e-9).Select(l => Math.Round(Math.Abs(l.Start.Y), 4)).Distinct()];

    private static double PadTop(Footprint f) => f.Pads.Max(p => p.Bounds.Max.Y);

    /// <summary>The smallest edge-to-edge gap between any silkscreen line and any pad.</summary>
    private static double Clearance(Footprint f) => f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>()
        .Min(l => f.Pads.Min(p => Polygon2.Distance(p.PlacedOutline ?? p.Bounds.Corners, [l.Start, l.End]) - (l.Width / 2)));

    [Fact]
    public void An_0201_keeps_its_silkscreen_0_10_from_the_pads()
    {
        // YAGEO RC_L 0201 (RC0201: L 0.60 ± 0.03, W 0.30 ± 0.03, T 0.10 ± 0.05).
        PackageGeometry g = Chip("chip-resistor", Dimension.Tolerance(0.60, 0.03), Dimension.Tolerance(0.30, 0.03), Dimension.Tolerance(0.23, 0.03), Dimension.Tolerance(0.10, 0.05));
        foreach (Footprint f in Generate(g))
        {
            List<double> bars = Bars(f);
            Assert.NotEmpty(bars);
            Assert.All(bars, y => Assert.Equal(PadTop(f) + 0.10 + (Line / 2), y, 4));
            Assert.Equal(0.10, Clearance(f), 3);
        }
    }

    [Fact]
    public void An_0402_keeps_its_silkscreen_0_10_from_the_pads_too()
    {
        // YAGEO RC_L 0402 on 0.6 high pads at ±0.30: the bars are centred at 0.30 + 0.10 + 0.075.
        PackageGeometry g = Chip("chip-resistor", Dimension.Tolerance(1.0, 0.05), Dimension.Tolerance(0.5, 0.05), Dimension.Tolerance(0.35, 0.05), Dimension.Tolerance(0.20, 0.10));
        Footprint m = Generate(g, new ManufacturerLandPattern { PadLength = 0.5, PadWidth = 0.6, RowSpacing = 1.0 })[0];
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Assert.Equal([0.475], Bars(m));
        foreach (Footprint f in Generate(g))
        {
            Assert.All(Bars(f), y => Assert.Equal(PadTop(f) + 0.10 + (Line / 2), y, 4));
            Assert.Equal(0.10, Clearance(f), 3);
        }
    }

    [Fact]
    public void An_0603_keeps_the_0_20_clearance()
    {
        PackageGeometry g = Chip("chip-capacitor", Dimension.Tolerance(1.6, 0.1), Dimension.Tolerance(0.8, 0.1), new Dimension(null, null, 0.9), new Dimension(0.2, null, 0.5));
        Assert.All(Generate(g), f => Assert.True(Clearance(f) >= 0.20 - 1e-6, $"{f.Variant}: {Clearance(f)}"));
    }

    [Fact]
    public void Bars_move_in_to_0_20_from_a_pattern_narrower_than_the_body()
    {
        // A 1206 MLCC (3.2 × 1.6) on 0.8 high pads: the body edge (0.8) is 0.125 beyond 0.4 + 0.275.
        PackageGeometry g = Chip("chip-capacitor", Dimension.Tolerance(3.2, 0.2), Dimension.Tolerance(1.6, 0.2), new Dimension(null, null, 1.6), Dimension.Tolerance(0.5, 0.25));
        Footprint m = Generate(g, new ManufacturerLandPattern { PadLength = 1.0, PadWidth = 0.8, RowSpacing = 2.8 })[0];
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Assert.Equal([0.675], Bars(m));
    }

    [Fact]
    public void A_large_body_on_a_much_narrower_pattern_keeps_its_bars_on_the_body()
    {
        // An 1808 high-voltage MLCC (4.5 × 2.0) on 0.6 high pads: 0.3 + 0.275 is 0.425 inside the
        // body edge, more than the profile's 0.30, so the bars follow the body.
        PackageGeometry g = Chip("chip-capacitor", Dimension.Tolerance(4.5, 0.3), Dimension.Tolerance(2.0, 0.2), new Dimension(null, null, 2.0), Dimension.Tolerance(0.6, 0.3));
        Footprint m = Generate(g, new ManufacturerLandPattern { PadLength = 1.4, PadWidth = 0.6, RowSpacing = 4.0 })[0];
        Assert.Equal([1.0], Bars(m));
    }

    [Fact]
    public void The_small_part_clearance_is_a_profile_setting()
    {
        PackageGeometry g = Chip("chip-resistor", Dimension.Tolerance(0.60, 0.03), Dimension.Tolerance(0.30, 0.03), Dimension.Tolerance(0.23, 0.03), Dimension.Tolerance(0.10, 0.05));
        var profile = new StyleProfile();
        profile.Footprint.SilkscreenSmallPartMaxLength = 0.5;
        Assert.All(Generate(g, profile: profile), f => Assert.True(Clearance(f) >= 0.20 - 1e-6, $"{f.Variant}: {Clearance(f)}"));
    }
}
