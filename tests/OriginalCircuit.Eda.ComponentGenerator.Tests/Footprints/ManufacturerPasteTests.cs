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
/// A manufacturer pattern's exposed pad with no stencil of its own: one opening over the pad by
/// default, or with exposedPadPaste "profile" the profile's windowpane array, as the IPC patterns
/// have (TI LMX2571, WQFN-36: a 4.6 mm pad).
/// </summary>
public class ManufacturerPasteTests
{
    private static PackageGeometry Wqfn36() => PackageFamilyTests.Describe(PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Tolerance(6.0, 0.1), ["E"] = Dimension.Tolerance(6.0, 0.1), ["A"] = Dimension.Range(0.7, 0.8),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        ["D2"] = Dimension.Tolerance(4.6, 0.1), ["E2"] = Dimension.Tolerance(4.6, 0.1),
    }, """{ "nd": 9, "ne": 9 }"""));

    private static ManufacturerLandPattern Pattern(ExposedPadPasteMode? mode) => new()
    {
        PadLength = 0.8, PadWidth = 0.28, RowSpacing = 5.9, ExposedPadPaste = mode,
        Pads = [new ManufacturerPad { Number = "37", Width = 4.6, Height = 4.6, ExposedPad = true }],
    };

    [Fact]
    public void The_profile_s_windowpane_replaces_the_pad_s_own_opening()
    {
        var issues = new IssueList();
        var style = new FootprintStyle();
        LandPattern plain = LandPatterns.FromManufacturer(Wqfn36(), Pattern(null), style, issues);
        LandPattern windows = LandPatterns.FromManufacturer(Wqfn36(), Pattern(ExposedPadPasteMode.Profile), style, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        Assert.True(plain.Pads.Single(p => p.Designator == "37").PasteEnabled);
        Assert.Empty(plain.Openings);

        Pad ep = windows.Pads.Single(p => p.Designator == "37");
        Assert.False(ep.PasteEnabled);
        var apertures = windows.Openings.OfType<FootprintPolygon>().ToList();
        Assert.Equal(16, apertures.Count); // 4.6 mm in cells of at most 1.2 mm: 4 x 4
        double area = apertures.Sum(a => Math.Abs(Polygon2.SignedArea(a.Points)));
        // The profile's coverage, a little under for the apertures snapped down to 0.01 mm.
        Assert.InRange(area, 0.97 * style.ExposedPadPasteCoverage * 4.6 * 4.6, style.ExposedPadPasteCoverage * 4.6 * 4.6);
        Assert.All(windows.Pads.Where(p => p.Designator != "37"), p => Assert.True(p.PasteEnabled));
    }

    [Theory]
    [InlineData(false, 16)]
    [InlineData(true, 12)]
    public void A_polygon_exposed_pad_takes_the_windowpane_on_its_copper(bool notched, int count)
    {
        // Request 20261214-1030 (TSM170N06PQ56, a castellated drain land): a polygon exposed pad
        // under exposedPadPaste "profile" had no paste at all. The 4.6 mm square, or the same with
        // its lower-left quadrant cut away: the grid's four cells there take no aperture.
        List<double[]> outline = notched
            ? [[-2.3, 2.3], [2.3, 2.3], [2.3, -2.3], [0, -2.3], [0, 0], [-2.3, 0]]
            : [[-2.3, 2.3], [2.3, 2.3], [2.3, -2.3], [-2.3, -2.3]];
        ManufacturerLandPattern mfr = Pattern(ExposedPadPasteMode.Profile);
        mfr.Pads = [new ManufacturerPad { Number = "37", Width = 4.6, Height = 4.6, ExposedPad = true, Shape = PadShapeName.Polygon, Outline = outline }];
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Wqfn36(), mfr, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        Pad ep = lands.Pads.Single(p => p.Designator == "37");
        Assert.False(ep.PasteEnabled);
        var apertures = lands.Openings.OfType<FootprintPolygon>().ToList();
        Assert.Equal(count, apertures.Count);
        var copper = outline.Select(xy => new Vec2(xy[0], xy[1])).ToList();
        Assert.All(apertures, a => Assert.All(a.Points, p => Assert.True(Polygon2.ContainsStrictly(copper, p))));
    }

    [Fact]
    public void A_drain_land_with_side_tabs_takes_the_windowpane_over_its_body()
    {
        // ST PowerFLAT 5x6 drain land (STL100N10F7, request 20261214-1120): a 3.86 x 4.41 body with
        // two tabs out each side to 5.35 overall. Laid over the bounds, the grid's outer rows cross
        // the tabbed edges; laid over the body, a 4 x 4 grid fits.
        var outline = new List<double[]>
        {
            new[] { -1.93, 2.205 }, new[] { -1.694, 2.205 }, new[] { -1.694, 2.675 }, new[] { -0.882, 2.675 }, new[] { -0.882, 2.205 },
            new[] { 0.77, 2.205 }, new[] { 0.77, 2.675 }, new[] { 1.459, 2.675 }, new[] { 1.459, 2.205 }, new[] { 1.93, 2.205 },
            new[] { 1.93, -2.205 }, new[] { 1.459, -2.205 }, new[] { 1.459, -2.675 }, new[] { 0.77, -2.675 }, new[] { 0.77, -2.205 },
            new[] { -0.882, -2.205 }, new[] { -0.882, -2.675 }, new[] { -1.694, -2.675 }, new[] { -1.694, -2.205 }, new[] { -1.93, -2.205 },
        };
        var copper = outline.Select(xy => new Vec2(xy[0], xy[1])).ToList();
        var style = new FootprintStyle();
        var apertures = LandPatterns.Windowpane(copper, style).OfType<FootprintPolygon>().ToList();
        Assert.Equal(16, apertures.Count);
        Assert.All(apertures, a => Assert.All(a.Points, p => Assert.True(Polygon2.ContainsStrictly(copper, p))));
        double area = apertures.Sum(a => Math.Abs(Polygon2.SignedArea(a.Points)));
        Assert.InRange(area, 0.95 * style.ExposedPadPasteCoverage * 3.86 * 4.41, style.ExposedPadPasteCoverage * 3.86 * 4.41);
    }

    [Fact]
    public void Tie_bar_tabs_numbered_as_the_exposed_pad_are_added_beside_it()
    {
        // onsemi DFNW5 (request 20261214-1130): tie-bar tabs on the drain land, given as pads of the
        // drain's number. They are added (not replacing it), may touch it, and carry no paste of
        // their own when told; the drain keeps its windowpane. The pattern has one number more
        // than its leads, as the IPC patterns do.
        ManufacturerLandPattern mfr = Pattern(ExposedPadPasteMode.Profile);
        mfr.Pads =
        [
            new ManufacturerPad { Number = "37", Width = 4.6, Height = 4.6, ExposedPad = true },
            new ManufacturerPad { Number = "37", X = 0, Y = 2.5, Width = 0.4, Height = 0.4, Paste = false },
            new ManufacturerPad { Number = "37", X = 0, Y = -2.5, Width = 0.4, Height = 0.4, Paste = false },
        ];
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Wqfn36(), mfr, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, lands.Pads.Count(p => p.Designator == "37"));
        Assert.All(lands.Pads.Where(p => p.Designator == "37"), p => Assert.False(p.PasteEnabled));
        Assert.Equal(16, lands.Openings.OfType<FootprintPolygon>().Count());
        Assert.Equal(37, lands.Pads.Select(p => p.Designator).Distinct().Count());
    }

    [Fact]
    public void Pads_of_one_number_are_all_added_and_replace_a_lead_s_pad_once()
    {
        // TI CDCE6214 (request 20261211-0140): four MP corner pads beside uniform lead pads. Each
        // had replaced the one before, leaving one.
        var mfr = Pattern(null);
        mfr.Pads =
        [
            new ManufacturerPad { Number = "37", Width = 4.6, Height = 4.6, ExposedPad = true },
            new ManufacturerPad { Number = "MP", X = -2.6, Y = 2.6, Width = 0.25, Height = 0.25 },
            new ManufacturerPad { Number = "MP", X = 2.6, Y = 2.6, Width = 0.25, Height = 0.25 },
            new ManufacturerPad { Number = "MP", X = 2.6, Y = -2.6, Width = 0.25, Height = 0.25 },
            new ManufacturerPad { Number = "MP", X = -2.6, Y = -2.6, Width = 0.25, Height = 0.25 },
            new ManufacturerPad { Number = "1", X = -2.95, Y = 2.0, Width = 0.9, Height = 0.28 },
        ];
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Wqfn36(), mfr, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(4, lands.Pads.Count(p => p.Designator == "MP"));
        Assert.Equal(4, lands.Pads.Where(p => p.Designator == "MP").Select(p => p.Centre).Distinct().Count());
        Pad one = Assert.Single(lands.Pads, p => p.Designator == "1");
        Assert.Equal(0.9, one.Width, 6);
        Assert.Equal(36 + 1 + 4, lands.Pads.Count);
    }
}
