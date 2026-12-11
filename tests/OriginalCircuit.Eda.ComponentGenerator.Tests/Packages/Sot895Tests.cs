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

    /// <summary>
    /// Nisshinbo SOT-89-5 (PE-SOT-89-5-180326 p.1; request 20261211-0600): leads 1-3 stand out
    /// 1.0 ± 0.2, leads 4 and 5 on the tab side 0.85, over E = 4.35 ± 0.1.
    /// </summary>
    private static PackageDefinition Nisshinbo()
    {
        PackageDefinition p = PackageFamilyTests.Package("sot-89", new()
        {
            ["D"] = Dimension.Tolerance(4.5, 0.1), ["E1"] = Dimension.Tolerance(2.5, 0.1), ["E"] = Dimension.Tolerance(4.35, 0.1), ["A"] = Dimension.Tolerance(1.5, 0.1),
            ["e"] = 1.5, ["b"] = Dimension.Tolerance(0.42, 0.1), ["b1"] = Dimension.Tolerance(0.47, 0.1), ["b2"] = Dimension.Tolerance(1.6, 0.2),
            ["c"] = Dimension.Tolerance(0.4, 0.1), ["L"] = Dimension.Tolerance(1.0, 0.2), ["L3"] = 0.85, ["b3"] = Dimension.Tolerance(0.4, 0.3),
        }, """{ "tabSideLeads": true }""");
        return p;
    }

    [Fact]
    public void Each_side_stands_out_its_own_length_over_the_span_E()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Nisshinbo());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        LeadRow left = g!.Rows.Single(r => r.Side == PackageSide.Left);
        LeadRow right = g.Rows.Single(r => r.Side == PackageSide.Right && !r.IsTab);
        LeadRow tab = g.Rows.Single(r => r.IsTab);

        // Half E, moved 0.075 towards the longer leads: 2.25 and 2.1, each with half E's tolerance,
        // so each row's span (twice its tip) has E's ± 0.1, not E1 + 2L's 4.0 to 5.0.
        Assert.Equal(2.25, left.TipDistance.Nominal, 6);
        Assert.Equal(0.1, left.TipDistance.Max - left.TipDistance.Min, 6);
        Assert.Equal(2.1, right.TipDistance.Nominal, 6);
        Assert.Equal(0.1, right.TipDistance.Max - right.TipDistance.Min, 6);
        Assert.Equal(0.85, right.TerminalLength.Nominal, 6);
        Assert.Equal(1.0, left.TerminalLength.Nominal, 6);

        // The tab runs out to the tab-side leads' tips (L2 defaults to L3).
        Assert.Equal(1.25 + 0.85, tab.TipDistance.Nominal, 6);
    }

    [Fact]
    public void The_tab_side_lands_are_sized_for_their_shorter_leads()
    {
        (Footprint f, IssueList issues) = Footprints(Nisshinbo())[1];
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Pad one = f.Pads.Single(p => p.Designator == "1"), five = f.Pads.Single(p => p.Designator == "5");

        // Each land reaches past its own lead tips, less far under the body than E1 + 2L's
        // tolerance stack made them (N was 2.5 long, 0.85 under the body).
        Assert.True(one.Bounds.Min.X < -2.25 && five.Bounds.Max.X > 2.1);
        Assert.True(one.Bounds.Max.X < -1.25 + 0.85 - 0.1, $"pad 1 reaches {one.Bounds.Max.X} under the body");
        Assert.True(one.Width < 2.5 - 0.1, $"pad 1 is {one.Width} long");
        Assert.True(five.Width < one.Width, $"pad 5 is {five.Width} long, pad 1 {one.Width}");
    }

    [Theory]
    [InlineData("L3", 0.85, """{ }""")]
    [InlineData("b3", 2.0, """{ "tabSideLeads": true }""")]
    [InlineData("b3", 0.0, """{ "tabSideLeads": true }""")]
    public void A_wrong_tab_side_stand_out_or_stub_width_is_refused(string name, double value, string parameters)
    {
        PackageDefinition p = Sot895(parameters, stub: parameters.Contains("tabSide", StringComparison.Ordinal));
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{name}");
    }

    [Fact]
    public void The_body_takes_the_shorter_tab_side_leads_and_the_tab_stub()
    {
        // The template used L for the tab-side leads too and refused 1.0 > E − E1 − L (0.85).
        PackageDefinition p = Nisshinbo();
        p.Dims["R"] = 0.1;
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4", "5"], body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(body.Notes, n => n.Contains("tab protrusion", StringComparison.Ordinal));
    }

    [Fact]
    public void The_tab_radius_must_fit_the_stub()
    {
        PackageDefinition p = Nisshinbo();
        p.Dims["R"] = 0.3;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.R");
    }
}
