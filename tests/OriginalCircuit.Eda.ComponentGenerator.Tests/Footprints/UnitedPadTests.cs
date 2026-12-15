using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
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
}
