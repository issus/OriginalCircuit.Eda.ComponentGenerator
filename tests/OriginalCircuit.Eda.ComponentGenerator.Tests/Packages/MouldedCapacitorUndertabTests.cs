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
/// KYOCERA AVX TCT case U (TDS-PTNO-0048 Rev 8 p.1): 1.0 +0.2 long, undertab plates 0.35 ±0.1 under
/// the body only. Table 3-8 (bottom-only) lands, not Table 3-11's fillet up the ends.
/// </summary>
public class MouldedCapacitorUndertabTests
{
    private static PackageDefinition CaseU(string terminations = "bottom-only")
    {
        PackageDefinition p = PackageFamilyTests.Package("moulded-capacitor", new()
        {
            ["L"] = new Dimension(1.0, 1.0, 1.2), ["W"] = new Dimension(0.5, 0.5, 0.7), ["H"] = new Dimension(null, null, 0.55),
            ["F"] = Dimension.Tolerance(0.35, 0.1), ["S"] = Dimension.Tolerance(0.35, 0.1), ["c"] = 0.05,
        }, $$"""{ "terminations": "{{terminations}}" }""");
        return p;
    }

    private static (PackageGeometry Geometry, Footprint Nominal) Generate(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find(p.Family)!.Describe(p, issues)!;
        Footprint f = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (g, f);
    }

    private static double Span(Footprint f) => Math.Round(f.Pads.Max(p => p.Centre.X + (p.Width / 2)) - f.Pads.Min(p => p.Centre.X - (p.Width / 2)), 3);

    [Fact]
    public void Undertab_plates_take_the_bottom_only_lands()
    {
        (PackageGeometry g, Footprint undertab) = Generate(CaseU());
        Assert.All(g.Rows, r => Assert.Equal(LeadType.BottomOnly, r.LeadType));
        (PackageGeometry w, Footprint wrap) = Generate(CaseU("wraparound"));
        Assert.All(w.Rows, r => Assert.Equal(LeadType.InwardL, r.LeadType));

        // Table 3-11 N: Z 2.4. Table 3-8 N: Z = 1.0 + 2 × 0.35 + RSS(0.2, 0.1, 0.05) = 1.929, to 2.0.
        Assert.Equal(2.4, Span(wrap), 3);
        Assert.Equal(2.0, Span(undertab), 3);
    }

    [Fact]
    public void The_body_has_plates_under_it_only()
    {
        var issues = new IssueList();
        BodyResult undertab = Assert.IsType<BodyResult>(BodyGenerator.Generate(CaseU(), "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        string wrap = BodyGenerator.Generate(CaseU("wraparound"), "X", new IssueList())!.StepText;
        Assert.NotEqual(wrap, undertab.StepText);
        Assert.Equal(2, undertab.Terminals.Count);
    }

    [Fact]
    public void A_plate_as_thick_as_half_the_part_is_refused()
    {
        PackageDefinition p = CaseU();
        p.Dims["c"] = 0.3;
        var issues = new IssueList();
        PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.c");
    }
}
