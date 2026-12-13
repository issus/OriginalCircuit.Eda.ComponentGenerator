using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using PadShape = OriginalCircuit.Eda.ComponentGenerator.Model.PadShape;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>Octagonal lands, as EPC draws some bump lands (230 µm octagons, library part 1473; request 20261214-1000).</summary>
public class OctagonPadTests
{
    [Fact]
    public void A_square_octagon_is_regular()
    {
        Pad pad = LandPatterns.Octagonal(new Pad("A1", new Vec2(0.5, 0.5), 0.23, 0.23, PadShape.Circle));
        Assert.Equal(PadShape.Polygon, pad.Shape);
        Assert.Equal(8, pad.Outline!.Count);
        Rect2 extent = Rect2.Bounding(pad.Outline!);
        Assert.Equal(0.23, extent.Width, 4);
        Assert.Equal(0.23, extent.Height, 4);
        Assert.True(Polygon2.SignedArea(pad.Outline!) > 0, "anticlockwise");

        // Eight sides of one length: a flat across 0.23 has sides 0.23 / (1 + √2).
        double side = 0.23 / (1 + Math.Sqrt(2));
        for (int k = 0; k < 8; k++)
        {
            Assert.Equal(side, (pad.Outline![(k + 1) % 8] - pad.Outline[k]).Length, 3);
        }
    }

    [Fact]
    public void A_ball_grid_takes_octagonal_uniform_lands()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64("""{ "rows": 3, "columns": 3, "kind": "wafer-level" }""", ball: 0.25, pitch: 0.45, size: 1.5);
        var issues = new IssueList();
        PackageGeometry g = new BgaFamily().Describe(p, issues)!;
        LandPattern lands = LandPatterns.FromManufacturer(g, new ManufacturerLandPattern { PadWidth = 0.23, Shape = PadShapeName.Octagon }, new FootprintStyle(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(9, lands.Pads.Count);
        Assert.All(lands.Pads, pad =>
        {
            Assert.Equal(PadShape.Polygon, pad.Shape);
            Assert.Equal(8, pad.Outline!.Count);
            Assert.Equal(0.23, Rect2.Bounding(pad.Outline!).Width, 4);
        });
    }

    [Fact]
    public async Task Octagonal_lands_write_and_read_back()
    {
        var definition = JsonNode.Parse("""
        {
          "schemaVersion": "1.0",
          "outputs": ["pcblib"],
          "orientation": { "pin1": "top-left" },
          "part": { "manufacturer": "Test", "partNumber": "OCT" },
          "package": {
            "family": "bga", "name": "WLCSP-4",
            "dims": { "D": 0.9, "E": 0.9, "A": { "max": 0.5 }, "b": { "min": 0.22, "nom": 0.25, "max": 0.28 }, "e": 0.45 },
            "params": { "rows": 2, "columns": 2, "kind": "wafer-level" }
          },
          "landPatterns": { "manufacturer": { "padWidth": 0.23, "shape": "octagon" } }
        }
        """)!;
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent manufacturer = library.Components.Cast<PcbComponent>().Single(c => !c.Name.EndsWith('L') && !c.Name.EndsWith('N') && !c.Name.EndsWith('M'));
        Assert.Equal(4, manufacturer.Pads.Count);
        Assert.Equal(4, manufacturer.Regions.Cast<PcbRegion>().Count(r => r.Outline.Count == 8));
    }
}
