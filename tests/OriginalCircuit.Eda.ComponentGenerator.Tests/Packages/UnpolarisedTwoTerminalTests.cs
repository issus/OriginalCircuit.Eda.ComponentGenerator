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
/// Request 20261217-0200: bidirectional ESD diodes in no-lead packages. params.polarised false on a
/// two-terminal dfn and on chip-diode leaves off every pin-1 mark; package.body.pin1Band puts the
/// band back on the body alone (sod, do-214, dfn, chip-diode); and a small dfn's silkscreen stays
/// inside its courtyard.
/// </summary>
public class UnpolarisedTwoTerminalTests
{
    /// <summary>
    /// Comchip CPDQR5V0-HF, SOD-923F: E 0.95–1.05, D 0.55–0.65, terminals 0.40–0.50 wide and
    /// 0.25–0.35 long, on pads (0.50 × 0.70, 0.75 apart) wider than the body.
    /// </summary>
    private static PackageDefinition Sod923F(string parameters = """{ "kind": "DFN" }""")
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["E"] = Dimension.Range(0.95, 1.05), ["D"] = Dimension.Range(0.55, 0.65), ["A"] = Dimension.Range(0.45, 0.55),
        }, parameters);
        p.Terminals =
        [
            new TerminalDefinition { Side = TerminalSide.Left, Number = "1", Offset = 0, Width = Dimension.Range(0.40, 0.50), Length = Dimension.Range(0.25, 0.35) },
            new TerminalDefinition { Side = TerminalSide.Right, Number = "2", Offset = 0, Width = Dimension.Range(0.40, 0.50), Length = Dimension.Range(0.25, 0.35) },
        ];
        return p;
    }

    private static readonly ManufacturerLandPattern s_sod923FLands = new() { PadLength = 0.50, PadWidth = 0.70, RowSpacing = 0.75 };

    private static PackageDefinition ChipDiode(string? parameters = null) => PackageFamilyTests.Package("chip-diode", new()
    {
        ["L"] = Dimension.Tolerance(2.0, 0.1), ["W"] = Dimension.Tolerance(1.25, 0.1), ["A"] = 1.0, ["T"] = Dimension.Tolerance(0.5, 0.1),
    }, parameters);

    /// <summary>onsemi ESD5B5.0S, SOD-523: a bidirectional part whose body is printed with a band.</summary>
    private static PackageDefinition Sod523(string parameters) => PackageFamilyTests.Package("sod", new()
    {
        ["E"] = Dimension.Range(1.5, 1.7), ["E1"] = Dimension.Range(1.1, 1.3), ["D"] = Dimension.Range(0.7, 0.9), ["A"] = Dimension.Range(0.5, 0.7),
        ["b"] = Dimension.Range(0.25, 0.35), ["L"] = Dimension.Range(0.15, 0.25),
    }, parameters);

    private static IReadOnlyList<Footprint> Footprints(PackageDefinition p, ManufacturerLandPattern? lands = null)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(p, issues);
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", lands, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. results.Select(r => r.Footprint)];
    }

    private static string Step(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body!.StepText;
    }

    private static Rect2 Courtyard(Footprint f) =>
        Rect2.Bounding(f.On(FootprintLayer.TopCourtyard).Cast<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }));

    private static void Unmarked(IReadOnlyList<Footprint> footprints)
    {
        double thin = new FootprintStyle().SilkscreenLineWidth;
        foreach (Footprint f in footprints)
        {
            // No bold bar or dot on the silkscreen, and the assembly outline is a plain rectangle.
            Assert.All(f.On(FootprintLayer.TopSilkscreen), g => Assert.True(g is FootprintLine { Width: var w } && w <= thin + 1e-9, $"{f.Name}: {g}"));
            Assert.Equal(4, f.On(FootprintLayer.TopAssembly).OfType<FootprintLine>().Count());
        }
    }

    [Fact]
    public void An_unpolarised_dfn_has_no_pin_1_mark()
    {
        Unmarked(Footprints(Sod923F("""{ "kind": "DFN", "polarised": false }"""), s_sod923FLands));
        Assert.Contains("'white marking'", Step(Sod923F()), StringComparison.Ordinal);
        Assert.DoesNotContain("'white marking'", Step(Sod923F("""{ "kind": "DFN", "polarised": false }""")), StringComparison.Ordinal);
    }

    [Fact]
    public void An_unpolarised_dfn_can_still_carry_a_band_on_its_body()
    {
        PackageDefinition banded = Sod923F("""{ "kind": "DFN", "polarised": false }""");
        banded.Body = new BodyOptions { Pin1Band = true };
        PackageDefinition polarised = Sod923F();
        polarised.Body = new BodyOptions { Pin1Band = true };
        Assert.Equal(Step(polarised), Step(banded));
        Unmarked(Footprints(banded, s_sod923FLands));
    }

    [Fact]
    public void Polarised_false_is_refused_on_a_dfn_with_more_terminals()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Range(1.9, 2.1), ["E"] = Dimension.Range(1.9, 2.1), ["A"] = new Dimension(null, null, 0.8),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.2, 0.4),
        }, """{ "pinsPerSide": 4, "polarised": false }""");
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.polarised");
    }

    [Fact]
    public void An_unpolarised_chip_diode_has_no_cathode_mark()
    {
        Unmarked(Footprints(ChipDiode("""{ "polarised": false, "pinFunctions": ["A1", "A2"] }""")));
        Assert.Contains(Footprints(ChipDiode()), f => f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().Any(l => l.Width > new FootprintStyle().SilkscreenLineWidth));

        string marked = Step(ChipDiode()), plain = Step(ChipDiode("""{ "polarised": false }"""));
        Assert.NotEqual(marked, plain);
        PackageDefinition banded = ChipDiode("""{ "polarised": false }""");
        banded.Body = new BodyOptions { Pin1Band = true };
        Assert.Equal(marked, Step(banded));
    }

    [Fact]
    public void An_unpolarised_sod_takes_its_band_from_the_body_options()
    {
        // onsemi ESD5B5.0S (request 20261217-0200): unmarked footprint, banded body.
        PackageDefinition banded = Sod523("""{ "form": "flat", "polarised": false }""");
        banded.Body = new BodyOptions { Pin1Band = true };
        Assert.Equal(Step(Sod523("""{ "form": "flat" }""")), Step(banded));
        Assert.NotEqual(Step(banded), Step(Sod523("""{ "form": "flat", "polarised": false }""")));

        double thin = new FootprintStyle().SilkscreenLineWidth;
        Assert.All(Footprints(banded), f => Assert.DoesNotContain(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => l.Width > thin + 1e-9));

        banded.Body.Pin1BandOffset = 0.1;
        var issues = new IssueList();
        BodyGenerator.Generate(banded, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1BandOffset");
    }

    [Fact]
    public void A_small_dfn_s_silkscreen_stays_inside_its_courtyard()
    {
        // Comchip SOD-923F: pads wider than the body put the long-edge lines and the pin-1 bar
        // beyond the courtyard (request 20261217-0200).
        foreach (string parameters in new[] { """{ "kind": "DFN" }""", """{ "kind": "DFN", "polarised": false }""" })
        {
            foreach (Footprint f in Footprints(Sod923F(parameters), s_sod923FLands))
            {
                Rect2 courtyard = Courtyard(f);
                Assert.All(f.On(FootprintLayer.TopSilkscreen), g => Assert.True(courtyard.Contains(g.Bounds.Min, 1e-6) && courtyard.Contains(g.Bounds.Max, 1e-6),
                    $"{f.Name} ({parameters}): {g.Bounds} outside {courtyard}"));
            }
        }

        // The polarised part keeps its bar, the courtyard taking it in.
        double thin = new FootprintStyle().SilkscreenLineWidth;
        Assert.All(Footprints(Sod923F(), s_sod923FLands), f => Assert.Contains(f.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>(), l => l.Width > thin + 1e-9));
    }
}
