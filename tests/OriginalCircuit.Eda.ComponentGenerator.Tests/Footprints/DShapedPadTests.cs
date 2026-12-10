using OriginalCircuit.Eda.ComponentGenerator.Bodies;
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
/// Skyworks' QFN lands (Si5332 Fig 8.2, Si5344): D-shaped, square at the outer end and rounded
/// across the inner end; and a pin-1 chamfer on the D2 × E2 exposed pad of the 3D body.
/// </summary>
public class DShapedPadTests
{
    private static PackageDefinition Qfn(string parameters = """{ "nd": 5, "ne": 5 }""") => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Tolerance(4.0, 0.1), ["E"] = Dimension.Tolerance(4.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        ["D2"] = Dimension.Tolerance(2.5, 0.1), ["E2"] = Dimension.Tolerance(2.5, 0.1),
    }, parameters);

    [Theory]
    [InlineData(-1.975, 0.75, 0.85, 0.3, 1, 0)]   // left row: rounds toward +X
    [InlineData(1.975, 0.75, 0.85, 0.3, -1, 0)]   // right row: toward -X
    [InlineData(0.5, 1.975, 0.3, 0.85, 0, -1)]    // top row: toward -Y
    [InlineData(0.5, -1.975, 0.3, 0.85, 0, 1)]    // bottom row: toward +Y
    public void A_d_shaped_land_rounds_its_inner_end_only(double x, double y, double w, double h, int ix, int iy)
    {
        Pad pad = LandPatterns.DShaped(new Pad("1", new Vec2(x, y), w, h, PadShape.Rectangle));
        Assert.Equal(PadShape.Polygon, pad.Shape);
        Rect2 extent = Rect2.Bounding(pad.Outline!);
        Assert.Equal(w, extent.Width, 4);
        Assert.Equal(h, extent.Height, 4);

        double half = Math.Max(w, h) / 2, r = Math.Min(w, h) / 2;
        var inward = new Vec2(ix, iy);
        var across = new Vec2(-iy, ix);

        // The inner end comes to one point on the axis; the outer end keeps both square corners.
        Assert.Single(pad.Outline!, p => Math.Abs(Vec2.Dot(p, inward) - half) < 1e-4);
        Assert.Contains(pad.Outline!, p => Math.Abs(Vec2.Dot(p, inward) + half) < 1e-4 && Math.Abs(Vec2.Dot(p, across) - r) < 1e-4);
        Assert.Contains(pad.Outline!, p => Math.Abs(Vec2.Dot(p, inward) + half) < 1e-4 && Math.Abs(Vec2.Dot(p, across) + r) < 1e-4);
        Assert.True(Polygon2.SignedArea(pad.Outline!) > 0, "anticlockwise");
    }

    [Fact]
    public void A_manufacturer_pattern_draws_its_uniform_lands_d_shaped()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(Qfn());
        var mfr = new ManufacturerLandPattern
        {
            PadLength = 0.85, PadWidth = 0.3, RowSpacing = 3.95, Shape = PadShapeName.DShaped,
            Pads = [new ManufacturerPad { Number = "21", Width = 2.5, Height = 2.5, ExposedPad = true }],
        };
        LandPattern lands = LandPatterns.FromManufacturer(g, mfr, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(20, lands.Pads.Count(p => p.Shape == PadShape.Polygon));
        Assert.Equal(PadShape.Rectangle, lands.Pads.Single(p => p.Designator == "21").Shape);

        // Pin 1, top of the left row: square at x = -2.4, round toward the centre.
        Pad pin1 = lands.Pads.Single(p => p.Designator == "1");
        Assert.Equal(-2.4, pin1.PlacedOutline!.Min(p => p.X), 4);
        Assert.Equal(-1.55, pin1.PlacedOutline!.Max(p => p.X), 4);
    }

    [Fact]
    public void The_exposed_pad_s_chamfer_reaches_the_body()
    {
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Qfn(), "X", issues)!;
        BodyResult chamfered = BodyGenerator.Generate(Qfn("""{ "nd": 5, "ne": 5, "exposedPadChamfer": 0.4 }"""), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain.StepText, chamfered.StepText);

        PackageGeometry g = PackageFamilyTests.Describe(Qfn("""{ "nd": 5, "ne": 5, "exposedPadChamfer": 0.4 }"""));
        Assert.Equal(0.4, g.ExposedPads.Single().Chamfer);
    }

    [Theory]
    [InlineData(2.5)]
    [InlineData(0)]
    public void An_exposed_pad_chamfer_must_fit_the_pad(double chamfer)
    {
        var issues = new IssueList();
        PackageFamilies.Find("qfn")!.Describe(Qfn($$"""{ "nd": 5, "ne": 5, "exposedPadChamfer": {{chamfer.ToString(System.Globalization.CultureInfo.InvariantCulture)}} }"""), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith("params.exposedPadChamfer", StringComparison.Ordinal));
    }
}
