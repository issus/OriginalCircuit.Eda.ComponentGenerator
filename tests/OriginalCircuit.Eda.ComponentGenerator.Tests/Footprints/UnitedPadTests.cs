using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// One land, one pad (request 20261215-0100): an exposed pad and its tabs are one polygon pad, as
/// on TI's routable lead frame VQFN-FCRLF-15 (VBE0015A-C01), whose SRC and DRN pads have side and
/// end fingers and whose corner leads 1 and 11 are L-shaped.
/// </summary>
public class UnitedPadTests
{
    private static async Task<List<PcbComponent>> FootprintsAsync(StyleProfile? profile = null)
    {
        string json = await File.ReadAllTextAsync(Path.Combine(TestPaths.Examples, "ti-vqfn-fcrlf-15-vbe.json"));
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return [.. library.Components.Cast<PcbComponent>()];
    }

    [Fact]
    public async Task Fingered_pads_and_l_leads_are_one_pad_each()
    {
        List<PcbComponent> footprints = await FootprintsAsync();
        Assert.Equal(3, footprints.Count);
        foreach (PcbComponent fp in footprints)
        {
            var pads = fp.Pads.Cast<PcbPad>().ToList();
            Assert.All(pads.GroupBy(p => p.Designator), g => Assert.Single(g));
            Assert.Equal(15, pads.Count);

            // Pin 1: the arm along the top and the leg up to the edge, six corners.
            PcbRegion l = Assert.Single(fp.GetCustomPadShapes(pads.Single(p => p.Designator == "1")));
            Assert.Equal(6, l.Outline.Count);

            // SRC: the pad with 7 side and 3 end fingers, 4 + 4 × 10 corners.
            PcbRegion src = Assert.Single(fp.GetCustomPadShapes(pads.Single(p => p.Designator == "6")));
            Assert.Equal(44, src.Outline.Count);
        }
    }

    [Fact]
    public async Task Without_one_pad_per_land_each_finger_keeps_its_pad()
    {
        var profile = new StyleProfile();
        profile.Footprint.OnePadPerLand = false;
        foreach (PcbComponent fp in await FootprintsAsync(profile))
        {
            Assert.Equal(11, fp.Pads.Cast<PcbPad>().Count(p => p.Designator == "6"));
        }
    }

    /// <summary>
    /// An SO-8 sized dfn whose drain pad joins leads 5 to 8 (Infineon PG-TDSON-8 fused leads;
    /// library parts 1803 to 1805, request 20261215-0200), IPC lands only.
    /// </summary>
    private static string FusedDrain()
    {
        static JsonObject Range(double min, double max) => new() { ["min"] = min, ["max"] = max };
        static JsonObject T(string n, string side, double offset, double l) => new()
        {
            ["number"] = n, ["side"] = side, ["offset"] = offset, ["width"] = Range(0.26, 0.54), ["length"] = Range(l - 0.1, l + 0.1),
        };
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["package"] = new JsonObject
            {
                ["family"] = "dfn",
                ["name"] = "TDSON-8",
                ["pinout"] = new JsonObject { ["5"] = "D", ["6"] = "D", ["7"] = "D", ["8"] = "D", ["9"] = "D" },
                ["dims"] = new JsonObject { ["D"] = Range(4.8, 5.35), ["E"] = Range(5.7, 6.1), ["A"] = Range(0.9, 1.2), ["A1"] = Range(0, 0.05) },
                ["terminals"] = new JsonArray(
                    T("1", "left", 1.905, 0.8), T("2", "left", 0.635, 0.8), T("3", "left", -0.635, 0.8), T("4", "left", -1.905, 0.8),
                    T("5", "right", -1.905, 0.6), T("6", "right", -0.635, 0.6), T("7", "right", 0.635, 0.6), T("8", "right", 1.905, 0.6)),
                ["exposedPads"] = new JsonArray(new JsonObject
                {
                    ["number"] = "9", ["width"] = Range(3.4, 3.76), ["height"] = Range(3.7, 4.4), ["x"] = 0.575, ["joins"] = new JsonArray("5", "6", "7", "8"),
                }),
            },
        }.ToJsonString();
    }

    [Fact]
    public async Task An_ipc_drain_pad_and_its_joined_leads_are_one_pad()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(FusedDrain());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        Assert.Equal(3, library.Components.Count);
        foreach (PcbComponent fp in library.Components.Cast<PcbComponent>())
        {
            var pads = fp.Pads.Cast<PcbPad>().ToList();
            Assert.Equal(["1", "2", "3", "4", "D"], pads.Select(p => p.Designator).Order(StringComparer.Ordinal));

            // The drain pad and its four leads: 4 corners and 4 per lead.
            PcbRegion drain = Assert.Single(fp.GetCustomPadShapes(pads.Single(p => p.Designator == "D")));
            Assert.Equal(20, drain.Outline.Count);
        }
    }

    [Fact]
    public async Task Without_one_pad_per_land_the_joined_leads_keep_their_pads()
    {
        var profile = new StyleProfile();
        profile.Footprint.OnePadPerLand = false;
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(FusedDrain());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.All(library.Components.Cast<PcbComponent>(), fp => Assert.Equal(5, fp.Pads.Cast<PcbPad>().Count(p => p.Designator == "D")));
    }
}
