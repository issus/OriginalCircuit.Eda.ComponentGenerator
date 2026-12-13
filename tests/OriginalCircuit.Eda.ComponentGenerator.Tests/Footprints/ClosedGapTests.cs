using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// IPC lands that close far inside the terminations' gap are reported, and a stated terminal gap G
/// replaces the L − 2 × T stack (request 20261214-0100).
/// </summary>
public class ClosedGapTests
{
    /// <summary>Murata DFE201610E (0806): L 2.0 ± 0.2, W 1.6 ± 0.2, T 0.5 ± 0.3.</summary>
    private static PackageDefinition Dfe201610(double? gap = null)
    {
        var dims = new Dictionary<string, Dimension>
        {
            ["L"] = Dimension.Tolerance(2.0, 0.2), ["W"] = Dimension.Tolerance(1.6, 0.2), ["H"] = new Dimension(null, null, 1.0),
            ["T"] = Dimension.Tolerance(0.5, 0.3),
        };
        if (gap is double g)
        {
            dims["G"] = new Dimension(g, null, null);
        }

        return PackageFamilyTests.Package("chip-inductor", dims, "{}");
    }

    /// <summary>Bourns SRN3015: a semi-shielded drum, L 3.0 ± 0.1, b 2.7 ± 0.1, T 0.9 ± 0.2, bottom-only terminals.</summary>
    private static PackageDefinition Srn3015() => PackageFamilyTests.Package("wound-inductor", new()
    {
        ["L"] = Dimension.Tolerance(3.0, 0.1), ["W"] = Dimension.Tolerance(3.0, 0.1), ["H"] = new Dimension(null, null, 1.5),
        ["b"] = Dimension.Tolerance(2.7, 0.1), ["T"] = Dimension.Tolerance(0.9, 0.2),
    }, """{ "style": "semi-shielded" }""");

    private static (IpcLandPattern Pattern, IssueList Issues) Lands(PackageDefinition definition, FootprintVariant variant)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(definition);
        return (IpcCalculator.Calculate(g, variant, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues), issues);
    }

    [Fact]
    public void A_wide_termination_tolerance_closes_the_gap_and_is_reported()
    {
        // IPC-7351: Smin = 1.8 − 2 × 0.8 = 0.2; G = Smax − 2 JH − RSS ≈ 0.293, rounded down to 0.2.
        (IpcLandPattern p, IssueList issues) = Lands(Dfe201610(), FootprintVariant.IpcNominal);
        Assert.Equal(0.1, p.Rows[0].Inner, 6);
        Issue warning = Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("IPC nominal (N) lands are 0.2 mm apart", warning.Message, StringComparison.Ordinal);
        Assert.Contains("under 0.3 mm though the terminations are 1 mm apart (L − 2 × T)", warning.Message, StringComparison.Ordinal);
        Assert.Contains("Smin = L min − 2 × T max = 0.2 mm", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stated_terminal_gap_replaces_the_stack()
    {
        // G 1.0 (REF): Smin 1.0, Smax bounded by L and T's own: G = 1.06, rounded down to 1.0.
        (IpcLandPattern p, IssueList issues) = Lands(Dfe201610(1.0), FootprintVariant.IpcNominal);
        Assert.Equal(0.5, p.Rows[0].Inner, 6);
        Assert.Contains("(S from the drawing)", p.Rows[0].Explanation, StringComparison.Ordinal);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void Bottom_only_heels_that_reach_the_floor_are_reported_with_the_computed_gap()
    {
        // Table 3-8 most: JH 0.45 a side; Smin = 2.9 − 2 × 1.1 = 0.7; G = −0.21, raised to 0.2.
        (IpcLandPattern p, IssueList issues) = Lands(Srn3015(), FootprintVariant.IpcMost);
        Assert.Equal(0.1, p.Rows[0].Inner, 6);
        Issue warning = Assert.Single(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("(computed -0.21, raised to the 0.2 mm minimum pad spacing)", warning.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_stated_gap_out_of_range_is_refused()
    {
        var issues = new IssueList();
        PackageDefinition p = Dfe201610(2.5);
        Assert.Null(PackageFamilies.Find("chip-inductor")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(".G", StringComparison.Ordinal));
    }

    [Fact]
    public void Lands_as_far_apart_as_small_terminations_are_not_reported()
    {
        // A 0603 resistor's lands keep a sensible share of its terminations' gap.
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("chip-resistor")!.Describe(OriginalCircuit.Eda.ComponentGenerator.Tests.Core.ChipFamilyTests.Resistor0603(), issues)!;
        foreach (FootprintVariant v in new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost })
        {
            IpcCalculator.Calculate(g, v, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        }

        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }
}
