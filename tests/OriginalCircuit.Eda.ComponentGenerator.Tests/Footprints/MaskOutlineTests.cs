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

/// <summary>
/// A solder-mask-defined land whose opening has its own shape (EPC's PQFN lands: a comb-shaped
/// opening over a plain copper bar; request 20261214-1010), given as the pad's maskOutline.
/// </summary>
public class MaskOutlineTests
{
    private static readonly FootprintStyle Style = new();

    /// <summary>A comb inside the 2.94 × 4.89 copper: a 2.4 × 0.5 bar along the bottom and three 0.4-wide fingers up from it.</summary>
    private static readonly double[][] Comb =
    [
        [-1.2, -2.0], [1.2, -2.0], [1.2, 2.0], [0.8, 2.0], [0.8, -1.5], [0.2, -1.5],
        [0.2, 2.0], [-0.2, 2.0], [-0.2, -1.5], [-0.8, -1.5], [-0.8, 2.0], [-1.2, 2.0],
    ];

    private static ManufacturerLandPattern Pattern(Action<ManufacturerPad>? change = null)
    {
        var pad = new ManufacturerPad { Number = "9", Width = 2.94, Height = 4.89, ExposedPad = true, MaskOutline = [.. Comb] };
        change?.Invoke(pad);
        return new ManufacturerLandPattern { PadLength = 1.55, PadWidth = 0.6, RowSpacing = 5.4, Pads = [pad] };
    }

    private static PackageGeometry Dda() => PackageFamilyTests.Describe(PackageFamilyTests.Package("soic", SmallOutlineExposedPadTests.Dda0008J(), """{ "pinsPerSide": 4 }"""));

    [Fact]
    public void The_copper_is_closed_and_the_comb_is_drawn_as_the_mask_opening_and_the_paste()
    {
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Dda(), Pattern(), Style, issues);
        Assert.False(issues.HasErrors, string.Join("\n", issues.All));

        Pad pad = Assert.Single(lands.Pads, p => p.Designator == "9");
        Assert.Equal(2.94, pad.Width, 6);
        Assert.Equal(4.89, pad.Height, 6);
        Assert.False(pad.PasteEnabled);
        Assert.True(pad.SolderMaskExpansion <= -4.89 / 2, "the pad's own mask opening is closed");

        foreach (FootprintLayer layer in new[] { FootprintLayer.TopSolderMask, FootprintLayer.TopPaste })
        {
            FootprintPolygon opening = Assert.IsType<FootprintPolygon>(Assert.Single(lands.Openings, g => g.Layer == layer));
            Assert.Equal(12, opening.Points.Count);
            Assert.Equal(5.4, Math.Abs(Polygon2.SignedArea(opening.Points)), 6);
            Assert.Equal(Rect2.Centred(Vec2.Zero, 2.4, 4.0), Rect2.Bounding(opening.Points));
        }
    }

    [Fact]
    public void Without_paste_only_the_mask_opening_is_drawn()
    {
        var issues = new IssueList();
        LandPattern lands = LandPatterns.FromManufacturer(Dda(), Pattern(p => p.Paste = false), Style, issues);
        Assert.Single(lands.Openings, g => g.Layer == FootprintLayer.TopSolderMask);
        Assert.DoesNotContain(lands.Openings, g => g.Layer == FootprintLayer.TopPaste);
    }

    public static TheoryData<string, string> Bad => new()
    {
        { "outside", "landPatterns.manufacturer.pads[0].maskOutline" },
        { "crossed", "landPatterns.manufacturer.pads[0].maskOutline" },
        { "two", "landPatterns.manufacturer.pads[0].maskOutline" },
        { "maskWidth", "landPatterns.manufacturer.pads[0].maskWidth" },
        { "maskExpansion", "landPatterns.manufacturer.pads[0].maskExpansion" },
        { "pasteExpansion", "landPatterns.manufacturer.pads[0].pasteExpansion" },
    };

    [Theory]
    [MemberData(nameof(Bad))]
    public void A_bad_mask_outline_is_an_error_at_its_path(string fault, string path)
    {
        ManufacturerLandPattern mfr = Pattern(p =>
        {
            switch (fault)
            {
                case "outside": p.MaskOutline = [[-1.6, -1.0], [1.0, -1.0], [1.0, 1.0]]; break;
                case "crossed": p.MaskOutline = [[-1.0, -1.0], [1.0, 1.0], [1.0, -1.0], [-1.0, 1.0]]; break;
                case "two": p.MaskOutline = [[-1.0, -1.0], [1.0, 1.0]]; break;
                case "maskWidth": p.MaskWidth = 2.0; p.MaskHeight = 3.0; break;
                case "maskExpansion": p.MaskExpansion = 0.05; break;
                case "pasteExpansion": p.PasteExpansion = -0.05; break;
            }
        });
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "EPC", PartNumber = "X" },
            Package = new PackageDefinition { Family = "soic" },
            LandPatterns = new LandPatternsDefinition { Manufacturer = mfr },
        };
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task The_comb_is_written_to_the_top_solder_and_paste_layers_and_reads_back()
    {
        var dims = new JsonObject();
        foreach ((string k, Dimension v) in SmallOutlineExposedPadTests.Dda0008J())
        {
            dims[k] = v.GivenMin is null && v.GivenMax is null ? v.Nominal : new JsonObject { ["min"] = v.Min, ["max"] = v.Max };
        }

        JsonNode pattern = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(Pattern(), DefinitionJson.Options))!;
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib"),
            ["part"] = new JsonObject { ["manufacturer"] = "Texas Instruments", ["partNumber"] = "X" },
            ["package"] = new JsonObject { ["family"] = "soic", ["name"] = "HSOIC-8", ["code"] = "DDA", ["dims"] = dims, ["params"] = new JsonObject { ["pinsPerSide"] = 4 } },
            ["landPatterns"] = new JsonObject { ["manufacturer"] = pattern },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent footprint = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("DDA", StringComparison.Ordinal));
        PcbRegion mask = Assert.Single(footprint.Regions.Cast<PcbRegion>(), r => r.Layer == PcbLibWriter.TopSolder);
        Assert.Equal(12, mask.Outline.Count);
        Assert.Equal(2.4, Math.Round((mask.Outline.Max(p => p.X) - mask.Outline.Min(p => p.X)).ToMm(), 4));
        Assert.Equal(4.0, Math.Round((mask.Outline.Max(p => p.Y) - mask.Outline.Min(p => p.Y)).ToMm(), 4));
        Assert.Single(footprint.Regions.Cast<PcbRegion>(), r => r.Layer == PcbLibWriter.TopPaste);
    }
}
