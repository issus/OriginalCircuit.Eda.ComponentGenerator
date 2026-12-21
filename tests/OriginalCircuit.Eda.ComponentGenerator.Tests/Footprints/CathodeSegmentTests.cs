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
/// A polarised radial can's silkscreen marks its cathode with a filled segment under the body, as
/// the stripe sits on the sleeve, instead of the pin-1 dot (request 20261212-2330): the area between
/// the circle and a chord across the lead line at the silkscreen clearance beyond the cathode pad.
/// </summary>
public class CathodeSegmentTests
{
    private static readonly FootprintStyle Style = new();

    private static Footprint Radial(double diameter, double pitch, double pad, bool polarised = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("radial", new()
        {
            ["D"] = Dimension.Tolerance(diameter, 0.5), ["A"] = Dimension.Tolerance(11.0, 1.0),
            ["e"] = Dimension.Tolerance(pitch, 0.5), ["b"] = Dimension.Tolerance(0.5, 0.05),
        }, polarised ? """{ "polarised": true }""" : """{ "polarised": false }""");
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("radial")!.Describe(p, issues)!;
        var pattern = new ManufacturerLandPattern { PadWidth = pad, Drill = 0.8, Shape = PadShapeName.Circle, Pin1Shape = PadShapeName.Rect };
        Footprint f = Assert.Single(FootprintGenerator.Generate(g, "X", pattern, Rotation.None, HouseRule.Profile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    private static List<FootprintGraphic> Silk(Footprint f) => [.. f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen)];

    private static bool HasDot(Footprint f) => Silk(f).OfType<FootprintArc>().Any(a => a.Radius < 0.5);

    [Fact]
    public void A_polarised_can_has_a_filled_segment_beyond_the_cathode_pad_and_no_dot()
    {
        // φ8 on 3.5 pitch, φ1.5 pads: pad 2 reaches x 2.5, so the chord is at 2.5 + 0.2 + w/2.
        Footprint f = Radial(8.0, 3.5, 1.5);
        FootprintPolygon segment = Assert.Single(Silk(f).OfType<FootprintPolygon>());
        double chord = 1.75 + 0.75 + Style.SilkscreenToPadClearance + (Style.SilkscreenLineWidth / 2);
        Assert.Equal(chord, segment.Points.Min(v => v.X), 6);
        Assert.Equal(4.0, segment.Points.Max(v => v.X), 3);
        Assert.All(segment.Points, v => Assert.True(v.Length <= 4.0 + 1e-6, $"{v} is outside the circle"));

        // The chord's ends are on the circle, symmetric about the lead line.
        double halfChord = Math.Sqrt((4.0 * 4.0) - (chord * chord));
        Assert.Equal(halfChord, segment.Points.Max(v => v.Y), 3);
        Assert.Equal(-halfChord, segment.Points.Min(v => v.Y), 3);
        Assert.False(HasDot(f));
    }

    [Fact]
    public void A_small_can_on_narrow_pitch_still_gets_a_readable_segment()
    {
        // The reviewer's example: φ5 on 2.0 pitch with φ1.5 pads leaves a segment 0.43 deep.
        Footprint f = Radial(5.0, 2.0, 1.5);
        FootprintPolygon segment = Assert.Single(Silk(f).OfType<FootprintPolygon>());
        Assert.Equal(2.5 - (1.75 + Style.SilkscreenToPadClearance + (Style.SilkscreenLineWidth / 2)), 2.5 - segment.Points.Min(v => v.X), 6);
        Assert.False(HasDot(f));
    }

    [Fact]
    public void The_assembly_layer_draws_the_same_chord()
    {
        Footprint f = Radial(8.0, 3.5, 1.5);
        FootprintPolygon segment = Assert.Single(Silk(f).OfType<FootprintPolygon>());
        FootprintLine chord = Assert.Single(f.Graphics.Where(g => g.Layer == FootprintLayer.TopAssembly).OfType<FootprintLine>());
        Assert.Equal(segment.Points[0], chord.Start);
        Assert.Equal(segment.Points[^1], chord.End);
    }

    [Fact]
    public void Where_the_pads_leave_too_shallow_a_segment_the_dot_marks_pin_1()
    {
        // φ5 on 2.5 pitch with φ1.8 pads: the chord would sit 2.425 from the centre, 0.075 deep.
        Footprint f = Radial(5.0, 2.5, 1.8);
        Assert.Empty(Silk(f).OfType<FootprintPolygon>());
        Assert.True(HasDot(f));
        Assert.Empty(f.Graphics.Where(g => g.Layer == FootprintLayer.TopAssembly).OfType<FootprintLine>());

        // The dot is inside the can, beside the cathode pad (request 20261216-2300).
        Assert.All(Silk(f).OfType<FootprintArc>().Where(a => a.Radius < 0.5), a => Assert.True(a.Centre.Length + a.Radius + (a.Width / 2) <= 2.5 - (Style.SilkscreenLineWidth / 2) + 1e-6, $"the dot at {a.Centre} reaches past the can"));
    }

    [Fact]
    public void An_unpolarised_can_has_neither()
    {
        Footprint f = Radial(8.0, 3.5, 1.5, polarised: false);
        Assert.Empty(Silk(f).OfType<FootprintPolygon>());
        Assert.False(HasDot(f));
    }

    [Fact]
    public void Leads_formed_out_to_the_can_s_edge_put_the_dot_between_the_pads()
    {
        // φ5 on 5.0 pitch (AISHI RS 5x11-F5): the pads sit on the can's edge, so the dot goes on
        // the lead line inside the can, on the cathode's side, clear of its pad.
        Footprint f = Radial(5.0, 5.0, 1.55);
        FootprintArc dot = Assert.Single(Silk(f).OfType<FootprintArc>(), a => a.Radius < 0.5);
        Assert.Equal(0, dot.Centre.Y, 6);
        Assert.True(dot.Centre.X > 0, "the dot is on the cathode's side");
        Assert.True(dot.Centre.X + dot.Radius + (dot.Width / 2) <= 2.5 - (Style.SilkscreenLineWidth / 2) + 1e-6, "the dot is inside the can");
        Assert.True(dot.Centre.X + (dot.Width / 2) + dot.Radius <= 2.5 - 0.775 - Style.SilkscreenToPadClearance + 1e-6, "the dot is clear of the cathode pad");
    }
}
