using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Eda.Primitives;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Surface pads on the bottom of the board (request 20261224-0509): Cinch 142-0701-851, an edge-mount
/// SMA jack for a 0.062 in board, whose board pattern (End Launch Connectors, B .090, C .250, D .440,
/// E .200 in) has a signal land on the top and a ground land each side of it on both faces.
/// </summary>
public class BottomPadTests
{
    private const double LandWidth = 2.413, SignalWidth = 2.286, LandLength = 5.08, GroundX = 4.3815, LandY = -2.54;

    private static JsonObject Pad(string number, double x, double width, bool bottom = false)
    {
        var pad = new JsonObject { ["number"] = number, ["x"] = x, ["y"] = LandY, ["width"] = width, ["height"] = LandLength, ["shape"] = "rect" };
        if (bottom)
        {
            pad["side"] = "bottom";
        }

        return pad;
    }

    /// <summary>The jack: a body wholly beside the board but for its legs, with the board's edge at y = 0.</summary>
    private static JsonObject Jack(Action<JsonArray>? change = null)
    {
        JsonArray pads = [Pad("1", 0, SignalWidth), Pad("2", -GroundX, LandWidth), Pad("2", GroundX, LandWidth), Pad("2", -GroundX, LandWidth, true), Pad("2", GroundX, LandWidth, true)];
        change?.Invoke(pads);
        return new JsonObject
        {
            ["part"] = new JsonObject { ["manufacturer"] = "Cinch", ["partNumber"] = "142-0701-851" },
            ["outputs"] = new JsonArray("pcblib"),
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
            ["package"] = new JsonObject
            {
                ["family"] = "custom", ["name"] = "142-0701-851",
                ["dims"] = new JsonObject { ["D"] = 9.525, ["E"] = 9.525, ["A"] = 5 },
                ["params"] = new JsonObject { ["polarised"] = false },
            },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = new JsonObject { ["pads"] = pads } },
        };
    }

    private static async Task<(GenerationResult Result, PcbComponent Footprint)> GenerateAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, (PcbComponent)Assert.Single(library.Components));
    }

    private static string Report(GenerationResult result) => Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);

    private static (string Number, int Layer, double X, double Y, double W, double H)[] Lands(PcbComponent fp) =>
        [.. fp.Pads.Cast<PcbPad>().Select(p => (p.Designator!, p.Layer, Math.Round(p.Location.X.ToMm(), 4), Math.Round(p.Location.Y.ToMm(), 4), Math.Round(p.SizeTop.X.ToMm(), 4), Math.Round(p.SizeTop.Y.ToMm(), 4)))];

    [Fact]
    public async Task The_ground_lands_are_on_both_sides_and_the_signal_land_on_the_top()
    {
        (GenerationResult result, PcbComponent fp) = await GenerateAsync(Jack());
        Assert.Equal(
            [
                ("1", 1, 0, LandY, SignalWidth, LandLength),
                ("2", 1, -GroundX, LandY, LandWidth, LandLength), ("2", 1, GroundX, LandY, LandWidth, LandLength),
                ("2", 32, -GroundX, LandY, LandWidth, LandLength), ("2", 32, GroundX, LandY, LandWidth, LandLength),
            ],
            Lands(fp));

        // Mask and paste by the rule, as on the top pads: Altium opens them on the pad's own side.
        Assert.All(fp.Pads.Cast<PcbPad>(), p => Assert.Equal((fp.Pads.Cast<PcbPad>().First().SolderMaskExpansionMode, fp.Pads.Cast<PcbPad>().First().PasteMaskExpansionMode, Coord.Zero), (p.SolderMaskExpansionMode, p.PasteMaskExpansionMode, p.HoleSize)));
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info || i.Message.Contains("apart", StringComparison.Ordinal));
        Assert.Contains("bottom pads: 2 (x2), on the bottom of the board", Report(result), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Mask_and_paste_can_be_changed_or_switched_off_on_a_bottom_pad()
    {
        (_, PcbComponent fp) = await GenerateAsync(Jack(pads =>
        {
            pads[3]!["paste"] = false;
            pads[4]!["maskExpansion"] = 0.05;
            pads[4]!["pasteExpansion"] = -0.1;
        }));
        PcbPad[] bottom = [.. fp.Pads.Cast<PcbPad>().Where(p => p.Layer == 32)];
        Assert.Equal(2, bottom[0].PasteMaskExpansionMode);
        Assert.True(bottom[0].PasteMaskExpansion.ToMm() < (-LandLength / 2) + 1e-3, "the opening shrinks to nothing");
        Assert.Equal((2, 0.05), (bottom[1].SolderMaskExpansionMode, Math.Round(bottom[1].SolderMaskExpansion.ToMm(), 4)));
        Assert.Equal((2, -0.1), (bottom[1].PasteMaskExpansionMode, Math.Round(bottom[1].PasteMaskExpansion.ToMm(), 4)));
    }

    [Fact]
    public async Task Openings_drawn_apart_from_the_pad_are_on_its_side()
    {
        (_, PcbComponent fp) = await GenerateAsync(Jack(pads =>
        {
            (pads[3]!["maskWidth"], pads[3]!["maskHeight"]) = (2.0, 4.0);
            pads[4]!["maskOutline"] = new JsonArray(new JsonArray(-1, -2), new JsonArray(1, -2), new JsonArray(0, 2));
            (pads[1]!["maskWidth"], pads[1]!["maskHeight"]) = (2.0, 4.0);
        }));
        int On(int layer) => fp.Regions.Cast<PcbRegion>().Count(r => r.Layer == layer);
        Assert.Equal((1, 1, 2, 2), (On(37), On(35), On(38), On(36)));
    }

    [Fact]
    public async Task A_polygon_bottom_pad_has_its_copper_on_the_bottom()
    {
        (_, PcbComponent fp) = await GenerateAsync(Jack(pads => pads[3] = new JsonObject
        {
            ["number"] = "2", ["x"] = -GroundX, ["y"] = LandY, ["shape"] = "polygon", ["side"] = "bottom",
            ["outline"] = new JsonArray(new JsonArray(-1, -2), new JsonArray(1, -2), new JsonArray(1, 1), new JsonArray(-1, 2)),
        }));
        PcbPad pad = fp.Pads.Cast<PcbPad>().Single(p => p.Layer == 32 && p.Location.X < Coord.Zero);
        PcbRegion shape = Assert.Single(fp.GetCustomPadShapes(pad));
        Assert.Equal((32, 4), (shape.Layer, shape.Outline.Count));
    }

    /// <summary>The top graphics are as without the bottom pads; the courtyard reaches round them.</summary>
    [Fact]
    public void Bottom_pads_leave_the_silkscreen_alone_and_widen_the_courtyard()
    {
        // Across the outline, where a top pad would break it.
        var under = new ManufacturerPad { Number = "2", X = 0, Y = -5, Width = 3, Height = 4, Side = PadSide.Bottom };
        var top = new ManufacturerPad { Number = "1", X = 0, Y = 0, Width = 1, Height = 1 };
        Footprint Draw(params ManufacturerPad[] pads)
        {
            PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = 8, ["E"] = 10, ["A"] = 3 });
            var issues = new IssueList();
            PackageGeometry g = PackageFamilies.Find("custom")!.Describe(p, issues)!;
            return Assert.Single(FootprintGenerator.Generate(g, "X", new ManufacturerLandPattern { Pads = [.. pads] }, Rotation.None, new StyleProfile(), issues)).Footprint;
        }

        // By what they draw: a polygon compares its list of points by reference.
        static List<string> On(Footprint f, FootprintLayer layer) =>
            [.. f.Graphics.Where(g => g.Layer == layer).Select(g => g is FootprintPolygon p ? string.Join(" ", p.Points) : g.ToString()!)];
        static double Lowest(Footprint f) => f.Graphics.Where(g => g.Layer == FootprintLayer.TopCourtyard).Min(g => ((FootprintLine)g).Start.Y);
        Footprint without = Draw(top), with = Draw(top, under);
        Assert.Equal(On(without, FootprintLayer.TopSilkscreen), On(with, FootprintLayer.TopSilkscreen));
        Assert.Equal(On(without, FootprintLayer.TopAssembly), On(with, FootprintLayer.TopAssembly));

        double excess = new StyleProfile().Footprint.ManufacturerCourtyard;
        Assert.Equal(-7 - excess, Lowest(with), 6);
        Assert.Equal(-4 - excess, Lowest(without), 6);

        // The same pad on the top does break the outline.
        under.Side = PadSide.Top;
        Assert.NotEqual(On(without, FootprintLayer.TopSilkscreen), On(Draw(top, under), FootprintLayer.TopSilkscreen));
    }

    [Fact]
    public async Task Pads_of_different_numbers_may_face_each_other_across_the_board_but_not_on_one_side()
    {
        (GenerationResult across, _) = await GenerateAsync(Jack(pads => pads.Add(Pad("3", 0, SignalWidth, true))));
        Assert.DoesNotContain(across.Issues, i => i.Message.Contains("overlap", StringComparison.Ordinal) || i.Message.Contains("apart", StringComparison.Ordinal));

        (GenerationResult beside, _) = await GenerateAsync(Jack(pads => pads.Add(Pad("3", GroundX - 1, SignalWidth, true))));
        Assert.Contains(beside.Issues, i => i.Message.Contains("overlap", StringComparison.Ordinal) && i.Message.Contains("2 and 3", StringComparison.Ordinal));

        // A drilled pad is on both sides.
        (GenerationResult drilled, _) = await GenerateAsync(Jack(pads => pads.Add(new JsonObject { ["number"] = "3", ["x"] = GroundX, ["y"] = LandY, ["width"] = 1, ["height"] = 1, ["drill"] = 0.5 })));
        Assert.Contains(drilled.Issues, i => i.Message.Contains("overlap", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Touching_pads_of_one_number_are_joined_on_each_side_apart()
    {
        // A tab on the outer edge of each left ground land: two pieces a side, one eight-cornered pad a side.
        (_, PcbComponent fp) = await GenerateAsync(Jack(pads =>
        {
            pads.Add(new JsonObject { ["number"] = "2", ["x"] = -6, ["y"] = -1, ["width"] = 0.824, ["height"] = 1, ["shape"] = "rect" });
            pads.Add(new JsonObject { ["number"] = "2", ["x"] = -6, ["y"] = -1, ["width"] = 0.824, ["height"] = 1, ["shape"] = "rect", ["side"] = "bottom" });
        }));
        PcbPad[] joined = [.. fp.Pads.Cast<PcbPad>().Where(p => fp.GetCustomPadShapes(p).Count > 0)];
        Assert.Equal([1, 32], joined.Select(p => p.Layer).Order());
        Assert.All(joined, p => Assert.Equal((p.Layer, 8), (fp.GetCustomPadShapes(p)[0].Layer, fp.GetCustomPadShapes(p)[0].Outline.Count)));
        Assert.Equal(5, fp.Pads.Count);
    }

    /// <summary>A bottom pad is added to a uniform pattern's pad of its number, in place of replacing it.</summary>
    [Fact]
    public void A_bottom_pad_is_added_to_a_uniform_pattern()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("soic")!.Describe(PackageFamilyTests.So14(), issues)!;
        var mfr = new ManufacturerLandPattern { PadLength = 1.5, PadWidth = 0.6, RowSpacing = 5.4, Pads = [new() { Number = "1", X = 0, Y = 0, Width = 1, Height = 1, Side = PadSide.Bottom }] };
        List<Pad> pads = [.. LandPatterns.FromManufacturer(g, mfr, new StyleProfile().Footprint, issues).Pads];
        Assert.Equal(15, pads.Count);
        Assert.Equal([false, true], pads.Where(p => p.Designator == "1").Select(p => p.Bottom).Order());
    }

    /// <summary>Feet on both faces: each side's lands are found from its own feet, and the two sides' are alike.</summary>
    [Fact]
    public void Feet_on_the_bottom_get_the_lands_of_the_same_feet_on_the_top()
    {
        static ManufacturerPad Leg(string number, double x, PadSide? side) => new()
        {
            Number = number, Side = side,
            Foot = new FootDefinition { LeadType = FootLeadType.FlatLug, Toe = 270, At = FootPoint.Toe, X = x, Y = -4.5, Width = 1, Length = 4 },
        };
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(PackageFamilyTests.Package("custom", new() { ["D"] = 9.5, ["E"] = 1, ["A"] = 5 }), new IssueList())!;
        List<Footprint> Levels(params ManufacturerPad[] pads) =>
            [.. FootprintGenerator.Generate(g, "X", new ManufacturerLandPattern { Pads = [.. pads] }, Rotation.None, new StyleProfile(), new IssueList()).Select(r => r.Footprint)];

        List<Footprint> top = Levels(Leg("1", -4, null), Leg("2", 4, null)), both = Levels(Leg("1", -4, null), Leg("2", 4, null), Leg("1", -4, PadSide.Bottom), Leg("2", 4, PadSide.Bottom), Leg("3", 4.6, PadSide.Bottom));
        Assert.Equal(3, both.Count);
        for (int i = 0; i < 3; i++)
        {
            Assert.Equal(top[i].Pads.Select(p => p.Bounds), both[i].Pads.Where(p => !p.Bottom).Select(p => p.Bounds));
            Assert.Equal(top[i].Pads[0].Bounds, both[i].Pads.Single(p => p.Bottom && p.Designator == "1").Bounds);
            Assert.Equal(3, both[i].Pads.Count(p => p.Bottom));
        }
    }

    [Fact]
    public async Task A_bottom_pad_takes_no_hole_and_some_pad_must_be_on_the_top()
    {
        async Task<IReadOnlyList<Issue>> IssuesAsync(Action<JsonArray> change)
        {
            GenerationResult result = await new ComponentGenerator().GenerateAsync(Jack(change).ToJsonString());
            Assert.False(result.Success);
            return result.Issues;
        }

        Assert.Contains(await IssuesAsync(p => p[3]!["drill"] = 1), i => i.Path == "landPatterns.manufacturer.pads[3].side");
        Assert.Contains(await IssuesAsync(p => p[3]!["side"] = "under"), i => i.Path.Contains("pads[3].side", StringComparison.Ordinal));
        Assert.Contains(await IssuesAsync(p => { foreach (JsonNode? pad in p) { pad!["side"] = "bottom"; } }), i => i.Path == "landPatterns.manufacturer.pads" && i.Message.Contains("Every pad", StringComparison.Ordinal));
    }

    /// <summary>A family that draws between its two pads is refused, not broken, with none or one of them on the top.</summary>
    [Theory]
    [InlineData(PadSide.Bottom)]
    [InlineData(PadSide.Top)]
    public void A_two_ended_part_with_pads_on_the_bottom_draws_without_failing(PadSide first)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("chip-resistor")!.Describe(PackageFamilyTests.Package("chip-resistor", new() { ["L"] = 1.6, ["W"] = 0.8, ["T"] = 0.3, ["H"] = 0.5 }), issues)!;
        Assert.False(issues.HasErrors, string.Join("\n", issues.All));
        var mfr = new ManufacturerLandPattern
        {
            Pads = [new() { Number = "1", X = -0.8, Width = 0.8, Height = 0.9, Side = first }, new() { Number = "2", X = 0.8, Width = 0.8, Height = 0.9, Side = PadSide.Bottom }],
        };
        FootprintGenerator.Generate(g, "X", mfr, Rotation.None, new StyleProfile(), issues);
        Assert.Equal(first == PadSide.Bottom, issues.HasErrors);
    }

    [Fact]
    public async Task The_bottom_side_has_a_picture_of_its_own()
    {
        (GenerationResult result, _) = await GenerateAsync(Jack());
        IReadOnlyList<PreviewImage> images = [.. (await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = false })).Where(i => i.Kind == PreviewKind.Footprint)];
        Assert.Equal([false, true], images.Select(i => i.Bottom));

        // The top copper is red and the bottom blue, as in Altium. The bottom lands lie right under the
        // top ones here, so only the second picture shows them.
        static int Count(PreviewImage image, string colour)
        {
            using var stream = new MemoryStream(image.Content);
            return XDocument.Load(stream).Descendants().Count(e => string.Equals(e.Attribute("fill")?.Value, colour, StringComparison.OrdinalIgnoreCase));
        }

        Assert.True(Count(images[0], "rgb(255,0,0)") > 0 && Count(images[0], "rgb(0,0,255)") > 0, "both sides in the first picture");
        Assert.True(Count(images[1], "rgb(255,0,0)") == 0 && Count(images[1], "rgb(0,0,255)") > 0, "the bottom only in the second");

        // An ordinary footprint has one picture.
        (GenerationResult plain, _) = await GenerateAsync(Jack(p => { p.RemoveAt(4); p.RemoveAt(3); }));
        Assert.Single(await PreviewRenderer.RenderAsync(plain.Files, new PreviewOptions { Model = false }), i => i.Kind == PreviewKind.Footprint);
        Assert.DoesNotContain("bottom pads", Report(plain), StringComparison.Ordinal);
    }
}
