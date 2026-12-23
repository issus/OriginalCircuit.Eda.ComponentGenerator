using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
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
/// package.innerOutlines and package.silkscreenClipping (requests 20261223-0305 and -0335): a
/// switch's lever, slot or button on silkscreen and the assembly layer, clipped to true shapes.
/// </summary>
public class InnerOutlineTests
{
    private const double Clear = 0.2 + (0.15 / 2);

    private static PackageDefinition Switch(double d, double e, params InnerOutlineDefinition[] inner)
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = d, ["E"] = e, ["A"] = 4.0 }, """{ "polarised": false }""");
        p.InnerOutlines = [.. inner];
        return p;
    }

    private static ManufacturerPad Round(string number, double x, double y, double size, double drill) =>
        new() { Number = number, X = x, Y = y, Width = size, Height = size, Shape = PadShapeName.Circle, Drill = drill };

    private static ManufacturerPad Rect(string number, double x, double y, double w, double h) =>
        new() { Number = number, X = x, Y = y, Width = w, Height = h, Shape = PadShapeName.Rect };

    private static FootprintResult Generate(PackageDefinition p, params ManufacturerPad[] pads)
    {
        var issues = new IssueList();
        FootprintResult r = FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "SW", new ManufacturerLandPattern { Pads = [.. pads] }, Rotation.None, new StyleProfile(), issues)[0];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return r;
    }

    private static List<FootprintGraphic> On(FootprintResult r, FootprintLayer layer) => [.. r.Footprint.Graphics.Where(g => g.Layer == layer)];

    private static bool HasLine(IEnumerable<FootprintGraphic> graphics, Vec2 a, Vec2 b) => graphics.OfType<FootprintLine>().Any(l =>
        ((l.Start - a).Length < 1e-4 && (l.End - b).Length < 1e-4) || ((l.Start - b).Length < 1e-4 && (l.End - a).Length < 1e-4));

    /// <summary>The least distance from any silkscreen line's centre to a pad's or hole's true shape, sampled every 0.01 mm.</summary>
    private static double Nearest(FootprintResult r)
    {
        IEnumerable<Vec2> Points(FootprintGraphic g)
        {
            Stroke s = g switch
            {
                FootprintLine l => new LineStroke(l.Start, l.End),
                FootprintArc a => new ArcStroke(a.Centre, a.Radius, a.StartAngle, a.SweepAngle),
                _ => throw new InvalidOperationException(),
            };
            int n = Math.Max(1, (int)(s.Length / 0.01));
            return Enumerable.Range(0, n + 1).Select(i => s.At((double)i / n));
        }

        double Distance(Pad pad, Vec2 p)
        {
            RoundedShape shape = RoundedShape.Rectangle(Rect2.Centred(pad.Centre, pad.Width, pad.Height), pad.Shape == Model.PadShape.Rectangle ? 0 : Math.Min(pad.Width, pad.Height) / 2);
            return shape.Core.Count >= 3 && Polygon2.ContainsStrictly(shape.Core, p) ? 0
                : (shape.Core.Count == 1 ? (p - shape.Core[0]).Length : shape.Edges.Min(e => Polygon2.SegmentDistance(p, e.A, e.B))) - shape.Radius;
        }

        return On(r, FootprintLayer.TopSilkscreen).SelectMany(Points).Min(p => r.Footprint.Pads.Min(pad => Distance(pad, p)));
    }

    [Fact]
    public void A_button_clear_of_the_pads_is_one_whole_circle_on_both_layers()
    {
        // Omron B3F-1000: a 3.5 mm plunger in a 6 x 6 body, pads at 6.5 x 4.5.
        FootprintResult r = Generate(Switch(6, 6, new InnerOutlineDefinition { Diameter = 3.5 }),
            Round("1", 3.25, -2.25, 1.6, 1), Round("2", -3.25, -2.25, 1.6, 1), Round("3", 3.25, 2.25, 1.6, 1), Round("4", -3.25, 2.25, 1.6, 1));

        foreach (FootprintLayer layer in new[] { FootprintLayer.TopSilkscreen, FootprintLayer.TopAssembly })
        {
            FootprintArc button = Assert.Single(On(r, layer).OfType<FootprintArc>());
            Assert.Equal((Vec2.Zero, 1.75, 0.0, 360.0), (button.Centre, button.Radius, button.StartAngle, button.SweepAngle));
        }

        Assert.DoesNotContain(r.Notes, n => n.Contains("innerOutlines", StringComparison.Ordinal));
    }

    [Fact]
    public void A_lever_is_cut_clear_of_a_round_pads_true_shape()
    {
        // C&K S series: the lever's left edge crosses the middle pad and passes the top pad's corner.
        FootprintResult r = Generate(Switch(22.99, 13.46, new InnerOutlineDefinition { Y = 2.285, Width = 5.59, Height = 7.11 }),
            Round("1", -3.81, -6.35, 2.55, 1.85), Round("2", -3.81, 0, 2.55, 1.85), Round("3", -3.81, 6.35, 2.55, 1.85));
        List<FootprintGraphic> silk = On(r, FootprintLayer.TopSilkscreen);

        // The right edge is whole; the left runs between the points 1.275 + 0.275 from the pads' centres.
        Assert.True(HasLine(silk, new Vec2(2.795, -1.27), new Vec2(2.795, 5.84)));
        double half = Math.Sqrt((1.55 * 1.55) - (1.015 * 1.015));
        Assert.True(HasLine(silk, new Vec2(-2.795, half), new Vec2(-2.795, 6.35 - half)));
        Assert.InRange(Nearest(r), Clear - 1e-6, Clear + 1e-3);

        // Whole on the assembly layer.
        Assert.True(HasLine(On(r, FootprintLayer.TopAssembly), new Vec2(-2.795, -1.27), new Vec2(-2.795, 5.84)));
    }

    [Fact]
    public void A_shape_of_which_only_dashes_are_clear_stays_off_silkscreen()
    {
        // NKK SS12SBP: the slot and lever lie over the pads, leaving two 0.5 mm dashes between them.
        FootprintResult r = Generate(Switch(10.2, 4, new InnerOutlineDefinition { Width = 1.4, Height = 3.7 }, new InnerOutlineDefinition { Y = 1, Width = 1.2, Height = 1.5 }),
            Rect("1", 0, 2, 1.5, 1.5), Round("2", 0, 0, 1.5, 0.8), Round("3", 0, -2, 1.5, 0.8));

        Assert.Equal(4, On(r, FootprintLayer.TopSilkscreen).Count);
        Assert.Equal(4 + 4 + 4, On(r, FootprintLayer.TopAssembly).Count);
        Assert.Equal(2, r.Notes.Count(n => n.Contains("left off silkscreen", StringComparison.Ordinal)));
    }

    [Fact]
    public void Silkscreen_false_keeps_a_shape_on_the_assembly_layer_only()
    {
        FootprintResult r = Generate(Switch(6, 6, new InnerOutlineDefinition { Diameter = 2, Silkscreen = false }), Rect("1", -4, 0, 1, 1), Rect("2", 4, 0, 1, 1));
        Assert.Empty(On(r, FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Single(On(r, FootprintLayer.TopAssembly).OfType<FootprintArc>());
    }

    [Theory]
    [InlineData(2.0)]
    [InlineData(1.99)] // rounded to just inside the edge
    [InlineData(2.01)]
    public void A_side_lever_and_the_body_are_one_silhouette(double root)
    {
        // NKK SS12SBH: a 2.5 x 1.5 lever out of the +X side, its root on the body's edge.
        FootprintResult r = Generate(Switch(10.2, 4, new InnerOutlineDefinition { X = (4.5 + root) / 2, Y = 1, Width = 4.5 - root, Height = 1.5 }),
            Round("1", 0, 2, 1.5, 0.8), Round("2", 0, 0, 1.5, 0.8), Round("3", 0, -2, 1.5, 0.8));
        foreach (FootprintLayer layer in new[] { FootprintLayer.TopSilkscreen, FootprintLayer.TopAssembly })
        {
            List<FootprintGraphic> drawn = On(r, layer);
            Assert.True(HasLine(drawn, new Vec2(2, -5.1), new Vec2(2, 0.25)));
            Assert.True(HasLine(drawn, new Vec2(2, 1.75), new Vec2(2, 5.1)));
            Assert.True(HasLine(drawn, new Vec2(4.5, 0.25), new Vec2(4.5, 1.75)));
            Assert.DoesNotContain(drawn.OfType<FootprintLine>(), l => Math.Abs(l.Start.X - 2) < 0.02 && Math.Abs(l.End.X - 2) < 0.02 && Math.Min(l.Start.Y, l.End.Y) < 1 && Math.Max(l.Start.Y, l.End.Y) > 1);
        }

        Rect2 courtyard = On(r, FootprintLayer.TopCourtyard).Select(g => g.Bounds).Aggregate((a, b) => a.Union(b));
        Assert.True(courtyard.Max.X >= 4.5 + 0.2);
    }

    [Fact]
    public void A_shape_flush_inside_the_edge_leaves_the_body_outline_closed()
    {
        FootprintResult r = Generate(Switch(6, 6, new InnerOutlineDefinition { X = 2, Width = 2, Height = 2 }), Rect("1", -4, 0, 1, 1));
        List<FootprintGraphic> silk = On(r, FootprintLayer.TopSilkscreen);
        Assert.True(HasLine(silk, new Vec2(3, -3), new Vec2(3, 3)));
        Assert.False(HasLine(silk, new Vec2(3, -1), new Vec2(3, 1)));
        Assert.True(HasLine(silk, new Vec2(1, -1), new Vec2(1, 1)));
    }

    [Fact]
    public void A_shape_gives_way_to_the_pin_1_dot()
    {
        PackageDefinition p = Switch(6, 6, new InnerOutlineDefinition { X = -3.3, Y = 2, Width = 0.6, Height = 3 });
        p.Params = null;
        FootprintResult r = Generate(p, Rect("1", 0, 2, 1, 1), Rect("2", 0, -2, 1, 1));
        FootprintArc dot = Assert.Single(On(r, FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Equal(new Vec2(-3.35, 2), dot.Centre);

        // The lever's edge is 0.25 from the dot's centre: cut where it comes within the dot's radius, the
        // clearance and half the line, 0.475.
        double half = Math.Sqrt((0.475 * 0.475) - (0.25 * 0.25));
        List<FootprintGraphic> silk = On(r, FootprintLayer.TopSilkscreen);
        Assert.True(HasLine(silk, new Vec2(-3.6, 3.5), new Vec2(-3.6, 2 + half)));
        Assert.True(HasLine(silk, new Vec2(-3.6, 2 - half), new Vec2(-3.6, 0.5)));
    }

    [Fact]
    public void A_shape_keeps_out_of_a_wider_mask_opening()
    {
        ManufacturerPad wide = Rect("1", -4, 0, 1, 1);
        wide.MaskExpansion = 1.0;
        FootprintResult r = Generate(Switch(9, 9, new InnerOutlineDefinition { Width = 5, Height = 4 }), wide, Rect("2", 4, 0, 1, 1));
        List<FootprintGraphic> silk = On(r, FootprintLayer.TopSilkscreen);
        Assert.DoesNotContain(silk.OfType<FootprintLine>(), l => l.Start.X == -2.5 && l.End.X == -2.5 && l.Start.Y * l.End.Y < 0);
        Assert.Contains(silk.OfType<FootprintLine>(), l => l.Start.X == 2.5 && l.End.X == 2.5 && l.Start.Y * l.End.Y < 0);
    }

    [Fact]
    public void Shape_clipping_leaves_the_outline_beside_round_peg_holes()
    {
        // C&K PTS820J 15P: peg holes just inside the outline; their boxes took all of it.
        ManufacturerPad[] pads =
        [
            Rect("1", -2.075, 0, 0.95, 1.4), Rect("2", 2.075, 0, 0.95, 1.4),
            Rect("MP", -1.575, 1.525, 1.15, 0.75), Rect("MP", 1.575, 1.525, 1.15, 0.75), Rect("MP", -1.575, -1.525, 1.15, 0.75), Rect("MP", 1.575, -1.525, 1.15, 0.75),
        ];
        PackageDefinition p = Switch(2.9, 3.9);
        p.Holes = [new() { Y = 0.9, Diameter = 0.8 }, new() { Y = -0.9, Diameter = 0.8 }];
        Assert.Empty(On(Generate(p, pads), FootprintLayer.TopSilkscreen));

        p.SilkscreenClipping = SilkscreenClipping.Shape;
        FootprintResult shaped = Generate(p, pads);
        List<FootprintLine> lines = [.. On(shaped, FootprintLayer.TopSilkscreen).Cast<FootprintLine>()];
        Assert.Equal(4, lines.Count);
        double hole = Math.Sqrt((0.675 * 0.675) - (0.55 * 0.55));
        Assert.True(HasLine(lines, new Vec2(-0.725, 1.45), new Vec2(-hole, 1.45)));
        Assert.InRange(Nearest(shaped), Clear - 1e-6, Clear + 1e-3);
    }

    [Fact]
    public void Rounded_and_polygon_shapes_clip_by_their_corners_and_arcs()
    {
        FootprintResult r = Generate(Switch(8, 8, new InnerOutlineDefinition { Width = 2, Height = 5, CornerRadius = 1 },
                new InnerOutlineDefinition { X = 1, Points = [[1, -1], [2, 0], [1, 1]] }),
            Rect("1", 0, 3, 1, 1), Rect("2", 0, -5, 1, 1));
        List<FootprintGraphic> silk = On(r, FootprintLayer.TopSilkscreen);

        // The stadium's top end is cut by pad 1 into two arcs; its bottom end is one half circle.
        List<FootprintArc> arcs = [.. silk.OfType<FootprintArc>()];
        Assert.Equal(3, arcs.Count);
        Assert.Single(arcs, a => a.Centre == new Vec2(0, -1.5) && Math.Abs(a.SweepAngle - 180) < 1e-4);
        Assert.True(HasLine(silk, new Vec2(3, 0), new Vec2(2, 1)));
        Assert.InRange(Nearest(r), Clear - 1e-6, 10);
    }

    [Theory]
    [InlineData("""{ }""", "package.innerOutlines[0]")]
    [InlineData("""{ "width": 1, "height": 1, "diameter": 1 }""", "package.innerOutlines[0]")]
    [InlineData("""{ "width": 1 }""", "package.innerOutlines[0]")]
    [InlineData("""{ "width": 2, "height": 1, "cornerRadius": 0.6 }""", "package.innerOutlines[0].cornerRadius")]
    [InlineData("""{ "diameter": 1, "cornerRadius": 0.2 }""", "package.innerOutlines[0].cornerRadius")]
    [InlineData("""{ "diameter": 0 }""", "package.innerOutlines[0].diameter")]
    [InlineData("""{ "points": [[0, 0], [1, 1]] }""", "package.innerOutlines[0].points")]
    [InlineData("""{ "points": [[0, 0], [2, 2], [2, 0], [0, 2]] }""", "package.innerOutlines[0].points")]
    [InlineData("""{ "x": 1e9, "diameter": 1 }""", "package.innerOutlines[0]")]
    public void A_shape_that_is_not_one_is_refused(string shape, string path)
    {
        PackageDefinition p = Switch(6, 6, System.Text.Json.JsonSerializer.Deserialize<InnerOutlineDefinition>(shape, System.Text.Json.JsonSerializerOptions.Web)!);
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("custom")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task The_shapes_are_written_in_every_land_pattern_and_read_back()
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Acme", ["partNumber"] = "SW1" },
            ["orientation"] = new JsonObject { ["rotation"] = 90 },
            ["package"] = new JsonObject
            {
                ["family"] = "custom", ["name"] = "SW1",
                ["dims"] = new JsonObject { ["D"] = 6, ["E"] = 6, ["A"] = 4, ["b"] = 0.76 },
                ["params"] = new JsonObject { ["polarised"] = false },
                ["silkscreenClipping"] = "shape",
                ["innerOutlines"] = new JsonArray(new JsonObject { ["y"] = 0.5, ["diameter"] = 3.5 }),
            },
            ["landPatterns"] = new JsonObject
            {
                ["manufacturer"] = new JsonObject
                {
                    ["pads"] = new JsonArray([.. new[] { (3.25, -2.25), (-3.25, -2.25), (3.25, 2.25), (-3.25, 2.25) }.Select((p, i) => (JsonNode)new JsonObject
                    {
                        ["number"] = $"{i + 1}", ["x"] = p.Item1, ["y"] = p.Item2, ["width"] = 1.6, ["height"] = 1.6, ["shape"] = "circle", ["drill"] = 1.0,
                    })]),
                },
            },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.Equal(4, library.Components.Count);
        Assert.All(library.Components.Cast<PcbComponent>(), c =>
        {
            PcbArc button = Assert.Single(c.Arcs.Cast<PcbArc>(), a => a.Layer == 33);
            Assert.Equal((-0.5, 0.0, 1.75), (Math.Round(button.Center.X.ToMm(), 3), Math.Round(button.Center.Y.ToMm(), 3), Math.Round(button.Radius.ToMm(), 3)));
        });
    }
}
