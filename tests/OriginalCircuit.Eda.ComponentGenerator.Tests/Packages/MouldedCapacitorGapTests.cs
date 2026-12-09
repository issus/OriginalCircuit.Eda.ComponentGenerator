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
/// KYOCERA AVX TCJ case N (TDS-PTNO-0027 Rev 19 p.176): 2.05 long, terminations 0.5 +0.30/−0.20,
/// and S min 0.85 between them. L − 2 × S max stacks to 0.25, so the IPC lands meet under the body;
/// the stated gap <c>G</c> gives lands with room between them.
/// </summary>
public class MouldedCapacitorGapTests
{
    private static PackageDefinition CaseN(Dimension? gap = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("moulded-capacitor", new()
        {
            ["L"] = Dimension.Tolerance(2.05, 0.2), ["W"] = Dimension.Tolerance(1.3, 0.2), ["H"] = new Dimension(null, null, 1.0),
            ["F"] = Dimension.Tolerance(1.0, 0.2), ["S"] = new Dimension(0.3, 0.5, 0.8),
        }, """{ "dielectric": "tantalum" }""");
        if (gap is Dimension g)
        {
            p.Dims["G"] = g;
        }

        return p;
    }

    private static double Gap(PackageDefinition p, FootprintVariant variant)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find(p.Family)!.Describe(p, issues)!;
        Footprint f = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == variant);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Pad one = f.Pads.Single(x => x.Designator == "1"), two = f.Pads.Single(x => x.Designator == "2");
        return Math.Round(two.Centre.X - (two.Width / 2) - (one.Centre.X + (one.Width / 2)), 3);
    }

    [Fact]
    public void Without_G_the_tolerance_stack_closes_the_lands_to_the_minimum_spacing()
    {
        Assert.Equal(0.2, Gap(CaseN(), FootprintVariant.IpcNominal), 3);
    }

    [Fact]
    public void The_stated_gap_replaces_the_stack()
    {
        // Smin 0.85, Smax 0.25 + RMS(0.4, 0.5, 0.5) = 1.062: N's G = 1.062 − 2 × 0.15 − RSS(0.212, 0.1, 0.05) = 0.52, rounded down.
        double n = Gap(CaseN(new Dimension(0.85, null, null)), FootprintVariant.IpcNominal);
        Assert.Equal(0.4, n, 3);
        Assert.True(Gap(CaseN(new Dimension(0.85, null, null)), FootprintVariant.IpcLeast) > n);
    }

    [Fact]
    public void A_stated_gap_no_larger_than_the_stack_changes_nothing()
    {
        var issues = new IssueList();
        PackageFamilies.Find("moulded-capacitor")!.Describe(CaseN(new Dimension(0.2, null, null)), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "package.dims.G");
        Assert.Equal(0.2, Gap(CaseN(new Dimension(0.2, null, null)), FootprintVariant.IpcNominal), 3);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(1.9)]
    public void A_gap_outside_the_body_is_refused(double min)
    {
        var issues = new IssueList();
        PackageFamilies.Find("moulded-capacitor")!.Describe(CaseN(new Dimension(min, null, null)), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.G");
    }

    [Fact]
    public void The_body_colour_paints_a_tantalum_moulding()
    {
        // Vishay TMCP: MnO2 tantalum in black epoxy.
        PackageDefinition p = CaseN();
        string yellow = BodyGenerator.Generate(p, "X", new IssueList())!.StepText;
        p.Body = new BodyOptions { Colour = "#1C1C1C" };
        string black = BodyGenerator.Generate(p, "X", new IssueList())!.StepText;
        Assert.Contains("0.847", yellow, StringComparison.Ordinal);
        Assert.DoesNotContain("0.847", black, StringComparison.Ordinal);
    }
}
