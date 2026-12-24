using System.Text;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Paste apertures on the bottom of the board (request 20261224-0601): one position of Samtec IP5
/// (footprint print rev F), whose paste-in-hole pins take paste from both sides, through a stencil of
/// its own on each. Its signal pad also carries a 0.13 mm copper strip, up on the top side and both
/// ways on the bottom (sheet 1, details A and B).
/// </summary>
public class BottomPasteTests
{
    private const double Ground = 1.98 / 2, Ring = 1.04, Drill = 0.79;

    private static JsonObject Pin(string number, double x, double y) =>
        new() { ["number"] = number, ["x"] = x, ["y"] = y, ["width"] = Ring, ["height"] = Ring, ["shape"] = "circle", ["drill"] = Drill };

    /// <summary>A strip from inside the ring (clear of the hole) out to its end, with no paste of its own.</summary>
    private static JsonObject Strip(double end, string side)
    {
        double from = 0.45 * Math.Sign(end);
        return new() { ["number"] = "1", ["x"] = 0, ["y"] = (from + end) / 2, ["width"] = 0.13, ["height"] = Math.Abs(end - from), ["shape"] = "rect", ["paste"] = false, ["side"] = side };
    }

    private static JsonArray Points(params (double X, double Y)[] points) => new([.. points.Select(p => (JsonNode)new JsonArray(p.X, p.Y))]);

