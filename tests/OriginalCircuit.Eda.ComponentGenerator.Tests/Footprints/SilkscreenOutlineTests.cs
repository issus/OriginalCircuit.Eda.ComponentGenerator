using System.Text;
using System.Text.Json.Nodes;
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
/// package.silkscreenOutline and package.silkscreenClearAreas (request 20261224-0650): the body
/// outline, or part of it, left off silkscreen, as Cinch's 142-0711-201 jack needs, whose outline
/// shows only across the channel its drawing keeps clear.
/// </summary>
public class SilkscreenOutlineTests
{
    /// <summary>Half the silkscreen line's width: a line stops this far short of an area's edge.</summary>
    private const double Half = 0.15 / 2;

    private static PackageDefinition Body(double d, double e, Action<PackageDefinition>? change = null, string parameters = "{}")
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = d, ["E"] = e, ["A"] = 2.0 }, parameters);
        change?.Invoke(p);
        return p;
    }

    private static ManufacturerPad Rect(string number, double x, double y, double w, double h) =>
        new() { Number = number, X = x, Y = y, Width = w, Height = h, Shape = PadShapeName.Rect };

    private static List<FootprintGraphic> Generate(PackageDefinition p, params ManufacturerPad[] pads)
    {
        var issues = new IssueList();
        FootprintResult r = FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "X", new ManufacturerLandPattern { Pads = [.. pads] }, Rotation.None, new StyleProfile(), issues)[0];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. r.Footprint.Graphics];
    }

    private static List<FootprintGraphic> On(IEnumerable<FootprintGraphic> graphics, FootprintLayer layer) => [.. graphics.Where(g => g.Layer == layer)];

    /// <summary>The lines as (x, y, x, y), left end (or lower) first, in order.</summary>
    private static List<(double, double, double, double)> Lines(IEnumerable<FootprintGraphic> graphics) =>
        [.. graphics.OfType<FootprintLine>().Select(l => l.Start.X < l.End.X || (l.Start.X == l.End.X && l.Start.Y < l.End.Y) ? (l.Start, l.End) : (l.End, l.Start))
            .Select(l => (Math.Round(l.Item1.X, 4), Math.Round(l.Item1.Y, 4), Math.Round(l.Item2.X, 4), Math.Round(l.Item2.Y, 4))).Order()];

    private static readonly ManufacturerPad[] s_pads = [Rect("1", -1, 0.5, 0.6, 0.4), Rect("2", -1, -0.5, 0.6, 0.4), Rect("3", 1, 0, 0.6, 0.4)];

    [Theory]
    [InlineData(null)]
    [InlineData(SilkscreenClipping.Shape)]
    public void The_outline_can_be_left_off_but_not_the_mark_or_the_assembly_layer(SilkscreenClipping? clipping)
    {
        List<FootprintGraphic> with = Generate(Body(6, 6, p => p.SilkscreenClipping = clipping), s_pads);
        List<FootprintGraphic> without = Generate(Body(6, 6, p => (p.SilkscreenClipping, p.SilkscreenOutline) = (clipping, false)), s_pads);
        Assert.Equal(4, Lines(On(with, FootprintLayer.TopSilkscreen)).Count);
        List<FootprintGraphic> marks = On(without, FootprintLayer.TopSilkscreen);
        Assert.NotEmpty(marks);
        Assert.Empty(Lines(marks));
        Assert.Equal(On(with, FootprintLayer.TopSilkscreen).Count - 4, marks.Count);
        Assert.Equal(Lines(On(with, FootprintLayer.TopAssembly)), Lines(On(without, FootprintLayer.TopAssembly)));

        // Asking for the outline is the default.
        Assert.Equal(Lines(with), Lines(Generate(Body(6, 6, p => (p.SilkscreenClipping, p.SilkscreenOutline) = (clipping, true)), s_pads)));
    }

    /// <summary>A two-pad part, drawn as a two-ended one, keeps its polarity mark.</summary>
    [Fact]
    public void A_two_pad_part_keeps_its_polarity_mark()
    {
        ManufacturerPad[] pads = [Rect("1", -2, 0, 1, 1), Rect("2", 2, 0, 1, 1)];
        List<FootprintGraphic> with = On(Generate(Body(3, 3), pads), FootprintLayer.TopSilkscreen), without = On(Generate(Body(3, 3, p => p.SilkscreenOutline = false), pads), FootprintLayer.TopSilkscreen);
        Assert.True(with.Count > without.Count);
        Assert.NotEmpty(without);
        Assert.DoesNotContain(without, g => g is FootprintLine { Width: <= 0.15 });
        Assert.Equal(with.Where(g => g is not FootprintLine { Width: <= 0.15 }).Select(g => g.Bounds), without.Select(g => g.Bounds));
    }

    /// <summary>The channel between the jack's two ground lands: the outline crosses it at the top and bottom, and nowhere else shows.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(SilkscreenClipping.Shape)]
    public void The_jacks_channel_is_kept_clear(SilkscreenClipping? clipping)
    {
        ManufacturerPad[] pads = [Rect("1", 0, 0, 1.7272, 1.7272), Rect("2", -2.3876, 0, 2.3622, 7.112), Rect("2", 2.3876, 0, 2.3622, 7.112)];
        Assert.Equal(2, On(Generate(Body(6.35, 6.35, p => p.SilkscreenClipping = clipping, """{ "polarised": false }"""), pads), FootprintLayer.TopSilkscreen).Count);
        Assert.Empty(On(Generate(Body(6.35, 6.35, p =>
        {
            p.SilkscreenClipping = clipping;
            p.SilkscreenClearAreas = [new() { Width = 2.413, Height = 7.112 }];
        }, """{ "polarised": false }"""), pads), FootprintLayer.TopSilkscreen));
    }

    /// <summary>Every silkscreen line stops half its width short of an area, whichever way the outline is clipped.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData(SilkscreenClipping.Shape)]
    public void Lines_stop_at_an_areas_edge(SilkscreenClipping? clipping)
    {
        List<FootprintGraphic> graphics = Generate(Body(6, 6, p =>
        {
            p.SilkscreenClipping = clipping;
            p.BoardEdge = new BoardEdgeDefinition { Y = -2 };
            p.InnerOutlines = [new() { X = 1.5, Y = 1.5, Width = 2, Height = 1 }];

            // Over the middle of the top edge; and a triangle across the right end of the board edge and the right side.
            p.SilkscreenClearAreas = [new() { Y = 3, Width = 2, Height = 0.5 }, new() { X = 3, Y = -2, Outline = [[1, -1], [1, 1], [-1, 1], [-1, -1]] }];
        }, """{ "polarised": false }"""), Rect("1", 0, 0, 0.5, 0.5));
        List<(double, double, double, double)> silk = Lines(On(graphics, FootprintLayer.TopSilkscreen));
        Assert.Contains((-3, 3, -1 - Half, 3), silk);
        Assert.Contains((1 + Half, 3, 3, 3), silk);
        Assert.Contains((3, -1 + Half, 3, 3), silk);
        Assert.Contains((-3, -3, 2 - Half, -3), silk);
        Assert.Contains(silk, l => l.Item2 == -2 && l.Item4 == -2 && l.Item3 == Math.Round(2 - Half, 4));
        Assert.DoesNotContain(silk, l => l.Item3 > 2 && l.Item2 < -1);

        // The inner outline is clear of both and whole; the assembly layer has everything.
        Assert.Contains((0.5, 2, 2.5, 2), silk);
        List<(double, double, double, double)> assembly = Lines(On(graphics, FootprintLayer.TopAssembly));
        Assert.Contains((-3, 3, 3, 3), assembly);
        Assert.Contains((3, -3, 3, 3), assembly);
    }

    [Fact]
    public void An_inner_outline_is_cut_too()
    {
        List<FootprintGraphic> graphics = Generate(Body(6, 6, p =>
        {
            p.InnerOutlines = [new() { Y = 1.5, Width = 4, Height = 1 }];
            p.SilkscreenClearAreas = [new() { X = 2, Y = 1.5, Width = 2, Height = 2 }];
        }, """{ "polarised": false }"""), Rect("1", 0, 0, 0.5, 0.5));
        Assert.Contains((-2, 2, 1 - Half, 2), Lines(On(graphics, FootprintLayer.TopSilkscreen)));
        Assert.Contains((-2, 2, 2, 2), Lines(On(graphics, FootprintLayer.TopAssembly)));
    }

    /// <summary>An area over the pin-1 mark leaves it whole: only lines are cut.</summary>
    [Fact]
    public void The_pin_1_mark_stays_in_an_area()
    {
        List<FootprintGraphic> graphics = Generate(Body(6, 6, p => p.SilkscreenClearAreas = [new() { Width = 20, Height = 20 }]), s_pads);
        List<FootprintGraphic> silk = On(graphics, FootprintLayer.TopSilkscreen);
        Assert.NotEmpty(silk);
        Assert.Empty(silk.OfType<FootprintLine>());
    }

    private static JsonObject Definition(string family, string setting, JsonNode? value)
    {
        JsonObject definition = JsonNode.Parse("""
            {
              "part": { "manufacturer": "Cinch", "partNumber": "142-0711-201" }, "outputs": ["pcblib"], "orientation": { "rotation": 0 },
              "package": { "family": "custom", "name": "JACK", "dims": { "D": 6.35, "E": 6.35, "A": 8.8 }, "params": { "polarised": false } },
              "landPatterns": { "manufacturer": { "pads": [ { "number": "1", "x": 0, "y": 0, "width": 1.7, "height": 1.7 }, { "number": "2", "x": -2.4, "y": 0, "width": 2, "height": 7 }, { "number": "3", "x": 2.4, "y": 0, "width": 2, "height": 7 } ] } }
            }
            """)!.AsObject();
        JsonObject package = definition["package"]!.AsObject();
        if (family == "soic")
        {
            package["family"] = "soic";
            package["dims"] = JsonNode.Parse("""{ "D": 4.9, "E": 6, "E1": 3.9, "A": 1.75, "e": 1.27, "b": 0.4, "L": 0.8 }""");
            package["params"] = new JsonObject { ["pins"] = 8 };
        }

        package[setting] = value;
        return definition;
    }

    [Fact]
    public async Task The_report_says_what_is_left_off()
    {
        async Task<string> ReportAsync(string setting, string value)
        {
            GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition("custom", setting, JsonNode.Parse(value)).ToJsonString());
            Assert.True(result.Success, string.Join("\n", result.Issues));
            return Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        }

        Assert.Contains("silkscreen: the body outline is left off (package.silkscreenOutline)", await ReportAsync("silkscreenOutline", "false"), StringComparison.Ordinal);
        Assert.Contains("silkscreen: its lines keep out of 1 area (package.silkscreenClearAreas)", await ReportAsync("silkscreenClearAreas", """[ { "width": 2, "height": 7 } ]"""), StringComparison.Ordinal);
        Assert.DoesNotContain("silkscreen: ", await ReportAsync("silkscreenOutline", "true"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("custom", "silkscreenClearAreas", """[ { "width": 1 } ]""", "package.silkscreenClearAreas[0]")]
    [InlineData("custom", "silkscreenClearAreas", """[ { "width": 1, "height": 1 }, { "outline": [[0, 0], [1, 1], [1, 0], [0, 1]] } ]""", "package.silkscreenClearAreas[1].outline")]
    [InlineData("custom", "silkscreenClearAreas", "[ null ]", "package.silkscreenClearAreas[0]")]
    [InlineData("custom", "silkscreenOutline", "\"no\"", "package.silkscreenOutline")]
    [InlineData("soic", "silkscreenOutline", "false", "package.silkscreenOutline")]
    [InlineData("soic", "silkscreenClearAreas", """[ { "width": 1, "height": 1 } ]""", "package.silkscreenClearAreas")]
    public async Task A_setting_that_cannot_be_used_is_refused_with_its_path(string family, string setting, string value, string path)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition(family, setting, JsonNode.Parse(value)).ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
