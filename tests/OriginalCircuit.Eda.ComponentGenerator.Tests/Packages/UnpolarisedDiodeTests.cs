using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Bidirectional TVS diodes in SMA and SOD-123FL bodies have no cathode band ("Color band denotes
/// cathode except Bipolar", Littelfuse SMAJ p.5): <c>polarised: false</c> drops the silkscreen bar,
/// the assembly pin-1 mark and the body's band.
/// </summary>
public class UnpolarisedDiodeTests
{
    private static PackageDefinition Sma(bool? polarised) => PackageFamilyTests.Package("do-214", new()
    {
        ["E1"] = Dimension.Range(4.0, 4.6), ["D"] = Dimension.Range(2.29, 2.92), ["E"] = Dimension.Range(4.8, 5.28), ["A"] = Dimension.Range(1.91, 2.41),
        ["b"] = Dimension.Range(1.27, 1.63), ["c"] = Dimension.Range(0.15, 0.31), ["L"] = Dimension.Range(0.76, 1.52),
    }, polarised is bool v ? $$"""{ "kind": "SMA", "polarised": {{(v ? "true" : "false")}} }""" : """{ "kind": "SMA" }""");

    private static PackageDefinition Sod123Fl(bool polarised) => PackageFamilyTests.Package("sod", new()
    {
        ["E1"] = Dimension.Range(2.6, 2.8), ["D"] = Dimension.Range(1.6, 1.8), ["E"] = Dimension.Range(3.4, 3.8), ["A"] = Dimension.Range(0.9, 1.1),
        ["b"] = Dimension.Range(0.7, 0.9), ["L"] = Dimension.Range(0.4, 0.6),
    }, $$"""{ "form": "flat", "kind": "SOD-123FL", "polarised": {{(polarised ? "true" : "false")}} }""");

    private static Footprint Nominal(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find(p.Family)!.Describe(p, issues)!;
        Footprint f = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    /// <summary>The body's face count: the cathode band, inlaid in the top, adds faces.</summary>
    private static int Faces(PackageDefinition p) =>
        BodyGenerator.Generate(p, "X", new IssueList())!.StepText.Split("ADVANCED_FACE(").Length - 1;

    /// <summary>Whether the layer's drawing is its own mirror image across Y (no end is marked).</summary>
    private static bool Symmetric(Footprint f, FootprintLayer layer)
    {
        static string Key(Vec2 a, Vec2 b) => string.Join("|", new[] { a, b }.Select(v => $"{Math.Round(v.X, 3)},{Math.Round(v.Y, 3)}").Order(StringComparer.Ordinal));
        var lines = f.On(layer).OfType<FootprintLine>().ToList();
        var keys = lines.Select(l => Key(l.Start, l.End)).ToHashSet();
        return lines.Count > 0 && lines.All(l => keys.Contains(Key(new Vec2(-l.Start.X, l.Start.Y), new Vec2(-l.End.X, l.End.Y))));
    }

    [Fact]
    public void Polarised_is_the_default()
    {
        Assert.True(PackageFamilies.Find("do-214")!.Describe(Sma(null), new IssueList())!.Polarised);
        Footprint marked = Nominal(Sma(null));
        Assert.False(Symmetric(marked, FootprintLayer.TopSilkscreen));
        Assert.True(Faces(Sma(null)) > Faces(Sma(false)), "the band adds faces to the body's top");
    }

    [Fact]
    public void An_unpolarised_SMA_has_no_bar_pin_1_mark_or_band()
    {
        Footprint plain = Nominal(Sma(false));
        Assert.True(Symmetric(plain, FootprintLayer.TopSilkscreen));
        Assert.True(Symmetric(plain, FootprintLayer.TopAssembly));
        Assert.DoesNotContain(plain.Graphics.OfType<FootprintPolygon>(), g => g.Layer is FootprintLayer.TopAssembly or FootprintLayer.TopSilkscreen);

        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Sma(false), "SMA", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(2, body.Terminals.Count);
    }

    [Fact]
    public void An_unpolarised_SOD_123FL_has_no_marks_either()
    {
        Assert.False(Symmetric(Nominal(Sod123Fl(true)), FootprintLayer.TopSilkscreen));
        Assert.True(Symmetric(Nominal(Sod123Fl(false)), FootprintLayer.TopSilkscreen));
        Assert.True(Faces(Sod123Fl(true)) > Faces(Sod123Fl(false)));
    }
}
