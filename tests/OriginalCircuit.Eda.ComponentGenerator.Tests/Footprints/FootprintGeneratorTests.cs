using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Core;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

public class FootprintGeneratorTests
{
    private static PackageGeometry Resistor0603() =>
        PackageFamilies.Find("chip-resistor")!.Describe(ChipFamilyTests.Resistor0603(), new IssueList())!;

    private static IReadOnlyList<FootprintResult> Generate(Rotation rotation, ManufacturerLandPattern? mfr = null)
    {
        var issues = new IssueList();
        var results = FootprintGenerator.Generate(Resistor0603(), "RES 0603_1608", mfr, rotation, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return results;
    }

    [Fact]
    public void Generates_three_ipc_variants_with_suffixes()
    {
        var results = Generate(Rotation.None);
        Assert.Equal(["RES 0603_1608 - IPC L", "RES 0603_1608 - IPC N", "RES 0603_1608 - IPC M"], results.Select(r => r.Footprint.Name));
    }

    [Fact]
    public void Nominal_pads_are_placed_by_the_calculation()
    {
        Footprint n = Generate(Rotation.None)[1].Footprint;
        Pad p1 = n.Pads.Single(p => p.Designator == "1");
        Pad p2 = n.Pads.Single(p => p.Designator == "2");
        Assert.Equal(new Vec2(-0.8, 0), p1.Centre);
        Assert.Equal(new Vec2(0.8, 0), p2.Centre);
        Assert.Equal(1.0, p1.Width, 9);
        Assert.Equal(1.0, p1.Height, 9);
        Assert.Equal(PadShape.RoundedRectangle, p1.Shape);
        Assert.Equal(0.25, p1.CornerRatio, 9);
    }

    [Fact]
    public void Courtyard_encloses_pads_and_body_with_the_excess()
    {
        Footprint n = Generate(Rotation.None)[1].Footprint;
        Rect2 court = Rect2.Bounding(n.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }));
        // Pads reach x ±1.3, y ±0.5; plus 0.25 nominal excess.
        Assert.Equal(new Rect2(new Vec2(-1.55, -0.75), new Vec2(1.55, 0.75)), court);
        Assert.Equal(4, n.On(FootprintLayer.TopCourtyard).Count());
    }

    [Fact]
    public void Silkscreen_keeps_clear_of_pads()
    {
        StyleProfile profile = new();
        foreach (FootprintResult r in Generate(Rotation.None))
        {
            var keepouts = r.Footprint.Pads.Select(p => p.Bounds.Inflate(profile.Footprint.SilkscreenToPadClearance + (profile.Footprint.SilkscreenLineWidth / 2) - 1e-6)).ToList();
            foreach (FootprintLine l in r.Footprint.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>())
            {
                var free = FootprintGraphics.Clip(l.Start, l.End, keepouts, 0).ToList();
                Assert.Equal((l.End - l.Start).Length, (Assert.Single(free).B - free[0].A).Length, 6);
            }
        }
    }

    [Fact]
    public void Non_polarised_parts_have_no_pin1_marks()
    {
        Footprint n = Generate(Rotation.None)[1].Footprint;
        Assert.Empty(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
        Assert.All(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => Assert.Equal(new StyleProfile().Footprint.SilkscreenLineWidth, l.Width));
        Assert.Equal(4, n.On(FootprintLayer.TopAssembly).OfType<FootprintLine>().Count());

        // The designator goes on the designator layer only.
        Assert.Empty(n.On(FootprintLayer.TopAssembly).OfType<FootprintText>());
        Assert.Single(n.On(FootprintLayer.TopDesignator).OfType<FootprintText>(), t => t.Text == ".Designator");
    }

    [Fact]
    public void Rotation_moves_pin1_and_swaps_pad_sizes()
    {
        Footprint n = Generate(Rotation.FromDegrees(90))[1].Footprint;
        Pad p1 = n.Pads.Single(p => p.Designator == "1");
        Assert.Equal(new Vec2(0, -0.8), p1.Centre);
        Assert.Equal(0, p1.Rotation);
    }

    [Fact]
    public void Manufacturer_pattern_comes_first_with_no_suffix()
    {
        var mfr = new ManufacturerLandPattern { PadLength = 0.9, PadWidth = 0.95, RowSpacing = 1.55, Source = "Datasheet p.4" };
        var results = Generate(Rotation.None, mfr);
        Assert.Equal(4, results.Count);
        Footprint m = results[0].Footprint;
        Assert.Equal("RES 0603_1608", m.Name);
        Assert.Equal(FootprintVariant.Manufacturer, m.Variant);
        Pad p1 = m.Pads.Single(p => p.Designator == "1");
        Assert.Equal(new Vec2(-0.775, 0), p1.Centre);
        Assert.Equal(0.9, p1.Width, 9);
        Assert.Equal(0.95, p1.Height, 9);
    }

    [Fact]
    public void Manufacturer_pattern_missing_a_pad_is_an_error()
    {
        var mfr = new ManufacturerLandPattern { Pads = [new ManufacturerPad { Number = "1", X = -0.8, Width = 0.9, Height = 0.9 }] };
        var issues = new IssueList();
        FootprintGenerator.Generate(Resistor0603(), "R", mfr, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("pad 2", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(Pin1Position.Left, false, 0)]
    [InlineData(Pin1Position.Bottom, false, 90)]
    [InlineData(Pin1Position.Right, false, 180)]
    [InlineData(Pin1Position.Top, false, 270)]
    [InlineData(Pin1Position.TopLeft, true, 0)]
    [InlineData(Pin1Position.BottomLeft, true, 90)]
    [InlineData(Pin1Position.BottomRight, true, 180)]
    [InlineData(Pin1Position.TopRight, true, 270)]
    public void Orientation_maps_pin1_to_rotation(Pin1Position pin1, bool corner, double degrees)
    {
        var issues = new IssueList();
        Rotation? r = Orientation.Resolve(new OrientationDefinition { Pin1 = pin1 }, !corner, issues);
        Assert.Equal(degrees, r!.Value.Degrees, 9);
    }

    [Fact]
    public void Orientation_is_required_and_must_fit_the_part()
    {
        var issues = new IssueList();
        Assert.Null(Orientation.Resolve(null, true, issues));
        Assert.Null(Orientation.Resolve(new OrientationDefinition { Pin1 = Pin1Position.TopLeft }, true, issues));
        Assert.Equal(["orientation", "orientation.pin1"], issues.All.Select(i => i.Path));
    }
}
