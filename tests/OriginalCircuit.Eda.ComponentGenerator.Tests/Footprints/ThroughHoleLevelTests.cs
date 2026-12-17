using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Through-hole density levels (request 20261217-1400): with the profile's level table a
/// through-hole part gets least, nominal and most land patterns beside the maker's. The values
/// here are test values, not IPC-7251's.
/// </summary>
public class ThroughHoleLevelTests
{
    private static StyleProfile Profile(List<ThroughHoleLevel>? levels)
    {
        var profile = new StyleProfile();
        profile.Footprint.ThroughHoleLevels = levels;
        return profile;
    }

    private static List<ThroughHoleLevel> TestLevels() =>
    [
        new() { Level = "least", HoleAllowance = 0.20, AnnularRing = 0.30, Courtyard = 0.10, Source = "test values" },
        new() { Level = "nominal", HoleAllowance = 0.25, AnnularRing = 0.35, Courtyard = 0.25, Source = "test values" },
        new() { Level = "most", HoleAllowance = 0.30, AnnularRing = 0.40, Courtyard = 0.50, Source = "test values" },
    ];

    private static IReadOnlyList<FootprintResult> Generate(StyleProfile profile, bool withMaker, IssueList issues) =>
        FootprintGenerator.Generate(PackageFamilyTests.Describe(ThroughHoleFamilyTests.Header()), "HDR", withMaker ? ThroughHoleFamilyTests.HeaderPads() : null, Rotation.None, profile, issues);

    [Fact]
    public void A_header_gets_the_maker_s_pattern_and_three_levels()
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = Generate(Profile(TestLevels()), withMaker: true, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["HDR", "HDR-L", "HDR-N", "HDR-M"], results.Select(r => r.Footprint.Name));
        Assert.All(results[0].Footprint.Pads, p => Assert.Equal(1.1, p.Drill?.Diameter));

        // The 0.64 square post is 0.905 across: least 1.105 → 1.15 hole, 1.75 pad; nominal 1.155 →
        // 1.2 and 1.9; most 1.205 → 1.25 and 2.05 (rounded up to 0.05).
        (double Drill, double Pad)[] expected = [(1.15, 1.75), (1.2, 1.9), (1.25, 2.05)];
        for (int i = 0; i < 3; i++)
        {
            Pad two = results[i + 1].Footprint.Pads.Single(p => p.Designator == "2");
            Assert.Equal(expected[i].Drill, two.Drill!.Diameter, 6);
            Assert.Equal(expected[i].Pad, two.Width, 6);
            Assert.Equal(PadShape.Rectangle, results[i + 1].Footprint.Pads.Single(p => p.Designator == "1").Shape);
        }

        Assert.Contains(results[2].Notes, n => n.Contains("Through-hole nominal level (test values)", StringComparison.Ordinal));
    }

    [Fact]
    public void Without_the_maker_s_pattern_the_levels_stand_alone()
    {
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = Generate(Profile(TestLevels()), withMaker: false, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal([FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost], results.Select(r => r.Footprint.Variant));
    }

    [Fact]
    public void Without_the_table_a_header_keeps_one_pattern()
    {
        var issues = new IssueList();
        Footprint f = Assert.Single(Generate(Profile(null), withMaker: false, issues)).Footprint;
        Assert.Equal(1.25, f.Pads[0].Drill!.Diameter, 6);
    }

    [Fact]
    public void A_malformed_table_is_refused()
    {
        List<ThroughHoleLevel> levels = TestLevels();
        levels[1].Source = "";
        var issues = new IssueList();
        Generate(Profile(levels), withMaker: true, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "profile.footprint.throughHoleLevels[1]");

        issues = new IssueList();
        Generate(Profile([.. TestLevels().Take(2)]), withMaker: true, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "profile.footprint.throughHoleLevels");
    }
}
