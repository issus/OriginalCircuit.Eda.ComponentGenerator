using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// package.outline (request 20261217-1520): the part's plan view, body and terminals standing out
/// past it (Omron B3S-1's gull wings to 9.0 mm), for the assembly outline, silkscreen and courtyard.
/// </summary>
public class PlanOutlineTests
{
    // A 6 x 6 switch body with a wing out to x = 4.5 at each corner terminal.
    private static readonly double[][] s_switch =
    [
        [-3, 3], [-3, 2.6], [-4.5, 2.6], [-4.5, 1.9], [-3, 1.9], [-3, -1.9], [-4.5, -1.9], [-4.5, -2.6], [-3, -2.6], [-3, -3],
        [3, -3], [3, -2.6], [4.5, -2.6], [4.5, -1.9], [3, -1.9], [3, 1.9], [4.5, 1.9], [4.5, 2.6], [3, 2.6], [3, 3],
    ];

    private static PackageDefinition Switch(double[][]? outline, string family = "custom")
    {
        PackageDefinition p = PackageFamilyTests.Package(family, new() { ["D"] = 6.0, ["E"] = 6.0, ["A"] = 2.5 }, """{ "polarised": false }""");
        p.Outline = outline is null ? null : [.. outline];
        return p;
    }

    private static ManufacturerLandPattern Pads() => new()
    {
        Pads =
        [
            new ManufacturerPad { Number = "1", X = -3.5, Y = 2.25, Width = 0.8, Height = 1.0 },
            new ManufacturerPad { Number = "2", X = 3.5, Y = 2.25, Width = 0.8, Height = 1.0 },
            new ManufacturerPad { Number = "3", X = -3.5, Y = -2.25, Width = 0.8, Height = 1.0 },
            new ManufacturerPad { Number = "4", X = 3.5, Y = -2.25, Width = 0.8, Height = 1.0 },
        ],
    };

    private static Footprint Generate(PackageDefinition p)
    {
        var issues = new IssueList();
        FootprintResult r = Assert.Single(FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "SW", Pads(), Rotation.None, new StyleProfile(), issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return r.Footprint;
    }

    private static Rect2 Extent(Footprint f, FootprintLayer layer) =>
        f.Graphics.Where(g => g.Layer == layer).Select(g => g.Bounds).Aggregate((a, b) => a.Union(b));

    [Fact]
    public void The_assembly_outline_and_courtyard_follow_the_wings()
    {
        Footprint plain = Generate(Switch(null));
        Footprint shaped = Generate(Switch(s_switch));

        // The body box alone stops at x = 3; the outline reaches the wings' tips at 4.5.
        Assert.True(Extent(plain, FootprintLayer.TopAssembly).Max.X < 3.2);
        Assert.InRange(Extent(shaped, FootprintLayer.TopAssembly).Max.X, 4.5, 4.6); // the line width past the tips
        Assert.Contains(shaped.Graphics.OfType<FootprintLine>(), l => l.Layer == FootprintLayer.TopAssembly && l.Start == new Vec2(-4.5, 2.6) && l.End == new Vec2(-4.5, 1.9));
        Assert.True(Extent(shaped, FootprintLayer.TopCourtyard).Max.X >= 4.5 + 0.2 - 1e-6);
        Assert.True(Extent(plain, FootprintLayer.TopCourtyard).Max.X < 4.5);

        // The silkscreen follows the outline where it is clear of the pads.
        Assert.Contains(shaped.Graphics.OfType<FootprintLine>(), l => l.Layer == FootprintLayer.TopSilkscreen && Math.Abs(l.Start.X - 4.5) < 0.2 && Math.Abs(l.End.X - 4.5) < 0.2);
    }

    [Fact]
    public void A_pin_header_takes_an_outline()
    {
        PackageDefinition p = ThroughHoleFamilyTests.Header();
        p.Outline = [[-2.54, 6.35], [-2.54, -6.35], [2.54, -6.35], [2.54, 6.35]];
        var issues = new IssueList();
        Assert.NotNull(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("pin-header")!.Describe(p, issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Theory]
    [InlineData("dfn")]
    public void Other_families_refuse_it(string family)
    {
        PackageDefinition p = PackageFamilyTests.Package(family, new()
        {
            ["D"] = 2.0, ["E"] = 2.0, ["A"] = 0.8, ["e"] = 0.5, ["b"] = 0.25, ["L"] = 0.35,
        }, """{ "pinsPerSide": 3 }""");
        p.Outline = [[-1, 1], [-1, -1], [1, -1], [1, 1]];
        var issues = new IssueList();
        Assert.Null(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find(family)!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.outline");
    }

    [Fact]
    public void A_crossed_or_short_outline_is_refused()
    {
        foreach (double[][] bad in new[] { new[] { new[] { 0.0, 0 }, [1, 0] }, [[0, 0], [2, 2], [2, 0], [0, 2]], [[0, 0], [1, 0], [double.NaN, 1]] })
        {
            var issues = new IssueList();
            Assert.Null(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("custom")!.Describe(Switch(bad), issues));
            Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.outline");
        }
    }

    /// <summary>
    /// A box with <paramref name="teeth"/> square teeth along its top, 3 + 4 × teeth corners, as an
    /// outline that follows every pin of a long header does (request 20261222-0230 item 4).
    /// </summary>
    private static double[][] Comb(int teeth)
    {
        var points = new List<double[]> { new[] { -3.0, -3 }, new[] { 3.0, -3 }, new[] { 3.0, 3 } };
        double w = 6.0 / ((2 * teeth) + 1);
        for (int k = 0; k < teeth; k++)
        {
            double x = 3 - (((2 * k) + 1) * w);
            points.AddRange([[x, 3], [x, 3.2], [x - w, 3.2], [x - w, 3]]);
        }

        points.Add([-3.0, 3]);
        return [.. points];
    }

    [Theory]
    [InlineData(250, false)]
    [InlineData(256, true)]
    public void An_outline_takes_up_to_1024_corners(int teeth, bool tooMany)
    {
        PackageDefinition p = Switch(Comb(teeth));
        var issues = new IssueList();
        _ = OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("custom")!.Describe(p, issues);
        Assert.Equal(tooMany, issues.All.Any(i => i.Severity == IssueSeverity.Error && i.Path == "package.outline"));
    }
}
