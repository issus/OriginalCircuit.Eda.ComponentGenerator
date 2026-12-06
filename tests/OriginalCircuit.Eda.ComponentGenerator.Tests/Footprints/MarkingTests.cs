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
    public void Manufacturer_courtyard_is_0_2_from_the_pads_and_the_body()
    {
        // Pads 1.8 × 2.23 at ±1.46 reach x ±2.36; the largest body (3.7 × 3.0) reaches y ±1.5.
        Footprint m = Generate(CaseB(), CaseBLands)[0].Footprint;
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Rect2 court = Courtyard(m);
        Assert.Equal(2.56, court.Max.X, 6);
        Assert.Equal(-2.56, court.Min.X, 6);
        Assert.Equal(1.7, court.Max.Y, 6);
    }

    [Fact]
    public void Polarised_two_terminal_parts_have_a_bold_bar_at_pin_1_and_no_triangle()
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

            // The long edges lie on the body (2.8 mm nominal) where the pads leave them clear.
            Assert.Contains(silk, l => l.Width == style.SilkscreenLineWidth && Math.Abs(l.Start.Y) >= 1.4 - 1e-9 && l.Start.Y == l.End.Y);
        }
    }

    [Fact]
    public void Pin_1_triangle_sits_under_the_body_pointing_at_pin_1()
    {
        PackageGeometry so14 = PackageFamilyTests.Describe(PackageFamilyTests.So14());
        var style = new FootprintStyle();
        foreach (Footprint f in Generate(so14).Select(r => r.Footprint))
        {
            FootprintPolygon triangle = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
            Assert.Equal(3, triangle.Points.Count);
            Pad pin1 = f.Pads.Single(p => p.Designator == "1");

            // Every corner under the body, clear of every pad.
            Assert.All(triangle.Points, p => Assert.True(so14.BodyRect.Contains(p), $"{f.Name}: {p} outside the body"));
            Assert.All(f.Pads, pad => Assert.DoesNotContain(triangle.Points, p => pad.Bounds.Inflate(style.SilkscreenToPadClearance - 1e-6).Contains(p, 0)));

            // Its tip is the corner nearest pin 1, level with it, pointing left at it.
            Vec2 tip = triangle.Points.MinBy(p => (p - pin1.Centre).Length);
            Assert.Equal(pin1.Centre.Y, tip.Y, 6);
            Assert.All(triangle.Points.Where(p => p != tip), p => Assert.True(p.X > tip.X));
        }
    }

    [Fact]
    public void The_designator_is_on_the_designator_layer()
    {
        Footprint n = Generate(PackageFamilyTests.Describe(PackageFamilyTests.So14()))[1].Footprint;
        FootprintText text = Assert.Single(n.Graphics.OfType<FootprintText>());
        Assert.Equal((FootprintLayer.TopDesignator, FootprintText.DesignatorText), (text.Layer, text.Text));
    }
}
