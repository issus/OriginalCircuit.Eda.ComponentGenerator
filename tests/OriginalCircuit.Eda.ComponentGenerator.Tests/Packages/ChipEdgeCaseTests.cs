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
/// Chip parts at the edges: YAGEO's 0201 BD case, whose stated worst case can't happen; Murata's
/// 008004, whose terminations are closer together than the minimum pad spacing; and KOA's
/// resistors, whose top electrode differs from the underside one.
/// </summary>
public class ChipEdgeCaseTests
{
    private static PackageDefinition Chip(string family, Dimension l, Dimension w, Dimension h, Dimension t) =>
        PackageFamilyTests.Package(family, new() { ["L"] = l, ["W"] = w, ["H"] = h, ["T"] = t });

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find(p.Family)!.Describe(p, issues), issues);
    }

    private static (Footprint Footprint, IssueList Issues) Nominal(PackageDefinition p)
    {
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Footprint f = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        return (f, issues);
    }

    private static double Gap(Footprint f)
    {
        Pad one = f.Pads.Single(x => x.Designator == "1"), two = f.Pads.Single(x => x.Designator == "2");
        return Math.Round(two.Centre.X - (two.Width / 2) - (one.Centre.X + (one.Width / 2)), 3);
    }

    [Fact]
    public void YAGEO_s_0201_BD_worst_case_is_a_warning()
    {
        // L 0.6 ±0.15, L2 0.10–0.25: 2 × 0.25 is not shorter than 0.45, but the nominal part is fine.
        PackageDefinition bd = Chip("chip-capacitor", Dimension.Tolerance(0.6, 0.15), Dimension.Tolerance(0.3, 0.15), new Dimension(null, null, 0.45), new Dimension(0.10, null, 0.25));
        (Footprint f, IssueList issues) = Nominal(bd);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.dims.T" && i.Message.Contains("self-inconsistent", StringComparison.Ordinal));
        Assert.Equal(2, f.Pads.Count);
    }

    [Fact]
    public void Terminations_longer_than_half_the_nominal_part_are_still_refused()
    {
        (_, IssueList issues) = Describe(Chip("chip-capacitor", Dimension.Tolerance(0.6, 0.03), Dimension.Tolerance(0.3, 0.03), new Dimension(null, null, 0.33), Dimension.Tolerance(0.3, 0.05)));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.T");
    }

    [Fact]
    public void The_minimum_spacing_does_not_push_an_008004_s_lands_off_its_terminations()
    {
        // Murata GRM011 (0.25 × 0.125): terminations 0.05–0.10, 0.1 apart at nominal. IPC G is
        // 0.078; the 0.2 profile minimum would put the terminations wholly in the gap.
        PackageDefinition grm011 = Chip("chip-capacitor", Dimension.Tolerance(0.25, 0.013), Dimension.Tolerance(0.125, 0.013), new Dimension(null, null, 0.138), new Dimension(0.05, null, 0.10));
        (Footprint f, IssueList issues) = Nominal(grm011);
        Assert.Equal(0.1, Gap(f), 3);
        Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package" && i.Message.Contains("minimum pad spacing", StringComparison.Ordinal));
    }

    [Fact]
    public void Larger_chips_still_keep_the_minimum_spacing()
    {
        // A 0402 (1005): terminations 0.4 apart, so a raise to 0.2 never reaches them.
        PackageDefinition c0402 = Chip("chip-capacitor", Dimension.Tolerance(1.0, 0.05), Dimension.Tolerance(0.5, 0.05), new Dimension(null, null, 0.55), new Dimension(0.15, null, 0.35));
        (Footprint f, IssueList issues) = Nominal(c0402);
        Assert.True(Gap(f) >= 0.2 - 1e-9);
        Assert.DoesNotContain(issues.All, i => i.Path == "package" && i.Message.Contains("minimum pad spacing", StringComparison.Ordinal));
    }

    [Fact]
    public void A_resistor_s_top_electrode_is_its_own_length()
    {
        // KOA RK73H 1J (0603): top electrode c 0.25–0.45, underside d 0.2–0.4 (illustrative).
        PackageDefinition rk73 = Chip("chip-resistor", Dimension.Tolerance(1.6, 0.2), Dimension.Tolerance(0.8, 0.1), Dimension.Tolerance(0.45, 0.1), Dimension.Tolerance(0.3, 0.1));
        string plain = BodyGenerator.Generate(rk73, "X", new IssueList())!.StepText;
        rk73.Dims["T1"] = Dimension.Tolerance(0.35, 0.1);
        var issues = new IssueList();
        Assert.NotNull(Describe(rk73).Geometry);
        BodyResult top = BodyGenerator.Generate(rk73, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain, top.StepText);

        rk73.Dims["T1"] = 0.9;
        Assert.Contains(Describe(rk73).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.T1");
    }

    [Fact]
    public void Only_resistors_take_T1()
    {
        PackageDefinition cap = Chip("chip-capacitor", Dimension.Tolerance(1.6, 0.1), Dimension.Tolerance(0.8, 0.1), new Dimension(null, null, 0.9), Dimension.Tolerance(0.3, 0.1));
        cap.Dims["T1"] = 0.35;
        Assert.True(Describe(cap).Issues.HasErrors);
    }
}