    private static JsonObject Position(Action<JsonObject>? change = null)
    {
        JsonObject maker = new()
        {
            ["pads"] = new JsonArray(
                Pin("1", 0, 0), Pin("2", -Ground, Ground), Pin("2", Ground, Ground), Pin("2", -Ground, -Ground), Pin("2", Ground, -Ground),
                Strip(1.11, "top"), Strip(1.115, "bottom"), Strip(-1.115, "bottom")),
            ["pasteApertures"] = new JsonArray(
                // Detail C: the signal pin's opening on the top runs up its strip only.
                new JsonObject { ["outline"] = Points((-0.38, -0.5), (0.38, -0.5), (0.38, 0.52), (0.25, 0.65), (0.25, 1.9), (-0.25, 1.9), (-0.25, 0.65), (-0.38, 0.52)) },
                // Detail E: on the bottom it runs both ways, 3.02 long.
                new JsonObject { ["side"] = "bottom", ["outline"] = Points((-0.255, -1.51), (0.255, -1.51), (0.255, -0.52), (0.52, -0.3), (0.52, 0.3), (0.255, 0.52), (0.255, 1.51), (-0.255, 1.51), (-0.255, 0.52), (-0.52, 0.3), (-0.52, -0.3), (-0.255, -0.52)) },
                new JsonObject { ["side"] = "bottom", ["x"] = Ground, ["y"] = -Ground, ["width"] = 1.04, ["height"] = 1.04 }),
        };
        change?.Invoke(maker);
        return new JsonObject
        {
            ["part"] = new JsonObject { ["manufacturer"] = "Samtec", ["partNumber"] = "IP5-01" },
            ["outputs"] = new JsonArray("pcblib"),
            ["orientation"] = new JsonObject { ["rotation"] = 0 },
            ["package"] = new JsonObject { ["family"] = "custom", ["name"] = "IP5", ["dims"] = new JsonObject { ["D"] = 8.53, ["E"] = 8.53, ["A"] = 8 } },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = maker },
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

    private static List<(double, double, double, double)> On(PcbComponent fp, int layer) =>
        [.. fp.Regions.Cast<PcbRegion>().Where(r => r.Layer == layer).Select(r => Rect2.Bounding(r.Outline.Select(p => new Vec2(p.X.ToMm(), p.Y.ToMm()))))
            .Select(b => (Math.Round(b.Min.X, 3), Math.Round(b.Min.Y, 3), Math.Round(b.Max.X, 3), Math.Round(b.Max.Y, 3)))];

    [Fact]
    public async Task Each_side_has_its_own_stencil()
    {
        (GenerationResult result, PcbComponent fp) = await GenerateAsync(Position());
        Assert.Equal([(-0.38, -0.5, 0.38, 1.9)], On(fp, PcbLibWriter.TopPaste));
        Assert.Equal([(-0.52, -1.51, 0.52, 1.51), (0.47, -1.51, 1.51, -0.47)], On(fp, PcbLibWriter.BottomPaste));
        Assert.Contains("bottom paste: 2 of the 3 paste apertures, on the bottom of the board", Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    /// <summary>The strips are plain surface pads of the pin's number, over its ring: nothing to warn of, and each keeps its side.</summary>
    [Fact]
    public async Task Strips_over_a_drilled_pad_of_their_number_are_taken_without_a_warning()
    {
        (GenerationResult result, PcbComponent fp) = await GenerateAsync(Position());
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);
        PcbPad[] signal = [.. fp.Pads.Cast<PcbPad>().Where(p => p.Designator == "1")];
        Assert.Equal([74, 1, 32, 32], signal.Select(p => p.Layer));
        Assert.Equal([0, 0.78, 0.7825, -0.7825], signal.Select(p => Math.Round(p.Location.Y.ToMm(), 4)));
        Assert.Equal(8, fp.Pads.Count);
    }

    [Fact]
    public async Task A_bottom_aperture_turns_with_the_land_pattern_as_seen_from_the_top()
    {
        (_, PcbComponent fp) = await GenerateAsync(Position(m => m["rotation"] = 90));
        Assert.Equal((0.47, 0.47, 1.51, 1.51), On(fp, PcbLibWriter.BottomPaste)[1]);
    }

    [Fact]
    public async Task The_bottom_picture_shows_the_bottom_stencil_and_the_first_leaves_it_out()
    {
        // Without the strips no pad is on the bottom: the paste alone calls for the second picture.
        (GenerationResult result, _) = await GenerateAsync(Position(m =>
        {
            var pads = (JsonArray)m["pads"]!;
            while (pads.Count > 5)
            {
                pads.RemoveAt(5);
            }
        }));
        IReadOnlyList<PreviewImage> images = await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = false });
        Assert.Equal([false, true], images.Select(i => i.Bottom));

        // The outlines by their corners: 8 on the top, 12 and 4 on the bottom.
        static int[] Corners(PreviewImage image)
        {
            using var stream = new MemoryStream(image.Content);
            return [.. XDocument.Load(stream).Descendants().Where(e => e.Name.LocalName == "polygon")
                .Select(e => ((string)e.Attribute("points")!).Split(' ', StringSplitOptions.RemoveEmptyEntries).Length)];
        }

        Assert.Contains(8, Corners(images[0]));
        Assert.DoesNotContain(12, Corners(images[0]));
        Assert.Contains(12, Corners(images[1]));
        Assert.DoesNotContain(8, Corners(images[1]));
    }

    /// <summary>A stencil given for the bottom leaves an exposed pad on the top its windowpane.</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData(PadSide.Top, false)]
    [InlineData(PadSide.Bottom, true)]
    public void The_profiles_windowpane_gives_way_only_to_a_stencil_on_its_own_side(PadSide? side, bool windowpane)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(PackageFamilyTests.Package("custom", new() { ["D"] = 8, ["E"] = 8, ["A"] = 1 }), issues)!;
        var mfr = new ManufacturerLandPattern
        {
            ExposedPadPaste = ExposedPadPasteMode.Profile,
            Pads = [new() { Number = "1", Width = 6, Height = 6, ExposedPad = true }],
            PasteApertures = [new() { X = 1, Y = 1, Width = 1, Height = 1, Side = side }],
        };
        LandPattern lands = LandPatterns.FromManufacturer(g, mfr, new StyleProfile().Footprint, issues);
        Assert.Equal(windowpane, lands.Openings.Count(o => o.Layer == FootprintLayer.TopPaste) > 1);
        Assert.Equal(side == PadSide.Bottom ? 1 : 0, lands.Openings.Count(o => o.Layer == FootprintLayer.BottomPaste));
    }
}
