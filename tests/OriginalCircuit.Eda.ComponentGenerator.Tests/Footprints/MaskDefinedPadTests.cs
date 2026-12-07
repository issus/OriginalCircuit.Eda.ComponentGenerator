using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>Solder-mask-defined pads and thermal vias in a manufacturer land pattern (TI's PowerPAD thermal land).</summary>
public class MaskDefinedPadTests
{
    private static readonly FootprintStyle Style = new();

    /// <summary>TI's legacy DDA land: 4.89 × 2.94 copper under a 3.0 × 2.13 opening, six Ø0.3 vias (drawn as in IPC zero orientation, rows vertical).</summary>
    private static ManufacturerLandPattern Legacy() => new()
    {
        PadLength = 1.55, PadWidth = 0.6, RowSpacing = 5.4,
        Pads = [new ManufacturerPad { Number = "9", Width = 2.94, Height = 4.89, ExposedPad = true, MaskWidth = 2.13, MaskHeight = 3.0 }],
        Vias = [.. new[] { -1.0, 0.0, 1.0 }.SelectMany(y => new[] { -0.6, 0.6 }.Select(x => new ViaDefinition { X = x, Y = y, Drill = 0.3 }))],
    };

    private static PackageGeometry Dda() => PackageFamilyTests.Describe(PackageFamilyTests.Package("soic", SmallOutlineExposedPadTests.Dda0008J(), """{ "pinsPerSide": 4 }"""));

    [Fact]
    public void The_copper_is_the_drawn_size_and_the_mask_opening_and_paste_are_drawn_apart()
    {
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Dda(), Legacy(), Style, issues);
        Assert.False(issues.HasErrors, string.Join("\n", issues.All));

        Pad pad = Assert.Single(lands.Pads, p => p.Designator == "9" && p.Drill is null);
        Assert.Equal(2.94, pad.Width, 6);
        Assert.Equal(4.89, pad.Height, 6);
        Assert.False(pad.PasteEnabled);
        Assert.True(pad.SolderMaskExpansion <= -4.89 / 2, "the pad's own mask opening is closed");

        FootprintPolygon mask = Assert.IsType<FootprintPolygon>(Assert.Single(lands.Openings, g => g.Layer == FootprintLayer.TopSolderMask));
        Assert.Equal(Rect2.Centred(Vec2.Zero, 2.13, 3.0), Rect2.Bounding(mask.Points));
        FootprintPolygon paste = Assert.IsType<FootprintPolygon>(Assert.Single(lands.Openings, g => g.Layer == FootprintLayer.TopPaste));
        Assert.Equal(Rect2.Centred(Vec2.Zero, 2.13, 3.0), Rect2.Bounding(paste.Points));
    }

    [Fact]
    public void Each_via_is_a_plated_hole_numbered_as_its_exposed_pad()
    {
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Dda(), Legacy(), Style, issues);
        Pad[] vias = [.. lands.Pads.Where(p => p.Drill is not null)];
        Assert.Equal(6, vias.Length);
        Assert.All(vias, v =>
        {
            Assert.Equal("9", v.Designator);
            Assert.Equal(0.3, v.Drill!.Diameter, 6);
            Assert.Equal(0.6, v.Width, 6);
            Assert.Equal(Model.PadShape.Circle, v.Shape);
            Assert.False(v.PasteEnabled);
        });
    }

    [Fact]
    public void A_via_outside_every_exposed_pad_needs_a_number()
    {
        ManufacturerLandPattern mfr = Legacy();
        mfr.Vias = [new ViaDefinition { X = 3.0, Y = 0, Drill = 0.3 }];
        var issues = new IssueList();
        LandPatterns.FromManufacturer(Dda(), mfr, Style, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.vias[0]");
    }

    [Theory]
    [InlineData(2.13, null, "landPatterns.manufacturer.pads[0].maskHeight")]
    [InlineData(3.5, 3.0, "landPatterns.manufacturer.pads[0].maskWidth")]
    public void A_mask_opening_needs_both_sizes_within_the_pad(double width, double? height, string path)
    {
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "TI", PartNumber = "X" },
            Package = new PackageDefinition { Family = "soic" },
            LandPatterns = new LandPatternsDefinition { Manufacturer = Legacy() },
        };
        definition.LandPatterns.Manufacturer.Pads![0].MaskWidth = width;
        definition.LandPatterns.Manufacturer.Pads[0].MaskHeight = height;
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task The_opening_is_written_to_the_top_solder_layer_and_reads_back()
    {
        var dims = new JsonObject();
        foreach ((string k, Dimension v) in SmallOutlineExposedPadTests.Dda0008J())
        {
            dims[k] = v.GivenMin is null && v.GivenMax is null ? v.Nominal : new JsonObject { ["min"] = v.Min, ["max"] = v.Max };
        }

        JsonNode legacy = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(Legacy(), DefinitionJson.Options))!;
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "TPS54331DDAR" },
            ["package"] = new JsonObject { ["family"] = "soic", ["name"] = "HSOIC-8", ["code"] = "DDA", ["dims"] = dims, ["params"] = new JsonObject { ["pinsPerSide"] = 4 } },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = legacy },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent footprint = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("DDA", StringComparison.Ordinal));
        PcbRegion opening = Assert.Single(footprint.Regions.Cast<PcbRegion>(), r => r.Layer == PcbLibWriter.TopSolder);
        Assert.Equal(2.13, Math.Round((opening.Outline.Max(p => p.X) - opening.Outline.Min(p => p.X)).ToMm(), 4));
        Assert.Equal(3.0, Math.Round((opening.Outline.Max(p => p.Y) - opening.Outline.Min(p => p.Y)).ToMm(), 4));
        Assert.Equal(7, footprint.Pads.Count(p => p.Designator == "9"));
    }
}
