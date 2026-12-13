using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// power-tab with the leads' length from the body (L1) in place of the overall length H, a lead
/// exit height (A2) and a tab end width (b4): the LTC 5-lead DD-Pak, LTC DWG 05-08-1461 Rev F
/// (request 20261211-0620). Inch values from the drawing, in mm.
/// </summary>
public class PowerTabLeadLengthTests
{
    private static PackageDefinition DdPak()
    {
        PackageDefinition p = PackageFamilyTests.Package("power-tab", new()
        {
            ["D"] = Dimension.Range(8.382, 9.398), ["E"] = Dimension.Range(9.906, 10.541), ["A"] = Dimension.Range(4.191, 4.572),
            ["e"] = 1.702, ["b"] = Dimension.Range(0.711, 0.965), ["c"] = Dimension.Range(0.330, 0.584), ["L"] = Dimension.Tolerance(1.270, 0.305),
            ["b3"] = 7.620, ["c2"] = Dimension.Range(1.143, 1.397), ["L3"] = 1.524, ["D1"] = Dimension.Tolerance(7.696, 0.1),
            ["L1"] = new Dimension(3.124, 3.632, 3.937),
        }, """{ "leads": 5, "tabPin": "6", "kind": "TO-263" }""");
        return p;
    }

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("power-tab")!.Describe(p, issues), issues);
    }

    [Fact]
    public void The_lead_tips_are_L1_from_the_body_with_half_D_tolerance()
    {
        (PackageGeometry? g, IssueList issues) = Describe(DdPak());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Dimension tip = g!.Rows.Single(r => r.Side == PackageSide.Left).TipDistance;

        // D/2 + L1: 4.445 + 3.632, from 4.191 + 3.124 to 4.699 + 3.937.
        Assert.Equal(8.077, tip.Nominal, 6);
        Assert.Equal(7.315, tip.Min, 6);
        Assert.Equal(8.636, tip.Max, 6);
    }

    private static PackageDefinition Lfpak56(bool withL3 = false, bool withH = true, bool withL1 = true)
    {
        // Nexperia LFPAK56 (SOT669; request 20261214-1030): the leads from the body (1.05) and H
        // overall, but no tab stand-out. Values as the STEP library's LFPAK example.
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Range(4.45, 4.75), ["E"] = Dimension.Range(4.95, 5.25), ["A"] = Dimension.Range(0.95, 1.10),
            ["e"] = 1.27, ["b"] = Dimension.Range(0.35, 0.50), ["c"] = 0.22, ["L"] = Dimension.Range(0.45, 0.75),
            ["b3"] = 3.60, ["D1"] = Dimension.Range(3.55, 3.85),
        };
        if (withH)
        {
            dims["H"] = Dimension.Range(5.90, 6.20);
        }

        if (withL1)
        {
            dims["L1"] = Dimension.Range(0.95, 1.15);
        }

        if (withL3)
        {
            dims["L3"] = 0.40;
        }

        return PackageFamilyTests.Package("power-tab", dims, """{ "leads": 4, "tabPin": "5", "kind": "LFPAK56" }""");
    }

    [Fact]
    public void Given_H_and_L1_the_tab_stands_out_what_is_left()
    {
        (PackageGeometry? g, IssueList issues) = Describe(Lfpak56());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Dimension tab = g!.Rows.Single(r => r.IsTab).TipDistance;
        Dimension leads = g.Rows.Single(r => r.Side == PackageSide.Left).TipDistance;

        // L3 = 6.05 - 4.60 - 1.05 = 0.40: the tab's tip 2.70 from the centre, the leads' 3.35.
        Assert.Equal(2.70, tab.Nominal, 6);
        Assert.Equal(3.35, leads.Nominal, 6);
        Assert.Equal(6.05, tab.Nominal + leads.Nominal, 6);
        Assert.Contains(g.Notes, n => n.Contains("H − D − L1 = 0.4", StringComparison.Ordinal));

        // The tip carries H's tolerance and the leads', D's once: 5.90 - (2.375 + 1.15) to 6.20 - (2.225 + 0.95).
        Assert.Equal(2.375, tab.Min, 6);
        Assert.Equal(3.025, tab.Max, 6);

        BodyResult? body = BodyGenerator.Generate(Lfpak56(), "X", issues);
        Assert.NotNull(body);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Fact]
    public void An_lfpak_body_takes_tab_slots_and_a_pin_1_dimple()
    {
        // Nexperia LFPAK56 (request 20261214-1030): three 0.56 x 0.85 slots through the mounting
        // base and a dimple at pin 1, as the STEP library's LFPAK example.
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Lfpak56(), "X", issues)!;
        PackageDefinition p = Lfpak56();
        p.Body = new BodyOptions
        {
            Pin1Dot = true,
            TabSlots = [.. new[] { -1.27, 0, 1.27 }.Select(y => new TabSlotDefinition { X = 2.12, Y = y, Width = 0.56, Height = 0.85, CornerRadius = 0.15 })],
        };
        BodyResult slotted = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain.StepText, slotted.StepText);
        Assert.DoesNotContain(plain.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
        Assert.Contains(slotted.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(3.5, 0.0, null, "package")] // off the tab: the template refuses it
    [InlineData(2.12, 0.0, 0.5, "package.body.tabSlots[0].cornerRadius")]
    public void A_bad_tab_slot_is_refused(double x, double y, double? radius, string path)
    {
        PackageDefinition p = Lfpak56();
        p.Body = new BodyOptions { TabSlots = [new TabSlotDefinition { X = x, Y = y, Width = 0.56, Height = 0.85, CornerRadius = radius }] };
        var issues = new IssueList();
        BodyGenerator.Generate(p, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Only_a_power_tab_takes_tab_slots()
    {
        PackageDefinition chip = PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(4.0, 0.1), ["E"] = Dimension.Tolerance(4.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        }, """{ "nd": 6, "ne": 6 }""");
        chip.Body = new BodyOptions { TabSlots = [new TabSlotDefinition { Width = 0.1, Height = 0.1 }] };
        var issues = new IssueList();
        BodyGenerator.Generate(chip, "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.tabSlots");
    }

    [Theory]
    [InlineData(true, true, true, "package.dims.L1")]
    [InlineData(false, false, true, "package.dims.L3")]
    [InlineData(false, true, false, "package.dims.L3")]
    public void The_length_is_given_by_two_of_H_L1_and_L3(bool withL3, bool withH, bool withL1, string path)
    {
        (_, IssueList issues) = Describe(Lfpak56(withL3, withH, withL1));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Theory]
    [InlineData(0, 1.67, false)]
    [InlineData(-0.1, 1.67, true)]
    [InlineData(0, 0, true)]
    public void The_tab_may_stand_flush_at_its_least(double min, double max, bool refused)
    {
        // TO-263-5L, L3 0 to 1.67 (Taiwan Semiconductor TS2596; request 20261214-1070).
        PackageDefinition p = DdPak();
        p.Dims["L3"] = Dimension.Range(min, max);
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.Equal(refused, issues.All.Any(i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L3"));
        Assert.Equal(refused, g is null);
    }

    [Fact]
    public void H_and_L1_are_one_or_the_other()
    {
        PackageDefinition both = DdPak();
        both.Dims["H"] = Dimension.Range(13.538, 14.351);
        Assert.Contains(Describe(both).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L1");

        PackageDefinition neither = DdPak();
        neither.Dims.Remove("L1");
        Assert.Contains(Describe(neither).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.H");
    }

    [Theory]
    [InlineData("A2", 4.6)]
    [InlineData("A2", 0.0)]
    [InlineData("b4", 8.0)]
    [InlineData("b4", 0.0)]
    public void An_exit_height_or_tab_end_out_of_range_is_refused(string name, double value)
    {
        PackageDefinition p = DdPak();
        p.Dims[name] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{name}");
    }

    [Fact]
    public void The_body_builds_from_L1_with_the_leads_leaving_at_A2()
    {
        PackageDefinition p = DdPak();
        p.Dims["A2"] = Dimension.Range(2.413, 2.921);
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4", "5", "6"], body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.DoesNotContain(body.Notes, n => n.Contains("exit height", StringComparison.Ordinal));
    }

    [Fact]
    public void The_body_chamfers_the_tab_end_to_b4()
    {
        PackageDefinition p = DdPak();
        p.Dims["b4"] = 6.502;
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(body.Notes, n => n.Contains("tab chamfer angle", StringComparison.Ordinal));
    }

    [Fact]
    public void A_chamfer_longer_than_the_tab_stands_out_is_refused()
    {
        PackageDefinition p = DdPak();
        p.Dims["L3"] = 0.1;
        p.Dims["b4"] = 5.0;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.b4");
    }

    private static PackageDefinition Dpak(string parameters = """{ "leads": 3, "cutLead": 2 }""") =>
        PackageFamilyTests.Package("power-tab", new()
        {
            ["D"] = Dimension.Range(5.97, 6.22), ["E"] = Dimension.Range(6.35, 6.73), ["H"] = Dimension.Range(9.4, 10.4), ["A"] = Dimension.Range(2.18, 2.38),
            ["e"] = 2.285, ["b"] = Dimension.Range(0.64, 0.89), ["L"] = Dimension.Range(0.9, 1.5),
            ["b3"] = Dimension.Range(5.21, 5.46), ["L3"] = Dimension.Range(0.89, 1.27), ["D1"] = Dimension.Range(4.95, 5.46),
        }, parameters);

    [Fact]
    public void L2_sets_a_cut_lead_s_stub_length()
    {
        // ST D2PAK type A (DS0422 Table 23; request 20261211-2215): L2 1.30-1.75.
        PackageDefinition p = Dpak();
        p.Dims["L2"] = Dimension.Range(1.30, 1.75);
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(body.Notes, n => n.Contains("stub length", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "leads": 3 }""", 1.5)]
    [InlineData("""{ "leads": 3, "cutLead": 2 }""", 0.0)]
    [InlineData("""{ "leads": 3, "cutLead": 2 }""", 5.0)]
    public void A_stub_length_without_a_cut_lead_or_out_of_range_is_refused(string parameters, double value)
    {
        PackageDefinition p = Dpak(parameters);
        p.Dims["L2"] = value;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L2");
    }

    [Fact]
    public void E2_widens_the_tab_plate_beyond_its_exposed_underside()
    {
        // TI KTT (request 20261211-2215): the tab leaves the body about its full width; b3 is the
        // exposed underside only and still sizes the land.
        PackageDefinition p = DdPak();
        p.Dims["E2"] = 9.8;
        p.Dims["b4"] = 8.0;
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(7.62, g!.Rows.Single(r => r.IsTab).TerminalWidth.Nominal, 6);

        var bodyIssues = new IssueList();
        Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", bodyIssues));
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
    }

    [Theory]
    [InlineData(7.0)]
    [InlineData(11.0)]
    public void A_plate_narrower_than_b3_or_wider_than_the_body_is_refused(double width)
    {
        PackageDefinition p = DdPak();
        p.Dims["E2"] = width;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.E2");
    }
}
