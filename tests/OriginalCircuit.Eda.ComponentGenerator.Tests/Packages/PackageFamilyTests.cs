using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>Lead placement, numbering and IPC results for the leaded and no-lead families.</summary>
public class PackageFamilyTests
{
    internal static PackageDefinition Package(string family, Dictionary<string, Dimension> dims, string? parameters = null)
    {
        var p = new PackageDefinition { Family = family };
        foreach ((string k, Dimension v) in dims)
        {
            p.Dims[k] = v;
        }

        if (parameters is not null)
        {
            p.Params = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(parameters);
        }

        return p;
    }

    internal static PackageGeometry Describe(PackageDefinition p, IssueList? issues = null)
    {
        issues ??= new IssueList();
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("\n", issues.All));
        return g!;
    }

    /// <summary>Nexperia SOT108-1 (SO14), from its package outline.</summary>
    internal static PackageDefinition So14() => Package("soic", new()
    {
        ["D"] = new Dimension(8.55, 8.65, 8.75), ["E1"] = new Dimension(3.8, 3.9, 4.0), ["E"] = Dimension.Range(5.8, 6.2),
        ["A"] = new Dimension(null, null, 1.75), ["A1"] = Dimension.Range(0.1, 0.25), ["e"] = 1.27,
        ["b"] = Dimension.Range(0.31, 0.51), ["c"] = Dimension.Range(0.1, 0.25), ["L"] = Dimension.Range(0.4, 1.27),
    }, """{ "pinsPerSide": 7 }""");

    /// <summary>TI DBV0006A (SOT-23-6), from its package outline.</summary>
    internal static PackageDefinition Sot23_6(string? parameters = null) => Package("sot-23", new()
    {
        ["D"] = Dimension.Range(2.75, 3.05), ["E1"] = Dimension.Range(1.45, 1.75), ["E"] = Dimension.Range(2.6, 3.0),
        ["A"] = Dimension.Range(0.9, 1.45), ["A1"] = Dimension.Range(0, 0.15), ["e"] = 0.95,
        ["b"] = Dimension.Range(0.25, 0.5), ["L"] = Dimension.Range(0.3, 0.6),
    }, parameters ?? """{ "pinsPerSide": 3 }""");

    private static Vec2 Contact(PackageGeometry g, string designator)
    {
        (LeadRow row, Lead lead) = g.AllLeads.Single(x => x.Lead.Designator == designator);
        return row.TipCentre(lead, row.TipDistance.Nominal);
    }

    [Fact]
    public void Dual_row_is_numbered_down_the_left_and_up_the_right()
    {
        PackageGeometry g = Describe(So14());
        Assert.Equal(14, g.AllLeads.Count());
        Assert.Equal(new Vec2(-3.0, 3.81), Contact(g, "1"));
        Assert.Equal(new Vec2(-3.0, -3.81), Contact(g, "7"));
        Assert.Equal(new Vec2(3.0, -3.81), Contact(g, "8"));
        Assert.Equal(new Vec2(3.0, 3.81), Contact(g, "14"));
        Assert.Equal(3.9, g.BodyLength.Nominal, 9);
        Assert.Equal(8.65, g.BodyWidth.Nominal, 9);
    }

    [Fact]
    public void Omitted_places_leave_gaps_and_the_rest_are_numbered_in_order()
    {
        // SOT-23-5 (DBV0005A): the middle place on the right is empty; pins 4 and 5 are its bottom and top.
        PackageGeometry g = Describe(Sot23_6("""{ "pinsPerSide": 3, "omit": [5] }"""));
        Assert.Equal(5, g.AllLeads.Count());
        Assert.Equal(new Vec2(1.4, -0.95), Contact(g, "4"));
        Assert.Equal(new Vec2(1.4, 0.95), Contact(g, "5"));
    }

    [Fact]
    public void Omitted_places_outside_the_package_are_an_error()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("sot-23")!.Describe(Sot23_6("""{ "pinsPerSide": 3, "omit": [7] }"""), issues));
        Assert.Contains(issues.All, i => i.Path == "package.params.omit");
    }

    // SO14 (SOT108-1), IPC-7351 (2005) Table 3-2, density level B (nominal), F 0.10, P 0.05:
    //   L 5.8..6.2, T 0.4..1.27 (tolerance 0.87 > 0.5, so the normal heel goal applies although Smin ≤ E1max)
    //   Z = 5.8 + 2·0.35 + √(0.4² + F² + P²) = 6.915 → 7.0 (up, 0.2)
    //   Smin = 5.8 − 2.54 = 3.26; Stol = √(0.4² + 2·0.87²) = 1.2938; Smax = 4.5538
    //   G = 4.5538 − 2·0.35 − √(1.2938² + F² + P²) = 2.555 → 2.4 (down, 0.2)
    //   X = 0.31 + 2·0.03 + √(0.2² + F² + P²) = 0.599 → 0.6 (up, 0.05)
    [Fact]
    public void Soic_nominal_matches_hand_calculation()
    {
        IpcLandPattern p = IpcCalculator.Calculate(Describe(So14()), FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        foreach (RowLand row in p.Rows)
        {
            Assert.Equal(3.5, row.Outer, 9);

            // IPC-7351 puts the heel at G = 2.4, under the body; the land is clipped at the body's
            // smallest width, E1 min 3.8, since a gull-wing lead leaves the body at its side.
            Assert.Matches(@"G=[0-9.]+→2\.4; heel clipped", row.Explanation);
            Assert.Contains("heel clipped at the body edge (body 3.8 min): G 2.4→3.8", row.Explanation, StringComparison.Ordinal);
            Assert.Equal(1.9, row.Inner, 9);
            Assert.All(row.Widths.Values, w => Assert.Equal(0.6, w, 9));
            Assert.DoesNotContain("heel under body", row.Explanation, StringComparison.Ordinal);
        }
    }

    // SOT-23-6 (DBV0006A), Table 3-2 level B with note 1 (Smin 1.4 ≤ E1max 1.75, T tolerance 0.3 ≤ 0.5): JH = 0.15
    //   Z = 2.6 + 0.7 + √(0.4² + F² + P²) = 3.715 → 3.8
    //   Stol = √(0.4² + 2·0.3²) = 0.5831; Smax = 1.9831; G = 1.9831 − 0.3 − √(0.5831² + F² + P²) = 1.089 → 1.0
    //   X = 0.25 + 0.06 + √(0.25² + F² + P²) = 0.584 → 0.6
    [Fact]
    public void Sot23_uses_the_reduced_heel_when_the_leads_reach_under_the_body()
    {
        IpcLandPattern p = IpcCalculator.Calculate(Describe(Sot23_6()), FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        foreach (RowLand row in p.Rows)
        {
            Assert.Equal(1.9, row.Outer, 9);
            Assert.Contains("G=1.089→1", row.Explanation, StringComparison.Ordinal);

            // Clipped at the body edge (E1 min 1.45).
            Assert.Equal(0.725, row.Inner, 9);
            Assert.All(row.Widths.Values, w => Assert.Equal(0.6, w, 9));
            Assert.Contains("heel under body", row.Explanation, StringComparison.Ordinal);
        }
    }

    internal static PackageDefinition Qfp(int nd, int ne) => Package("qfp", new()
    {
        ["D"] = Dimension.Tolerance(9.0, 0.2), ["D1"] = Dimension.Tolerance(7.0, 0.1), ["E"] = Dimension.Tolerance(9.0, 0.2), ["E1"] = Dimension.Tolerance(7.0, 0.1),
        ["A"] = new Dimension(null, null, 1.6), ["e"] = 0.8, ["b"] = Dimension.Range(0.3, 0.45), ["L"] = Dimension.Range(0.45, 0.75),
    }, $$"""{ "nd": {{nd}}, "ne": {{ne}} }""");

    [Fact]
    public void Quad_is_numbered_counter_clockwise_from_the_top_of_the_left_side()
    {
        PackageGeometry g = Describe(Qfp(8, 8));
        Assert.Equal(32, g.AllLeads.Count());
        Assert.Equal(new Vec2(-4.5, 2.8), Contact(g, "1"));
        Assert.Equal(new Vec2(-4.5, -2.8), Contact(g, "8"));
        Assert.Equal(new Vec2(-2.8, -4.5), Contact(g, "9"));
        Assert.Equal(new Vec2(2.8, -4.5), Contact(g, "16"));
        Assert.Equal(new Vec2(4.5, -2.8), Contact(g, "17"));
        Assert.Equal(new Vec2(4.5, 2.8), Contact(g, "24"));
        Assert.Equal(new Vec2(2.8, 4.5), Contact(g, "25"));
        Assert.Equal(new Vec2(-2.8, 4.5), Contact(g, "32"));
    }

    [Fact]
    public void No_lead_exposed_pad_takes_the_next_number_or_the_given_one()
    {
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Tolerance(3, 0.05), ["E"] = Dimension.Tolerance(3, 0.05), ["A"] = new Dimension(null, null, 0.9), ["e"] = 0.5,
            ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5), ["D2"] = Dimension.Tolerance(1.7, 0.1), ["E2"] = Dimension.Tolerance(1.7, 0.1),
        };
        PackageGeometry g = Describe(Package("qfn", dims, """{ "nd": 4, "ne": 4 }"""));
        Assert.Equal("17", Assert.Single(g.ExposedPads).Designator);
        g = Describe(Package("qfn", dims, """{ "nd": 4, "ne": 4, "exposedPadNumber": "EP" }"""));
        Assert.Equal("EP", Assert.Single(g.ExposedPads).Designator);
    }

    [Fact]
    public void Exposed_pad_needs_both_dimensions()
    {
        var issues = new IssueList();
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Tolerance(3, 0.05), ["E"] = Dimension.Tolerance(3, 0.05), ["A"] = new Dimension(null, null, 0.9), ["e"] = 0.5,
            ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5), ["D2"] = Dimension.Tolerance(1.7, 0.1),
        };
        PackageFamilies.Find("dfn")!.Describe(Package("dfn", dims, """{ "pinsPerSide": 4 }"""), issues);
        Assert.Contains(issues.All, i => i.Path == "package.dims.E2" && i.Severity == IssueSeverity.Error);
    }

    [Fact]
    public void Quad_corner_lands_keep_the_minimum_spacing()
    {
        // A 0.4 mm pitch QFN whose IPC lands would meet at the corners: the heels are trimmed.
        var dims = new Dictionary<string, Dimension>
        {
            ["D"] = Dimension.Tolerance(3, 0), ["E"] = Dimension.Tolerance(3, 0), ["A"] = new Dimension(0.8, 0.85, 0.9), ["e"] = 0.4,
            ["b"] = new Dimension(0.15, 0.2, 0.25), ["L"] = new Dimension(0.35, 0.4, 0.45),
        };
        var issues = new IssueList();
        PackageGeometry g = Describe(Package("qfn", dims, """{ "nd": 5, "ne": 5 }"""));
        var style = new FootprintStyle();
        IpcLandPattern p = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, style, IpcDataSet.Ipc7351_2005, issues);
        LandPattern lands = LandPatterns.FromIpc(g, p, style, issues);
        Assert.Contains(issues.All, i => i.Message.Contains("trimmed at the heel", StringComparison.Ordinal));
        Pad pin1 = lands.Pads.Single(x => x.Designator == "1"), pin20 = lands.Pads.Single(x => x.Designator == "20");
        double gap = Math.Max(pin20.Bounds.Min.X - pin1.Bounds.Max.X, pin20.Bounds.Min.Y - pin1.Bounds.Max.Y);
        Assert.True(gap >= style.MinPadSpacing - 1e-9, $"corner gap {gap}");
    }

    [Fact]
    public void Sot223_tab_is_the_next_pin_on_the_right()
    {
        PackageGeometry g = Describe(Package("sot-223", new()
        {
            ["D"] = Dimension.Range(6.3, 6.7), ["E1"] = Dimension.Range(3.3, 3.7), ["E"] = Dimension.Range(6.7, 7.3), ["A"] = new Dimension(null, null, 1.8),
            ["e"] = 2.3, ["b"] = Dimension.Range(0.6, 0.8), ["b2"] = Dimension.Range(2.9, 3.1), ["L"] = Dimension.Range(0.75, 1.1),
        }, """{ "pinsPerSide": 3 }"""));
        LeadRow tab = g.Rows.Single(r => r.Side == PackageSide.Right);
        Assert.Equal("4", Assert.Single(tab.Leads).Designator);
        Assert.Equal(3.0, tab.TerminalWidth.Nominal, 9);
        Assert.Equal(new Vec2(-3.5, 2.3), Contact(g, "1"));
    }

    [Fact]
    public void Sot89_tab_carries_the_centre_lead_number()
    {
        PackageGeometry g = Describe(Package("sot-89", new()
        {
            ["D"] = Dimension.Range(4.4, 4.6), ["E1"] = Dimension.Range(2.4, 2.6), ["E"] = Dimension.Range(3.95, 4.25), ["A"] = Dimension.Range(1.4, 1.6),
            ["e"] = 1.5, ["b"] = Dimension.Range(0.36, 0.48), ["b1"] = Dimension.Range(0.44, 0.56), ["b2"] = Dimension.Range(1.62, 1.83), ["L"] = Dimension.Range(0.8, 1.2),
        }));
        LeadRow left = g.Rows.Single(r => r.Side == PackageSide.Left), tab = g.Rows.Single(r => r.Side == PackageSide.Right);
        Assert.True(tab.IsTab);
        Assert.Equal("2", Assert.Single(tab.Leads).Designator);
        Assert.Equal(0.5, left.Leads.Single(l => l.Designator == "2").Width!.Value.Nominal, 9);
        Assert.Equal(2.25, left.TipDistance.Nominal, 9);   // E1/2 + L
        Assert.Equal(1.85, tab.TipDistance.Nominal, 9);    // E − (E1/2 + L)

        // The tab land reaches in under the body, so its inner edge may pass the centre.
        IpcLandPattern p = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        Assert.True(p.Rows.Single(r => r.Row.IsTab).Inner < 0);
    }

    [Fact]
    public void Power_tab_cut_lead_has_no_land_and_the_tab_takes_its_number()
    {
        // Nexperia SOT428 (DPAK) style outline.
        PackageGeometry g = Describe(Package("power-tab", new()
        {
            ["D"] = Dimension.Range(5.97, 6.22), ["E"] = Dimension.Range(6.35, 6.73), ["H"] = Dimension.Range(9.4, 10.4), ["A"] = Dimension.Range(2.18, 2.38),
            ["e"] = 2.285, ["b"] = Dimension.Range(0.64, 0.89), ["L"] = Dimension.Range(0.9, 1.5),
            ["b3"] = Dimension.Range(5.21, 5.46), ["L3"] = Dimension.Range(0.89, 1.27), ["D1"] = Dimension.Range(4.95, 5.46),
        }, """{ "leads": 3, "cutLead": 2 }"""));
        Assert.Equal(["1", "3"], g.Rows.Single(r => r.Side == PackageSide.Left).Leads.Select(l => l.Designator));
        Assert.Equal("2", Assert.Single(g.Rows.Single(r => r.IsTab).Leads).Designator);
    }

    [Fact]
    public void Moulded_two_terminal_families_pick_their_ipc_tables()
    {
        var diode = new Dictionary<string, Dimension>
        {
            ["E1"] = Dimension.Range(2.55, 2.85), ["D"] = Dimension.Range(1.4, 1.8), ["E"] = Dimension.Range(3.55, 3.85), ["A"] = new Dimension(null, null, 1.1),
            ["b"] = Dimension.Range(0.5, 0.7), ["L"] = Dimension.Range(0.25, 0.4),
        };
        Assert.Equal(LeadType.GullWing, Describe(Package("sod", diode)).Rows[0].LeadType);
        Assert.Equal(LeadType.FlatLug, Describe(Package("sod", diode, """{ "form": "flat" }""")).Rows[0].LeadType);
        Assert.Equal(LeadType.InwardL, Describe(Package("do-214", diode)).Rows[0].LeadType);
        Assert.True(Describe(Package("sod", diode)).Polarised);

        PackageGeometry tant = Describe(Package("moulded-capacitor", new()
        {
            ["L"] = Dimension.Tolerance(3.5, 0.2), ["W"] = Dimension.Tolerance(2.8, 0.2), ["H"] = Dimension.Tolerance(1.9, 0.2),
            ["F"] = Dimension.Tolerance(2.2, 0.1), ["S"] = Dimension.Tolerance(0.8, 0.3),
        }));
        Assert.Equal(LeadType.InwardL, tant.Rows[0].LeadType);
        Assert.Equal("1", tant.Rows.Single(r => r.Side == PackageSide.Left).Leads[0].Designator);

        var melf = new Dictionary<string, Dimension> { ["L"] = Dimension.Range(3.3, 3.7), ["D"] = Dimension.Range(1.4, 1.6), ["T"] = Dimension.Range(0.25, 0.5) };
        Assert.False(Describe(Package("melf", melf)).Polarised);
        Assert.True(Describe(Package("melf", melf, """{ "polarised": true }""")).Polarised);
        Assert.Equal(LeadType.Melf, Describe(Package("melf", melf)).Rows[0].LeadType);
    }

    [Fact]
    public void Polarised_two_terminal_silk_has_a_bold_bar_at_the_pin1_end()
    {
        var diode = new Dictionary<string, Dimension>
        {
            ["E1"] = Dimension.Range(2.55, 2.85), ["D"] = Dimension.Range(1.4, 1.8), ["E"] = Dimension.Range(3.55, 3.85), ["A"] = new Dimension(null, null, 1.1),
            ["b"] = Dimension.Range(0.5, 0.7), ["L"] = Dimension.Range(0.25, 0.4),
        };
        PackageGeometry g = Describe(Package("sod", diode));
        var style = new FootprintStyle();
        IpcLandPattern p = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, style, IpcDataSet.Ipc7351_2005, new IssueList());
        LandPattern lands = LandPatterns.FromIpc(g, p, style);
        var silk = FootprintGraphics.Draw(g, lands.Pads, p.CourtyardExcess, style).Where(x => x.Layer == FootprintLayer.TopSilkscreen).ToList();
        var lines = silk.OfType<FootprintLine>().ToList();
        double minX = lines.Min(l => Math.Min(l.Start.X, l.End.X)), maxX = lines.Max(l => Math.Max(l.Start.X, l.End.X));
        // One unbroken bold line across the pin-1 (left) end, none across the right end, and no triangle.
        Assert.Single(lines, l => Math.Abs(l.Start.X - minX) < 1e-9 && Math.Abs(l.End.X - minX) < 1e-9 && l.Width == style.SilkscreenPolarityLineWidth);
        Assert.DoesNotContain(lines, l => Math.Abs(l.Start.X - maxX) < 1e-9 && Math.Abs(l.End.X - maxX) < 1e-9 && Math.Abs(l.Start.Y - l.End.Y) > 1);
        Assert.Empty(silk.OfType<FootprintPolygon>());
    }
}
