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
/// A two-contact SMT pin header is a header, not a two-ended chip (request 20261222-0300 item 3:
/// Sullins 1X2-VWTC): its silkscreen has the pin-1 dot and no polarity bar, and follows a given
/// package.outline.
/// </summary>
public class TwoPinHeaderTests
{
    private static Footprint Generate(double[][]? outline)
    {
        PackageDefinition p = PackageFamilyTests.Package("pin-header", new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["E1"] = 5.0 }, """{ "pins": 2, "rows": 1, "mount": "smd" }""");
        p.Outline = outline is null ? null : [.. outline];
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("pin-header")!.Describe(p, issues)!;
        Footprint f = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues)[0].Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    private static List<FootprintGraphic> Silk(Footprint f) => [.. f.Graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen)];

    [Fact]
    public void It_has_the_pin_1_dot_and_no_polarity_bar()
    {
        Footprint f = Generate(null);
        double thin = new FootprintStyle().SilkscreenLineWidth;
        Assert.Contains(Silk(f).OfType<FootprintArc>(), a => a.Radius < 0.5);
        Assert.DoesNotContain(Silk(f).OfType<FootprintLine>(), l => l.Width > thin + 1e-9);
    }

    [Fact]
    public void It_follows_a_given_outline()
    {
        Footprint plain = Generate(null);
        Footprint outlined = Generate([[-1.6, 2.6], [-1.6, -2.6], [1.6, -2.6], [1.6, 2.6]]);
        Assert.NotEqual(
            Silk(plain).OfType<FootprintLine>().Select(l => (l.Start, l.End)),
            Silk(outlined).OfType<FootprintLine>().Select(l => (l.Start, l.End)));
    }
}
