using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// A bga's stencil at its own size and pitch (EPC2216, a flip-chip die with six bumps, 3 × 2 at
/// 0.40; request 20261214-1010): 200 µm lands, under 250 µm rounded-square openings (R60) 200 µm
/// apart across the die and 175 along it, so at 0.45 × 0.425 pitch.
/// </summary>
public class BallStencilTests
{
    private static PackageGeometry Epc2216()
    {
        PackageDefinition p = PackageFamilyTests.Package("bga", new()
        {
            ["D"] = new Dimension(1.17, 1.20, 1.23), ["E"] = new Dimension(0.82, 0.85, 0.88), ["A"] = new Dimension(null, 0.86, 0.892),
            ["b"] = new Dimension(0.18, 0.20, 0.22), ["e"] = 0.40,
        }, """{ "rows": 3, "columns": 2, "kind": "wafer-level" }""");
        var issues = new IssueList();
        PackageGeometry? g = new BgaFamily().Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g!;
    }

    private static (Footprint Footprint, IssueList Issues) Manufacturer(PackageGeometry g, BallStencilDefinition stencil)
    {
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadWidth = 0.20, MaskExpansion = 0, BallStencil = stencil };
        Footprint f = FootprintGenerator.Generate(g, "X", mfr, Rotation.None, new StyleProfile(), issues)
            .Single(r => r.Footprint.Variant == FootprintVariant.Manufacturer).Footprint;
        return (f, issues);
    }

    private static List<Rect2> Openings(Footprint f) =>
        [.. f.Graphics.OfType<FootprintPolygon>().Where(g => g.Layer == FootprintLayer.TopPaste).Select(g => Rect2.Bounding(g.Points))];

    [Fact]
    public void The_openings_spread_to_their_own_pitch_and_replace_the_lands_paste()
    {
        (Footprint f, IssueList issues) = Manufacturer(Epc2216(), new BallStencilDefinition { Width = 0.25, Height = 0.25, CornerRatio = 0.24, PitchX = 0.45, PitchY = 0.425 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(6, f.Pads.Count);
        Assert.All(f.Pads, p => Assert.False(p.PasteEnabled));

        List<Rect2> openings = Openings(f);
        Assert.Equal(6, openings.Count);
        Assert.All(openings, o => { Assert.Equal(0.25, o.Width, 6); Assert.Equal(0.25, o.Height, 6); });
        var centres = openings.Select(o => (Math.Round(Math.Abs(o.Centre.X), 6), Math.Round(Math.Abs(o.Centre.Y), 6))).Distinct().Order().ToList();
        Assert.Equal([(0.225, 0.0), (0.225, 0.425)], centres);
    }

    [Fact]
    public void Without_a_pitch_each_opening_is_centred_on_its_land()
    {
        (Footprint f, IssueList issues) = Manufacturer(Epc2216(), new BallStencilDefinition { Width = 0.24, Height = 0.24, CornerRatio = 0.5 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        List<Rect2> openings = Openings(f);
        Assert.Equal(6, openings.Count);
        Assert.All(f.Pads, p => Assert.Contains(openings, o => (o.Centre - p.Centre).Length < 1e-6));
    }

    [Fact]
    public void Openings_wider_than_their_pitch_are_an_error()
    {
        (_, IssueList issues) = Manufacturer(Epc2216(), new BallStencilDefinition { Width = 0.5, Height = 0.25, PitchX = 0.45 });
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.ballStencil");
    }

    [Fact]
    public void A_ball_stencil_is_for_a_bga_only()
    {
        PackageGeometry soic = PackageFamilyTests.Describe(PackageFamilyTests.Package("soic", SmallOutlineExposedPadTests.Dda0008J(), """{ "pinsPerSide": 4 }"""));
        var issues = new IssueList();
        var mfr = new ManufacturerLandPattern { PadLength = 1.55, PadWidth = 0.6, RowSpacing = 5.4, Pads = [new ManufacturerPad { Number = "9", Width = 2.94, Height = 4.89, ExposedPad = true }], BallStencil = new BallStencilDefinition { Width = 0.3, Height = 0.3 } };
        LandPatterns.FromManufacturer(soic, mfr, new FootprintStyle(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer.ballStencil");
    }

    [Theory]
    [InlineData(0.0, 0.25, null, "landPatterns.manufacturer.ballStencil.width")]
    [InlineData(0.25, 0.25, -0.4, "landPatterns.manufacturer.ballStencil.pitchX")]
    public void A_bad_ball_stencil_is_an_error_at_its_path(double width, double height, double? pitchX, string path)
    {
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "EPC", PartNumber = "X" },
            Package = new PackageDefinition { Family = "bga" },
            LandPatterns = new LandPatternsDefinition { Manufacturer = new ManufacturerLandPattern { PadWidth = 0.2, BallStencil = new BallStencilDefinition { Width = width, Height = height, PitchX = pitchX } } },
        };
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
