using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

public class MarkingTests
{
    // KEMET T491 case B (3528-21) with its recommended land pattern.
    private static PackageGeometry CaseB() => PackageFamilyTests.Describe(PackageFamilyTests.Package("moulded-capacitor", new()
    {
        ["L"] = Dimension.Range(3.3, 3.7), ["W"] = Dimension.Range(2.6, 3.0), ["H"] = Dimension.Range(1.7, 2.1),
        ["F"] = Dimension.Range(2.1, 2.3), ["S"] = Dimension.Range(0.5, 0.9),
    }));

    private static readonly ManufacturerLandPattern CaseBLands = new() { PadLength = 1.8, PadWidth = 2.23, RowSpacing = 2.92 };

    private static IReadOnlyList<FootprintResult> Generate(PackageGeometry g, ManufacturerLandPattern? lands = null)
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", lands, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return results;
    }

    private static Rect2 Courtyard(Footprint f) =>
        Rect2.Bounding(f.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }));

    [Fact]
    public void Manufacturer_courtyard_is_0_2_from_the_pads_and_the_body_and_takes_in_the_bar()
    {
        // Pads 1.8 × 2.23 at ±1.46 reach x ±2.36; the largest body (3.7 × 3.0) reaches y ±1.5. The
        // pin-1 bar beyond pad 1 (0.2 clear of it, 0.4 wide) reaches x −2.96, and the courtyard
        // takes it in on that side (request 20261217-0300).
        Footprint m = Generate(CaseB(), CaseBLands)[0].Footprint;
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Rect2 court = Courtyard(m);
        Assert.Equal(2.56, court.Max.X, 6);
        Assert.Equal(-2.96, court.Min.X, 6);
        Assert.Equal(1.7, court.Max.Y, 6);
    }

    [Theory]
    [InlineData("sod")]
    [InlineData("sod-flat")]
    [InlineData("do-214")]
    [InlineData("moulded-capacitor")]
    [InlineData("chip-diode")]
    public void A_two_terminal_part_s_polarity_bar_lies_inside_its_courtyard(string sample)
    {
        // Bourns CDSOD323-T, Littelfuse SP4021 (SOD-323; request 20261217-0300): the bar beyond pad 1
        // sat just outside the courtyard on every pattern.
        PackageDefinition p = sample == "chip-diode"
            ? PackageFamilyTests.Package("chip-diode", new()
            {
                ["L"] = Dimension.Tolerance(2.0, 0.1), ["W"] = Dimension.Tolerance(1.25, 0.1), ["A"] = 1.0, ["T"] = Dimension.Tolerance(0.5, 0.1),
            })
            : Generation.FamilyGenerationTests.Samples[sample]();
        var style = new FootprintStyle();
        foreach (Footprint f in Generate(PackageFamilyTests.Describe(p)).Select(r => r.Footprint))
        {
            Rect2 court = Courtyard(f);
            FootprintLine bar = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => l.Width > style.SilkscreenLineWidth + 1e-9);
            Assert.True(court.Contains(bar.Bounds.Min, 1e-6) && court.Contains(bar.Bounds.Max, 1e-6), $"{sample} {f.Name}: bar {bar.Bounds} outside {court}");
        }
    }

    [Fact]
    public void Polarised_two_terminal_parts_have_a_bold_bar_at_pin_1_and_no_other_mark()
    {
        var style = new FootprintStyle();
        foreach (Footprint f in Generate(CaseB(), CaseBLands).Select(r => r.Footprint))
        {
            List<FootprintLine> silk = f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().ToList();
            FootprintLine bar = Assert.Single(silk, l => l.Width == style.SilkscreenPolarityLineWidth);
            Pad pin1 = f.Pads.Single(p => p.Designator == "1");

            // Across the pin-1 (left) end, clear of pad 1's copper by the silkscreen clearance.
            Assert.Equal(bar.Start.X, bar.End.X, 9);
            Assert.True(bar.Start.X + (bar.Width / 2) <= pin1.Bounds.Min.X - style.SilkscreenToPadClearance + 1e-9, $"{f.Name}: bar at {bar.Start.X}");
            Assert.True(Math.Abs(bar.End.Y - bar.Start.Y) >= pin1.Bounds.Height, $"{f.Name}: bar shorter than pad 1");
            Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
            Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());

            // The long edges lie on the body (2.8 mm nominal) where the pads leave them clear.
            Assert.Contains(silk, l => l.Width == style.SilkscreenLineWidth && Math.Abs(l.Start.Y) >= 1.4 - 1e-9 && l.Start.Y == l.End.Y);
        }
    }

    [Fact]
    public void A_small_no_lead_body_the_pads_all_but_cover_is_still_outlined()
    {
        // TI WSON-8 (DSG0008A): a 2 × 2 body whose corner pads and exposed pad leave its top and
        // bottom edges almost bare once clipped, so each moves out just clear of the pads instead.
        PackageGeometry wson = PackageFamilyTests.Describe(PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Range(1.9, 2.1), ["E"] = Dimension.Range(1.9, 2.1), ["A"] = new Dimension(null, null, 0.8), ["A1"] = Dimension.Range(0, 0.05),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.2, 0.4), ["D2"] = Dimension.Tolerance(1.6, 0.1), ["E2"] = Dimension.Tolerance(0.9, 0.1),
        }, """{ "pinsPerSide": 4 }"""));
        var lands = new ManufacturerLandPattern { PadLength = 0.5, PadWidth = 0.25, RowSpacing = 1.9, Pads = [new ManufacturerPad { Number = "9", Width = 0.9, Height = 1.6 }] };
        var style = new FootprintStyle();
        foreach (Footprint f in Generate(wson, lands).Select(r => r.Footprint))
        {
            FootprintLine[] silk = f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().ToArray();
            foreach (double side in new[] { 1.0, -1.0 })
            {
                // The whole edge, no further out than the profile allows, and clear of every pad.
                FootprintLine edge = Assert.Single(silk, l => l.Start.Y == l.End.Y && Math.Sign(l.Start.Y) == side);
                double offset = (Math.Abs(edge.Start.Y) - 1.0);
                Assert.InRange(offset, 1e-9, style.SilkscreenMaxOutlineShift);
                Assert.Equal(2.0, Math.Abs(edge.End.X - edge.Start.X), 6);
                Assert.All(f.Pads, pad => Assert.True(Math.Abs(edge.Start.Y) - (edge.Width / 2) >= pad.Bounds.Max.Y + style.SilkscreenToPadClearance - 1e-6
                    || side < 0, $"{f.Name}: top edge {edge.Start.Y} on pad {pad.Designator}"));
                Assert.All(f.Pads, pad => Assert.True(-Math.Abs(edge.Start.Y) + (edge.Width / 2) <= pad.Bounds.Min.Y - style.SilkscreenToPadClearance + 1e-6
                    || side > 0, $"{f.Name}: bottom edge {edge.Start.Y} on pad {pad.Designator}"));
            }

            // The sides, under the rows of lands whose toes reach further out, stay unlined.
            Assert.DoesNotContain(silk, l => l.Start.X == l.End.X);
        }
    }

    [Fact]
    public void Pin_1_is_marked_by_a_dot_outside_and_a_chamfer_under_the_body()
    {
        PackageGeometry so14 = PackageFamilyTests.Describe(PackageFamilyTests.So14());
        foreach (Footprint f in Generate(so14).Select(r => r.Footprint))
        {
            AssertPin1Marks(so14, f);
        }
    }

    /// <summary>
    /// The pin-1 marks: a dot outside the body beyond pin 1, clear of the pads, and a filled
    /// right-triangle chamfer under the body, its right angle on the body outline at the pin-1
    /// corner's end, its legs along the outline's directions, clear of every pad.
    /// </summary>
    internal static void AssertPin1Marks(PackageGeometry g, Footprint f, bool chamfer = true)
    {
        var style = new FootprintStyle();
        Rect2 body = g.BodyRect;
        Pad pin1 = f.Pads.Single(p => p.Designator == g.Pin1Designator);
        FootprintArc dot = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>(), a => a.Radius * 2 <= style.SilkscreenPin1DotDiameter + 1e-9);
        Assert.False(body.Contains(dot.Centre), $"{f.Name}: dot {dot.Centre} on the body");
        Assert.All(f.Pads, pad => Assert.False(pad.Bounds.Inflate(style.SilkscreenToPadClearance + (style.SilkscreenPin1DotDiameter / 2) - 1e-6).Contains(dot.Centre, 0), $"{f.Name}: dot on pad {pad.Designator}"));

        var polygons = f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>().ToList();
        if (!chamfer)
        {
            Assert.Empty(polygons);
            return;
        }

        FootprintPolygon triangle = Assert.Single(polygons);
        Assert.Equal(3, triangle.Points.Count);
        Assert.All(triangle.Points, p => Assert.True(body.Inflate(1e-6).Contains(p), $"{f.Name}: {p} outside the body"));
        Assert.True(Clear(triangle.Points, f.Pads, style.SilkscreenToPadClearance - 1e-6), $"{f.Name}: the chamfer touches a pad");

        // The right angle: the corner sharing X with one other corner and Y with the other, on the outline.
        Vec2 right = triangle.Points.Single(p => triangle.Points.Count(q => q != p && Math.Abs(q.X - p.X) < 1e-9) == 1 && triangle.Points.Count(q => q != p && Math.Abs(q.Y - p.Y) < 1e-9) == 1);
        bool onEdge = Math.Abs(right.X - body.Min.X) < 1e-6 || Math.Abs(right.X - body.Max.X) < 1e-6 || Math.Abs(right.Y - body.Min.Y) < 1e-6 || Math.Abs(right.Y - body.Max.Y) < 1e-6;
        Assert.True(onEdge, $"{f.Name}: the chamfer's right angle {right} is not on the body outline");

        // It belongs to the body corner nearest pin 1.
        Vec2 corner = body.Corners.MinBy(c => (c - pin1.Centre).Length);
        Assert.Equal(corner, body.Corners.MinBy(c => (c - right).Length));
    }

    /// <summary>Whether no triangle corner or edge midpoint lies within <paramref name="clearance"/> of a pad.</summary>
    private static bool Clear(IReadOnlyList<Vec2> tri, IReadOnlyList<Pad> pads, double clearance)
    {
        var samples = new List<Vec2>();
        for (int i = 0; i < 3; i++)
        {
            for (int k = 0; k <= 20; k++)
            {
                samples.Add(tri[i] + ((tri[(i + 1) % 3] - tri[i]) * (k / 20.0)));
            }
        }

        return pads.All(pad => !samples.Any(s => pad.Bounds.Inflate(clearance).Contains(s, 0)));
    }

    [Fact]
    public void The_designator_is_on_the_designator_layer()
    {
        Footprint n = Generate(PackageFamilyTests.Describe(PackageFamilyTests.So14()))[1].Footprint;
        FootprintText text = Assert.Single(n.Graphics.OfType<FootprintText>());
        Assert.Equal((FootprintLayer.TopDesignator, FootprintText.DesignatorText), (text.Layer, text.Text));
    }
}
