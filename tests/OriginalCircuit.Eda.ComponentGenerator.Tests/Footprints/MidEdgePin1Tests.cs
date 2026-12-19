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
/// Pin 1 in the middle of an edge (request 20261219-1600 item 4: Susumu PS2012G, In the middle of
/// the top edge, the outputs at the bottom corners): the silkscreen dot goes beyond pad 1, off that
/// edge, and the assembly outline has a V notch over it in place of a corner chamfer, which would
/// point at a corner pin. Pad 1 at a corner keeps the corner chamfer.
/// </summary>
public class MidEdgePin1Tests
{
    private static Footprint Custom(double pin1X, double pin1Y)
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new()
        {
            ["D"] = Dimension.Tolerance(1.25, 0.1), ["E"] = Dimension.Tolerance(2.0, 0.1), ["A"] = Dimension.Tolerance(0.4, 0.1),
        });
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(p, issues)!;
        var pattern = new ManufacturerLandPattern
        {
            Pads =
            [
                new ManufacturerPad { Number = "1", X = pin1X, Y = pin1Y, Width = 0.45, Height = 0.4 },
                new ManufacturerPad { Number = "2", X = -0.65, Y = -0.625, Width = 0.35, Height = 0.4 },
                new ManufacturerPad { Number = "3", X = 0.65, Y = -0.625, Width = 0.35, Height = 0.4 },
            ],
        };
        Footprint f = Assert.Single(FootprintGenerator.Generate(g, "X", pattern, Rotation.None, new StyleProfile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    private static List<Vec2> Assembly(Footprint f)
    {
        var lines = f.Graphics.Where(g => g.Layer == FootprintLayer.TopAssembly).OfType<FootprintLine>().ToList();
        return [.. lines.Select(l => l.Start)];
    }

    [Fact]
    public void A_pin_1_in_the_middle_of_the_top_edge_is_notched_and_dotted_above()
    {
        Footprint f = Custom(0, 0.625);
        FootprintArc dot = Assert.Single(f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Equal(0, dot.Centre.X, 6);
        Assert.True(dot.Centre.Y > 0.825, $"the dot at {dot.Centre} should be above pad 1");

        // The notch's point sits on the centre line, below the top edge; no corner is cut.
        List<Vec2> corners = Assembly(f);
        Assert.Contains(corners, v => Math.Abs(v.X) < 1e-6 && v.Y < 0.625 - 1e-6);
        Assert.Contains(corners, v => Math.Abs(v.X + 1.0) < 1e-6 && Math.Abs(v.Y - 0.625) < 1e-6);
        Assert.DoesNotContain(f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen), g => g is FootprintPolygon);
    }

    [Fact]
    public void A_pin_1_at_a_corner_keeps_the_corner_chamfer()
    {
        Footprint f = Custom(-0.65, 0.625);
        List<Vec2> corners = Assembly(f);
        Assert.DoesNotContain(corners, v => Math.Abs(v.X + 1.0) < 1e-6 && Math.Abs(v.Y - 0.625) < 1e-6);
        FootprintArc dot = Assert.Single(f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.True(dot.Centre.X < -1.0, $"the dot at {dot.Centre} should be left of the body");
    }
}
