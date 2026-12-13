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
/// A right-angle chip LED marks its cathode end, as a top-mount one does, whichever pad is numbered
/// 1 (request 20261214-0200): the silkscreen dot and the assembly chamfer go beside the cathode.
/// </summary>
public class RightAngleLedMarkTests
{
    /// <summary>A Lite-On LTST-S270-style side-view part: 3.2 × 1.0, 1.5 high built flat, cathode on the right with anodeFirst.</summary>
    private static Footprint RightAngle(bool anodeFirst)
    {
        PackageDefinition p = PackageFamilyTests.Package("chip-led", new()
        {
            ["L"] = Dimension.Tolerance(3.2, 0.1), ["W"] = Dimension.Tolerance(1.0, 0.1), ["A"] = Dimension.Tolerance(1.5, 0.1),
            ["T"] = new Dimension(0.3, null, null), ["S"] = new Dimension(0.5, null, null), ["d"] = new Dimension(0, null, null), ["L1"] = new Dimension(2.6, null, null),
        }, anodeFirst ? """{ "mounting": "right-angle", "anodeFirst": true }""" : """{ "mounting": "right-angle" }""");
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("chip-led")!.Describe(p, issues)!;
        var pattern = new ManufacturerLandPattern
        {
            Pads =
            [
                new ManufacturerPad { Number = "1", X = -1.35, Y = 0.4, Width = 0.9, Height = 1.0 },
                new ManufacturerPad { Number = "2", X = 1.35, Y = 0.4, Width = 0.9, Height = 1.0 },
            ],
        };
        Footprint f = Assert.Single(FootprintGenerator.Generate(g, "X", pattern, Rotation.None, new StyleProfile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    /// <summary>The silkscreen dot's centre.</summary>
    private static Vec2 Dot(Footprint f) => f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen).OfType<FootprintArc>().Single(a => a.Radius < 0.5).Centre;

    /// <summary>The assembly outline's corner points: the chamfered corner has two, off the body's corner.</summary>
    private static List<Vec2> Assembly(Footprint f) =>
        [.. f.Graphics.Where(g => g.Layer == FootprintLayer.TopAssembly).OfType<FootprintLine>().SelectMany(l => new[] { l.Start, l.End })];

    [Theory]
    [InlineData(false, -1)]
    [InlineData(true, 1)]
    public void The_dot_and_the_chamfer_mark_the_cathode_end(bool anodeFirst, int side)
    {
        Footprint f = RightAngle(anodeFirst);
        Assert.Equal(side, Math.Sign(Dot(f).X));

        // The chamfer cuts the top corner at the cathode's end: no assembly point sits on that corner.
        List<Vec2> points = Assembly(f);
        double right = points.Max(v => v.X), left = points.Min(v => v.X), top = points.Max(v => v.Y);
        Vec2 corner = side < 0 ? new Vec2(left, top) : new Vec2(right, top);
        Vec2 other = side < 0 ? new Vec2(right, top) : new Vec2(left, top);
        Assert.DoesNotContain(points, v => (v - corner).Length < 1e-6);
        Assert.Contains(points, v => (v - other).Length < 1e-6);
    }
}
