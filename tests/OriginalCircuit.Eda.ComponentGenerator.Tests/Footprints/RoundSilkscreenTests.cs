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
/// A round body's silkscreen is its circle, broken into arcs where it would come near a pad: a
/// φ5 can with its leads formed out to 5.0 mm (Rubycon TA) has its holes on the circle.
/// </summary>
public class RoundSilkscreenTests
{
    private static Footprint Radial(double pitch)
    {
        PackageDefinition p = PackageFamilyTests.Package("radial", new()
        {
            ["D"] = Dimension.Tolerance(5.0, 0.5), ["A"] = Dimension.Tolerance(11.0, 1.0),
            ["e"] = Dimension.Tolerance(pitch, 0.5), ["b"] = Dimension.Tolerance(0.5, 0.05),
        }, """{ "polarised": true }""");
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("radial")!.Describe(p, issues)!;
        var pattern = new ManufacturerLandPattern { PadWidth = 1.5, Drill = 0.8, Shape = PadShapeName.Circle, Pin1Shape = PadShapeName.Rect };
        Footprint f = Assert.Single(FootprintGenerator.Generate(g, "X", pattern, Rotation.None, HouseRule.Profile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    private static List<FootprintGraphic> Silk(Footprint f) => [.. f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen)];

    [Fact]
    public void A_circle_clear_of_the_pads_is_drawn_whole()
    {
        FootprintArc circle = Assert.Single(Silk(Radial(2.0)).OfType<FootprintArc>(), a => a.Radius == 2.5);
        Assert.Equal(360, circle.SweepAngle);
    }

    [Fact]
    public void A_circle_through_the_pads_is_broken_into_arcs_clear_of_them()
    {
        Footprint f = Radial(5.0);
        List<FootprintGraphic> silk = Silk(f);
        Assert.Empty(silk.OfType<FootprintLine>());
        var arcs = silk.OfType<FootprintArc>().Where(a => a.Radius == 2.5).ToList();
        Assert.Equal(2, arcs.Count);

        // Above and below the pads, symmetric about both axes: the top arc is centred on 90°.
        FootprintArc top = Assert.Single(arcs, a => a.StartAngle < 90 && a.StartAngle + a.SweepAngle > 90);
        Assert.Equal(90, top.StartAngle + (top.SweepAngle / 2), 6);
        Assert.Equal(top.SweepAngle, arcs.Single(a => a != top).SweepAngle, 6);

        // Every point of every arc keeps the profile's clearance from every pad.
        var style = new FootprintStyle();
        double clear = style.SilkscreenToPadClearance + (style.SilkscreenLineWidth / 2);
        foreach (FootprintArc arc in arcs)
        {
            for (int i = 0; i <= 100; i++)
            {
                double a = (arc.StartAngle + (arc.SweepAngle * i / 100)) * Math.PI / 180;
                var p = new Vec2(2.5 * Math.Cos(a), 2.5 * Math.Sin(a));
                Assert.All(f.Pads, pad => Assert.False(pad.Bounds.Inflate(clear - 1e-6).Contains(p), $"{p} is near pad {pad.Designator}"));
            }
        }
    }
}
