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
/// A manufacturer pad with shaped corners (request 20261217-0400 item 9): Skyworks SKYA21003's
/// exposed pad with an R0.20 pin-1 notch, and rounded corners.
/// </summary>
public class ShapedCornerPadTests
{
    private static PackageDefinition Qfn() => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = Dimension.Tolerance(4.0, 0.1), ["E"] = Dimension.Tolerance(4.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        ["D2"] = Dimension.Tolerance(2.5, 0.1), ["E2"] = Dimension.Tolerance(2.5, 0.1),
    }, """{ "nd": 5, "ne": 5 }""");

    private static (Pad? Pad, IssueList Issues) Exposed(List<CornerDefinition> corners, double rotation = 0)
    {
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern
        {
            PadLength = 0.85, PadWidth = 0.3, RowSpacing = 3.95,
            Pads = [new ManufacturerPad { Number = "21", Width = 2.5, Height = 2.0, ExposedPad = true, Corners = corners, Rotation = rotation }],
        };
        LandPattern lands = LandPatterns.FromManufacturer(PackageFamilyTests.Describe(Qfn()), mfr, new FootprintStyle(), issues);
        return (lands.Pads.SingleOrDefault(p => p.Designator == "21"), issues);
    }

    [Fact]
    public void A_pin_1_notch_cuts_a_quarter_circle_from_the_top_left()
    {
        (Pad? pad, IssueList issues) = Exposed([new CornerDefinition { Corner = PadCorner.TopLeft, Shape = CornerShape.Notch, Size = 0.2 }]);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(PadShape.Polygon, pad!.Shape);
        Assert.Equal(PadRole.ExposedPad, pad.Role);
        IReadOnlyList<Vec2> o = pad.Outline!;
        Assert.Equal(3 + 9, o.Count);
        Rect2 extent = Rect2.Bounding(o);
        Assert.Equal((2.5, 2.0), (Math.Round(extent.Width, 6), Math.Round(extent.Height, 6)));
        Assert.DoesNotContain(o, p => p == new Vec2(-1.25, 1.0));
        Assert.Contains(o, p => p == new Vec2(-1.05, 1.0));
        Assert.Contains(o, p => p == new Vec2(-1.25, 0.8));

        // The notch's middle is 0.2 in from the corner, along its diagonal.
        double r = 0.2 / Math.Sqrt(2);
        Assert.Contains(o, p => Math.Abs(p.X - (-1.25 + r)) < 1e-6 && Math.Abs(p.Y - (1.0 - r)) < 1e-6);
        Assert.True(Polygon2.SignedArea(o) > 0, "anticlockwise");
        Assert.True(Polygon2.SignedArea(o) < 2.5 * 2.0, "the notch takes area away");
    }

    [Fact]
    public void Round_and_chamfered_corners_stay_inside_the_rectangle()
    {
        (Pad? pad, IssueList issues) = Exposed(
        [
            new CornerDefinition { Corner = PadCorner.TopRight, Shape = CornerShape.Round, Size = 0.3 },
            new CornerDefinition { Corner = PadCorner.BottomLeft, Shape = CornerShape.Chamfer, Size = 0.4, SizeY = 0.2 },
        ]);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<Vec2> o = pad!.Outline!;
        double r = 0.3 - (0.3 / Math.Sqrt(2));
        Assert.Contains(o, p => Math.Abs(p.X - (1.25 - r)) < 1e-6 && Math.Abs(p.Y - (1.0 - r)) < 1e-6);
        Assert.Contains(o, p => p == new Vec2(-0.85, -1.0));
        Assert.Contains(o, p => p == new Vec2(-1.25, -0.8));
        Assert.Contains(o, p => p == new Vec2(-1.25, 1.0));
    }

    [Theory]
    [InlineData(CornerShape.Round, 1.1)]
    [InlineData(CornerShape.Notch, 2.1)]
    [InlineData(CornerShape.Chamfer, 0)]
    public void Corners_that_do_not_fit_are_refused(CornerShape shape, double size)
    {
        (_, IssueList issues) = Exposed([new CornerDefinition { Corner = PadCorner.TopLeft, Shape = shape, Size = size }]);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(".corners[0].size", StringComparison.Ordinal));
    }

    [Fact]
    public void A_corner_is_shaped_once()
    {
        (_, IssueList issues) = Exposed(
        [
            new CornerDefinition { Corner = PadCorner.TopLeft, Shape = CornerShape.Notch, Size = 0.2 },
            new CornerDefinition { Corner = PadCorner.TopLeft, Shape = CornerShape.Round, Size = 0.2 },
        ]);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(".corners[1].corner", StringComparison.Ordinal));
    }
}
