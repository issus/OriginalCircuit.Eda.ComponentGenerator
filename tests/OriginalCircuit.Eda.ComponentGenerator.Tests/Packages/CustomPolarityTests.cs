using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A custom part's polarity marks (request 20261214-2140): none for a bidirectional TVS, or a
/// cathode bar for a diode, in place of the pin-1 dot. A DO-218-like part: the lead pad 1 on the
/// right, the heat-sink pad 2 on the left.
/// </summary>
public class CustomPolarityTests
{
    private static Footprint Generate(string? parameters, IssueList issues)
    {
        PackageDefinition p = PackageFamilyTests.Package("custom", new() { ["D"] = 8.5, ["E"] = 13.5, ["A"] = 4.85 }, parameters);
        PackageGeometry g = PackageFamilies.Find("custom")!.Describe(p, issues)!;
        var mfr = new ManufacturerLandPattern
        {
            Source = "test",
            Pads =
            [
                new ManufacturerPad { Number = "1", X = 8.075, Y = 0, Width = 2.15, Height = 2.6 },
                new ManufacturerPad { Number = "2", X = -1.25, Y = 0, Width = 9.8, Height = 10.7 },
            ],
        };
        return FootprintGenerator.Generate(g, "X", mfr, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.Manufacturer);
    }

    private static double Bold => Math.Max(new StyleProfile().Footprint.SilkscreenLineWidth, new StyleProfile().Footprint.SilkscreenPolarityLineWidth);

    [Fact]
    public void A_custom_part_marks_pin_1_with_a_dot_by_default()
    {
        var issues = new IssueList();
        Footprint f = Generate(null, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEmpty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
    }

    [Fact]
    public void An_unpolarised_custom_part_has_no_pin_1_marks()
    {
        var issues = new IssueList();
        Footprint f = Generate("""{ "polarised": false }""", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintPolygon>());
        Assert.DoesNotContain(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => l.Width > new StyleProfile().Footprint.SilkscreenLineWidth + 1e-9);

        // The assembly outline is the plain body rectangle: no chamfer.
        List<FootprintLine> assembly = [.. f.On(FootprintLayer.TopAssembly).OfType<FootprintLine>()];
        Assert.All(assembly, l => Assert.True(Math.Abs(l.Start.X - l.End.X) < 1e-9 || Math.Abs(l.Start.Y - l.End.Y) < 1e-9, $"a slanted assembly line {l.Start}-{l.End}"));
    }

    [Fact]
    public void A_cathode_bar_crosses_the_body_s_end_at_pad_1()
    {
        var issues = new IssueList();
        Footprint f = Generate("""{ "polarityMark": "bar" }""", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Empty(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
        FootprintLine bar = Assert.Single(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => Math.Abs(l.Width - Bold) < 1e-9);
        Assert.Equal(bar.Start.X, bar.End.X, 6);
        Assert.True(bar.Start.X >= 6.75 - 1e-9, $"the bar is at {bar.Start.X}, not at pad 1's end");
    }

    [Fact]
    public void A_mark_style_on_an_unpolarised_part_is_refused()
    {
        var issues = new IssueList();
        PackageFamilies.Find("custom")!.Describe(PackageFamilyTests.Package("custom", new() { ["D"] = 8.5, ["E"] = 13.5, ["A"] = 4.85 }, """{ "polarised": false, "polarityMark": "bar" }"""), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.polarityMark");
    }
}
