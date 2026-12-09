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
/// SOT-89-5 (Diodes SOT89-5, DS37274 Rev 5 p.17; Nisshinbo PE-SOT-89-5): leads 1-2-3 down the left,
/// pin 2 one piece with the tab, and leads 4 and 5 on the tab side either side of a narrower tab,
/// opposite leads 3 and 1. Tolerances here are illustrative round the drawing's typical values.
/// </summary>
public class Sot895Tests
{
    private static PackageDefinition Sot895(string parameters = """{ "tabSideLeads": true }""", bool stub = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("sot-89", new()
        {
            ["D"] = Dimension.Tolerance(4.5, 0.1), ["E1"] = Dimension.Tolerance(2.5, 0.1), ["E"] = Dimension.Tolerance(4.1, 0.15), ["A"] = new Dimension(null, null, 1.6),
            ["e"] = 1.5, ["b"] = Dimension.Tolerance(0.48, 0.04), ["b1"] = Dimension.Tolerance(0.56, 0.06), ["b2"] = Dimension.Tolerance(1.733, 0.1),
            ["L"] = Dimension.Tolerance(0.8, 0.1),
        }, parameters);
        if (stub)
        {
            p.Dims["L2"] = Dimension.Tolerance(0.59, 0.1);
        }

        return p;
    }

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("sot-89")!.Describe(p, issues), issues);
    }

    private static IReadOnlyList<(Footprint Footprint, IssueList Issues)> Footprints(PackageDefinition p)
    {
        (PackageGeometry? g, _) = Describe(p);
        return [.. new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost }.Select(v =>
        {
            var issues = new IssueList();
            Footprint f = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == v);
            return (f, issues);
        })];
    }

    [Fact]
    public void Leads_4_and_5_stand_opposite_3_and_1()
    {
        (Footprint f, IssueList issues) = Footprints(Sot895())[1];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Pad Single(string n, bool right) => f.Pads.Single(p => p.Designator == n && (p.Centre.X > 0) == right && p.Height < 1);
        Pad one = Single("1", false), three = Single("3", false), four = Single("4", true), five = Single("5", true);
        Assert.Equal(1.5, one.Centre.Y, 3);
        Assert.Equal(-1.5, three.Centre.Y, 3);
        Assert.Equal(-1.5, four.Centre.Y, 3);
        Assert.Equal(1.5, five.Centre.Y, 3);
        Assert.Equal(-one.Centre.X, five.Centre.X, 3);
        Assert.Equal(one.Width, five.Width, 3);
        Assert.Equal(one.Height, five.Height, 3);
    }

    [Fact]
    public void The_tab_land_keeps_the_minimum_gap_from_leads_4_and_5()
    {
        foreach ((Footprint f, IssueList issues) in Footprints(Sot895()))
        {
            Assert.DoesNotContain(issues.All, i => i.Severity >= IssueSeverity.Warning);
            Pad tab = f.Pads.Where(p => p.Designator == "2").MaxBy(p => p.Centre.X)!;
            foreach (Pad lead in f.Pads.Where(p => p.Designator is "4" or "5"))
            {
                double gap = Math.Abs(lead.Centre.Y - tab.Centre.Y) - (lead.Height / 2) - (tab.Height / 2);
                Assert.True(gap >= 0.2 - 1e-6, $"{f.Variant}: pad {lead.Designator} is {gap:0.###} from the tab land");
            }
        }
    }

    [Fact]
    public void The_tab_stands_out_L2_not_to_E()
    {
        PackageGeometry g = Describe(Sot895()).Geometry!;
        LeadRow tab = g.Rows.Single(r => r.IsTab);
        Assert.Equal(1.25 + 0.59, tab.TipDistance.Nominal, 3);
        Assert.Equal(1.25 + 0.8, g.Rows.Single(r => r.Side == PackageSide.Right && !r.IsTab).TipDistance.Nominal, 3);
    }

    [Theory]
    [InlineData("""{ "tabSideLeads": true, "leads": 5 }""", true, "package.params.tabSideLeads")]
    [InlineData("""{ }""", true, "package.dims.L2")]
    public void Bad_definitions_are_refused(string parameters, bool stub, string path)
    {
        Assert.Contains(Describe(Sot895(parameters, stub)).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_plain_SOT_89_is_unchanged()
    {
        PackageGeometry g = Describe(Sot895("""{ }""", stub: false)).Geometry!;
        Assert.Equal(2, g.Rows.Count);
    }

    [Fact]
    public void The_body_has_five_leads_and_a_rounded_tab_stub()
    {
        PackageDefinition p = Sot895();
        p.Dims["c"] = 0.38;
        p.Dims["R"] = 0.2;
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4", "5"], body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(body.Notes, n => n.Contains("tab protrusion", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(0.9)]
    public void A_tab_radius_must_fit_the_tab(double radius)
    {
        PackageDefinition p = Sot895();
        p.Dims["R"] = radius;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.R");
    }
}
