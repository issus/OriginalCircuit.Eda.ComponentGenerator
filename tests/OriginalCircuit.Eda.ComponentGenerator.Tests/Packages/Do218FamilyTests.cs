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
/// DO-218 (request 20261214-2140), on Vishay's DO-218AC drawing (doc 98229 p.5): the heat sink
/// set in from the left end and wider than the moulding, the J lead folded under the right end.
/// </summary>
public class Do218FamilyTests
{
    private static PackageDefinition Sm8s(string? parameters = null) => PackageFamilyTests.Package("do-218", new()
    {
        ["E"] = Dimension.Range(13.3, 13.7), ["D"] = Dimension.Range(8.3, 8.7), ["A"] = Dimension.Range(4.7, 5.0),
        ["H"] = Dimension.Range(15.0, 16.0), ["D2"] = Dimension.Range(9.5, 10.5), ["E2"] = Dimension.Range(8.7, 9.3),
        ["E3"] = Dimension.Range(9.7, 10.3), ["b"] = Dimension.Range(2.4, 3.0), ["L"] = Dimension.Range(1.5, 2.5), ["A1"] = 0.1,
    }, parameters);

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("do-218")!.Describe(p, issues), issues);
    }

    [Fact]
    public void The_lead_is_a_j_lead_on_the_right_and_the_heat_sink_a_tab_on_the_left()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Sm8s());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        LeadRow lead = g!.Rows.Single(r => r.Side == PackageSide.Right), sink = g.Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(LeadType.JLead, lead.LeadType);
        Assert.Equal("1", lead.Leads.Single().Designator);
        Assert.Equal(8.75, lead.TipDistance.Nominal, 6);   // H − E/2
        Assert.True(sink.IsTab);
        Assert.Equal("2", sink.Leads.Single().Designator);
        Assert.Equal(5.75, sink.TipDistance.Nominal, 6);   // E/2 − (E3 − E2)
        Assert.Equal(10.0, sink.TerminalWidth.Nominal, 6); // D2, wider than the moulding
        Assert.False(g.Polarised);
    }

    [Fact]
    public void The_lands_cover_the_heat_sink_and_the_lead_foot_and_keep_apart()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Sm8s());
        foreach (Footprint f in FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint))
        {
            Pad lead = f.Pads.Single(p => p.Designator == "1"), sink = f.Pads.Single(p => p.Designator == "2");
            Assert.True(sink.Bounds.Min.X < -5.75 && sink.Bounds.Max.X > 3.25, $"{f.Variant}: the heat sink land {sink.Bounds} doesn't cover the heat sink (-5.75 to 3.25)");
            Assert.True(sink.Height > 10.0, $"{f.Variant}: the heat sink land is {sink.Height} high");
            Assert.True(lead.Bounds.Min.X < 6.75 && lead.Bounds.Max.X > 8.75, $"{f.Variant}: the lead land {lead.Bounds} doesn't cover the foot (6.75 to 8.75)");
            Assert.True(lead.Bounds.Min.X - sink.Bounds.Max.X >= 0.2 - 1e-9, $"{f.Variant}: the lands are {lead.Bounds.Min.X - sink.Bounds.Max.X} apart");
        }

        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Theory]
    [InlineData("""{ "polarised": true, "cathode": "heatsink" }""", "2")]
    [InlineData("""{ "polarised": true, "cathode": "lead" }""", "1")]
    public void A_polarised_part_marks_its_cathode(string parameters, string cathode)
    {
        (PackageGeometry? g, IssueList issues) = Describe(Sm8s(parameters));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(g!.Polarised);
        Assert.Equal(cathode, g.PolarityDesignator);

        // The silkscreen's bold bar is at the cathode's end.
        Footprint n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        double bold = n.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().Max(l => l.Width);
        FootprintLine bar = n.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().First(l => l.Width == bold && Math.Abs(l.Start.X - l.End.X) < 1e-9);
        Assert.Equal(cathode == "1", bar.Start.X > 0);
    }

    [Fact]
    public void A_bidirectional_part_has_no_polarity_marks()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Sm8s());
        Footprint n = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        Assert.Single(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintLine>().Select(l => l.Width).Distinct());
        Assert.Empty(n.On(FootprintLayer.TopSilkscreen).OfType<FootprintArc>());
    }

    [Theory]
    [InlineData("H", 13.0, "package.dims.H")]
    [InlineData("E3", 14.0, "package.dims.E3")]
    [InlineData("E2", 10.5, "package.dims.E3")]
    [InlineData("L", 6.0, "package.dims.L")]
    [InlineData("b", 9.0, "package.dims.b")]
    public void Impossible_dimensions_are_refused(string name, double value, string path)
    {
        PackageDefinition p = Sm8s();
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Theory]
    [InlineData("""{ "polarised": true }""")]
    [InlineData("""{ "cathode": "lead" }""")]
    public void The_cathode_goes_with_polarised(string parameters) =>
        Assert.Contains(Describe(Sm8s(parameters)).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.cathode");

    [Fact]
    public void The_body_puts_the_lead_on_pad_1_and_the_heat_sink_on_pad_2()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Sm8s(), "DO-218AC", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(body.Terminals, t => t.Name == "1" && t.X > 6.75);
        Assert.Contains(body.Terminals, t => t.Name == "2" && t.X < 0);

        // The ears stand out of the moulding's sides, and the lead out of its end.
        Assert.Contains("DO-218AC", body.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_polarised_body_carries_a_band_at_the_cathode()
    {
        string plain = BodyGenerator.Generate(Sm8s(), "X", new IssueList())!.StepText;
        string lead = BodyGenerator.Generate(Sm8s("""{ "polarised": true, "cathode": "lead" }"""), "X", new IssueList())!.StepText;
        string sink = BodyGenerator.Generate(Sm8s("""{ "polarised": true, "cathode": "heatsink" }"""), "X", new IssueList())!.StepText;
        Assert.NotEqual(plain, lead);
        Assert.NotEqual(lead, sink);
    }
}
