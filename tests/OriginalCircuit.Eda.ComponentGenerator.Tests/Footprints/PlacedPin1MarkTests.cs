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
/// package.silkscreenPin1Dot and silkscreenPin1Triangle (requests 20261224-0716 and 0722): a Molex
/// microSD socket's dot stood at the body's end, 2.3 mm from pad 1, and a TE dual-row header's
/// between pads 1 and 2, under the contact.
/// </summary>
public class PlacedPin1MarkTests
{
    private static ManufacturerPad Rect(string number, double x, double y, double w, double h) =>
        new() { Number = number, X = x, Y = y, Width = w, Height = h, Shape = PadShapeName.Rect };

    /// <summary>A row of tails below the body, pin 1 on the right, as the microSD socket's.</summary>
    private static readonly ManufacturerPad[] s_tails = [Rect("1", 3.55, -3.51, 0.5, 1), Rect("2", 2.45, -3.51, 0.5, 1), Rect("3", 1.35, -3.51, 0.5, 1)];

    private static PackageDefinition Socket((double? X, double? Y)? dot, SilkscreenTriangle? triangle = null, string parameters = "{}")
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = 5.3, ["E"] = 11.3, ["A"] = 1.45 }, parameters);
        p.SilkscreenPin1Dot = dot is { } at ? new SilkscreenPointDefinition { X = at.X, Y = at.Y } : null;
        p.SilkscreenPin1Triangle = triangle;
        return p;
    }

    private static (Footprint Footprint, IReadOnlyList<string> Notes, IssueList Issues) Generate(PackageDefinition p, params ManufacturerPad[] pads)
    {
        var issues = new IssueList();
        FootprintResult r = FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "X", new ManufacturerLandPattern { Pads = [.. pads] }, Rotation.None, new StyleProfile(), issues)[0];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (r.Footprint, r.Notes, issues);
    }

    private static FootprintArc Dot(Footprint f) => Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());

    private static FootprintPolygon? Triangle(Footprint f) => f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>().SingleOrDefault();

    [Fact]
    public void The_dot_goes_where_the_definition_puts_it()
    {
        (Footprint usual, _, _) = Generate(Socket(null), s_tails);
        Assert.True(Dot(usual).Centre.X > 5.65);

        (Footprint placed, IReadOnlyList<string> notes, IssueList issues) = Generate(Socket((4.2, -3.51)), s_tails);
        Assert.Equal(new Vec2(4.2, -3.51), Dot(placed).Centre);
        Assert.Equal(Dot(usual).Radius, Dot(placed).Radius);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.DoesNotContain(notes, n => n.Contains("silkscreenPin1Dot", StringComparison.Ordinal));

        // Nothing else moves: the triangle, the outline, the assembly layer and the courtyard.
        Assert.Equal(usual.Graphics.Where(g => g is not FootprintArc).Select(g => g.Bounds), placed.Graphics.Where(g => g is not FootprintArc).Select(g => g.Bounds));
    }

    [Fact]
    public void It_moves_just_clear_of_a_pad_that_comes_too_near()
    {
        // The dot's edge would be 0.05 from pad 1: 0.15 further out leaves the 0.2 clearance.
        (Footprint f, IReadOnlyList<string> notes, _) = Generate(Socket((4.05, -3.51)), s_tails);
        Assert.Equal(4.2, Dot(f).Centre.X, 3);
        Assert.Equal(-3.51, Dot(f).Centre.Y, 3);
        string note = Assert.Single(notes, n => n.Contains("silkscreenPin1Dot", StringComparison.Ordinal));
        Assert.Contains("0.15 mm", note, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(3.55, -3.51)]
    [InlineData(3.0, -3.3)]
    [InlineData(1.9, -4.1)]
    public void Wherever_it_is_asked_for_it_ends_clear_of_the_copper(double x, double y)
    {
        (Footprint f, _, _) = Generate(Socket((x, y)), s_tails);
        FootprintArc dot = Dot(f);
        double edge = dot.Radius * 2;
        foreach (Pad pad in f.Pads)
        {
            Rect2 b = pad.Bounds;
            double dx = Math.Max(0, Math.Max(b.Min.X - dot.Centre.X, dot.Centre.X - b.Max.X)), dy = Math.Max(0, Math.Max(b.Min.Y - dot.Centre.Y, dot.Centre.Y - b.Max.Y));
            Assert.True(Math.Sqrt((dx * dx) + (dy * dy)) >= edge + 0.2 - 2e-3, $"{pad.Designator}: dot at {dot.Centre}");
        }
    }

    [Fact]
    public void With_no_clear_place_near_it_keeps_the_usual_spot_and_warns()
    {
        ManufacturerPad[] pads = [Rect("1", 0, -5, 6, 4), Rect("2", 0, 3, 1, 1)];
        (Footprint usual, _, _) = Generate(Socket(null), pads);
        (Footprint f, _, IssueList issues) = Generate(Socket((0, -5)), pads);
        Assert.Equal(Dot(usual).Centre, Dot(f).Centre);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("silkscreenPin1Dot", StringComparison.Ordinal));
    }

    [Fact]
    public void An_area_kept_clear_of_lines_does_not_move_it()
    {
        PackageDefinition p = Socket((4.2, -3.51));
        p.SilkscreenClearAreas = [new SilkscreenAreaDefinition { X = 4.2, Y = -3.51, Width = 2, Height = 2 }];
        Assert.Equal(new Vec2(4.2, -3.51), Dot(Generate(p, s_tails).Footprint).Centre);
    }

    [Theory]
    [InlineData(SilkscreenTriangle.TopLeft, -5.65, 2.65)]
    [InlineData(SilkscreenTriangle.TopRight, 5.65, 2.65)]
    [InlineData(SilkscreenTriangle.BottomLeft, -5.65, -2.65)]
    [InlineData(SilkscreenTriangle.BottomRight, 5.65, -2.65)]
    public void The_triangle_goes_to_the_corner_given(SilkscreenTriangle corner, double x, double y)
    {
        (Footprint f, _, IssueList issues) = Generate(Socket(null, corner), s_tails);
        Assert.Contains(Triangle(f)!.Points, p => (p - new Vec2(x, y)).Length < 1e-6);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void None_leaves_the_triangle_off_but_not_the_assembly_mark()
    {
        (Footprint usual, _, _) = Generate(Socket(null), s_tails);
        (Footprint f, _, _) = Generate(Socket(null, SilkscreenTriangle.None), s_tails);
        Assert.NotNull(Triangle(usual));
        Assert.Null(Triangle(f));
        Assert.Equal(Dot(usual).Centre, Dot(f).Centre);
        Assert.Equal(usual.On(FootprintLayer.TopAssembly).Select(g => g.Bounds), f.On(FootprintLayer.TopAssembly).Select(g => g.Bounds));
    }

    [Fact]
    public void A_corner_with_no_room_warns()
    {
        // A pad over the whole left half of the body.
        ManufacturerPad[] pads = [Rect("1", 4.5, -3.5, 0.5, 1), Rect("2", -2.8, 0, 5.8, 5.6)];
        (Footprint f, _, IssueList issues) = Generate(Socket(null, SilkscreenTriangle.TopLeft), pads);
        Assert.Null(Triangle(f));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("silkscreenPin1Triangle", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(null, 1.0)]
    [InlineData(1.0, null)]
    [InlineData(double.NaN, 0.0)]
    [InlineData(0.0, 5000.0)]
    public void Both_coordinates_are_needed_and_in_range(double? x, double? y)
    {
        var issues = new IssueList();
        PackageFamilies.Find("custom")!.Describe(Socket((x, y)), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.silkscreenPin1Dot");
    }

    [Theory]
    [InlineData("""{ "polarised": false }""")]
    [InlineData("""{ "polarityMark": "bar" }""")]
    public void A_part_without_the_marks_refuses_them(string parameters)
    {
        foreach (PackageDefinition p in new[] { Socket((4.2, -3.51), null, parameters), Socket(null, SilkscreenTriangle.TopLeft, parameters) })
        {
            var issues = new IssueList();
            PackageFamilies.Find("custom")!.Describe(p, issues);
            Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path!.StartsWith("package.silkscreenPin1", StringComparison.Ordinal));
        }
    }

    [Fact]
    public void Other_families_place_their_own_marks()
    {
        PackageDefinition p = PackageFamilyTests.Package("chip-resistor", new() { ["L"] = new(1.5, 1.6, 1.7), ["W"] = new(0.7, 0.8, 0.9), ["T"] = new(0.2, 0.3, 0.4), ["H"] = new(0.4, 0.45, 0.5) });
        p.SilkscreenPin1Triangle = SilkscreenTriangle.None;
        var issues = new IssueList();
        PackageFamilies.Find("chip-resistor")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.silkscreenPin1Triangle");
    }
}
