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
/// Request 20261217-0400: where the IPC lead lands would leave an exposed pad less than half its
/// size, the lands facing it give up their heels (never their terminals) first; and a tab cut
/// narrower than the profile's least tab land is left off with a warning.
/// </summary>
public class HeelsBeforeExposedPadsTests
{
    private static PackageDefinition Parse(string package)
    {
        var issues = new IssueList();
        ComponentDefinition d = DefinitionJson.Parse($$"""{ "package": {{package}} }""", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return d.Package!;
    }

    private static IReadOnlyList<Footprint> Ipc(PackageDefinition p, IssueList issues)
    {
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return [.. results.Select(r => r.Footprint)];
    }

    [Fact]
    public void An_lga_s_centre_pad_keeps_its_size_and_the_lands_keep_their_terminals()
    {
        // Skyworks MCM-6 (1.7 × 2.3, three lands a side, 0.1 in from the edge): its IPC heels left
        // the 1.08 × 1.4 centre pad 0.3, 0.1 and -0.1 mm wide.
        PackageDefinition mcm6 = Parse("""
            { "family": "lga", "dims": {
                "D": { "nom": 1.7, "tol": 0.025 }, "E": { "nom": 2.3, "tol": 0.025 }, "A": { "min": 0.6, "nom": 0.7, "max": 0.8 },
                "e": 0.54, "b": { "nom": 0.275, "tol": 0.025 }, "L": { "nom": 0.31, "tol": 0.075 }, "L1": 0.1, "D2": 1.4, "E2": 1.08 },
              "params": { "nd": 3, "ne": 0 } }
            """);
        var issues = new IssueList();
        foreach (Footprint f in Ipc(mcm6, issues))
        {
            Pad centre = f.Pads.Single(p => p.Designator == "7");
            Assert.Equal(1.08, centre.Width, 6);
            Assert.Equal(1.4, centre.Height, 6);

            // Each land's inner end is cut to the terminal's (1.15 - 0.1 - 0.31 = 0.74), 0.2 from the pad.
            Assert.All(f.Pads.Where(p => p.Designator != "7"), p => Assert.Equal(0.74, Math.Min(Math.Abs(p.Bounds.Min.X), Math.Abs(p.Bounds.Max.X)), 6));
        }

        Assert.Contains(issues.All, i => i.Message.Contains("cut back at the heel", StringComparison.Ordinal));
        Assert.DoesNotContain(issues.All, i => i.Message.Contains("less than half the pad", StringComparison.Ordinal));
    }

    [Fact]
    public void A_narrow_strip_between_close_rows_keeps_its_width()
    {
        // Skyworks MLPD-6 1 × 1, 0.35 pitch: a 0.15 strip the body's length, joined to pin 2, was cut
        // to 0.05 mm.
        PackageDefinition mlpd6 = Parse("""
            { "family": "dfn", "dims": {
                "D": 1.0, "E": 1.0, "A": { "min": 0.28, "nom": 0.32, "max": 0.35 }, "A1": { "min": 0.0, "nom": 0.02, "max": 0.05 },
                "e": 0.35, "b": { "nom": 0.15, "tol": 0.05 }, "L": { "nom": 0.175, "tol": 0.075 } },
              "params": { "pinsPerSide": 3 },
              "exposedPads": [ { "number": "7", "width": { "nom": 0.15, "tol": 0.05 }, "height": 1.0, "joins": ["2"] } ] }
            """);
        foreach (Footprint f in Ipc(mlpd6, new IssueList()))
        {
            Pad strip = f.Pads.Where(p => p.Designator == "7").MaxBy(p => p.Height)!;
            Assert.Equal(0.15, strip.Width, 6);
            Rect2 s = strip.Bounds;
            Assert.All(f.Pads.Where(p => p.Designator is not ("7" or "2")), p => Assert.True(
                Math.Max(p.Bounds.Min.X - s.Max.X, s.Min.X - p.Bounds.Max.X) >= 0.2 - 1e-6, $"{f.Name}: pad {p.Designator} {p.Bounds} near the strip {s}"));
        }
    }

    [Fact]
    public void A_tab_cut_narrower_than_the_least_tab_land_is_left_off()
    {
        // Nisshinbo DFN6-75: the GND bar's tabs, 0.15 wide between 0.35-pitch lands, came out 0.05 mm strips.
        PackageDefinition dfn = Parse("""
            { "family": "dfn", "dims": {
                "D": { "nom": 1.00, "tol": 0.05 }, "E": { "nom": 1.00, "tol": 0.05 }, "A": { "nom": 0.375, "tol": 0.05 }, "A1": 0, "A3": 0.125,
                "e": 0.35, "b": { "nom": 0.15, "tol": 0.05 }, "L": { "nom": 0.175, "tol": 0.05 } },
              "params": { "pinsPerSide": 3 },
              "exposedPads": [ { "number": "7", "width": { "nom": 0.23, "tol": 0.1 }, "height": { "nom": 0.33, "tol": 0.1 }, "x": 0.015, "joins": ["2"],
                "tabs": [ { "x": 0, "y": 0.3325, "width": 0.15, "height": 0.335 }, { "x": 0, "y": -0.3325, "width": 0.15, "height": 0.335 },
                          { "x": -0.2125, "y": 0, "width": 0.225, "height": 0.15 } ] } ] }
            """);
        var issues = new IssueList();
        double least = new FootprintStyle().MinTabLandWidth;
        foreach (Footprint f in Ipc(dfn, issues))
        {
            Assert.All(f.Pads.Where(p => p.Designator == "7"), p => Assert.True(Math.Min(p.Width, p.Height) >= least - 1e-9, $"{f.Name}: {p.Width} x {p.Height}"));
        }

        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("least tab land", StringComparison.Ordinal));
    }
}
