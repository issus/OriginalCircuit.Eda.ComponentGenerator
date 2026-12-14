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
/// The flat-lead family (request 20261212-2230): Diodes PowerDI5 (DS39577 Rev.3-2 p.4; PowerDI-5
/// Package Information Rev.2026-02-06): a 5.37 × 3.966 moulding, two anode leads 0.89 wide at
/// pitch 1.84 on one side, a 1.78 cathode tab on the other, each standing out 0.57 with 0.85 of
/// exposed underside, and the tab one piece with a 3.55 × 3.05 exposed pad at x 0.63.
/// </summary>
public class FlatLeadFamilyTests
{
    private static Dictionary<string, Dimension> Dims() => new()
    {
        ["D"] = new Dimension(3.90, 3.966, 4.05), ["E1"] = new Dimension(5.27, 5.37, 5.47), ["E"] = new Dimension(6.40, 6.51, 6.60),
        ["A"] = new Dimension(1.05, 1.10, 1.15), ["c"] = new Dimension(0.33, 0.381, 0.43),
    };

    /// <summary>PowerDI5 with its terminals placed: the cathode tab is pin 1, on the right.</summary>
    internal static PackageDefinition PowerDi5()
    {
        PackageDefinition p = PackageFamilyTests.Package("flat-lead", Dims(), """{ "draft": 10 }""");
        TerminalDefinition T(TerminalSide side, double offset, string number, Dimension width) => new()
        {
            Side = side, Offset = offset, Number = number, Width = width, Length = new Dimension(0.75, 0.85, 0.95),
        };
        p.Terminals =
        [
            T(TerminalSide.Right, 0, "1", new Dimension(1.70, 1.78, 1.88)),
            T(TerminalSide.Left, 0.92, "2", new Dimension(0.80, 0.89, 0.99)),
            T(TerminalSide.Left, -0.92, "3", new Dimension(0.80, 0.89, 0.99)),
        ];
        p.ExposedPads = [new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(3.55), Height = Dimension.Exact(3.05), X = 0.63, Joins = ["1"] }];
        p.Pinout = new() { ["1"] = "K", ["2"] = "A", ["3"] = "A", ["4"] = "K" };
        return p;
    }

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("flat-lead")!.Describe(p, issues), issues);
    }

    [Fact]
    public void PowerDI5_has_flat_lug_leads_standing_out_of_its_moulding()
    {
        (PackageGeometry? g, IssueList issues) = Describe(PowerDi5());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(5.37, g!.BodyRect.Width, 6);
        Assert.Equal(3.966, g.BodyRect.Height, 6);
        Assert.All(g.Rows, r => Assert.Equal(LeadType.FlatLug, r.LeadType));
        Assert.All(g.Rows, r => Assert.Equal(3.255, r.TipDistance.Nominal, 6));
        Assert.Equal(["1", "2", "3"], g.AllLeads.Select(x => x.Lead.Designator).Order(StringComparer.Ordinal));
        ExposedPad pad = Assert.Single(g.ExposedPads);
        Assert.Equal("4", pad.Designator);
        Assert.Equal(["1"], pad.Joins);
        Assert.Equal(0.63, pad.Centre.X, 6);
    }

    [Fact]
    public void The_lands_reach_beyond_the_leads_and_in_under_the_moulding_and_the_outlines_follow_it()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("flat-lead")!.Describe(PowerDi5(), issues)!;
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            Pad anode = f.Pads.Single(p => p.Designator == "2");
            Assert.True(anode.Bounds.Min.X < -3.255, $"{f.Variant}: the toe stops at {anode.Bounds.Min.X}");
            Assert.True(anode.Bounds.Max.X > -2.685, $"{f.Variant}: the heel stops at {anode.Bounds.Max.X}, short of the moulding");
            Rect2 assembly = Rect2.Bounding(f.On(FootprintLayer.TopAssembly).OfType<FootprintLine>().SelectMany(l => new[] { l.Start, l.End }));
            Assert.Equal(5.37, assembly.Width, 3);
        }
    }

    [Fact]
    public void The_body_draws_the_moulding_leads_and_joined_pad()
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(PowerDi5(), "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(body is not null, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4"], body!.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(1.10, body.Height, 2);
        Assert.DoesNotContain(body.Notes, n => n.StartsWith("simplified", StringComparison.Ordinal));
        BodyTerminal tab = body.Terminals.First(t => t.Name == "1");
        Assert.True(tab.X > 2.685, $"the tab's contact is at {tab.X}");
        Assert.All(body.Terminals.Where(t => t.Name is "2" or "3"), t => Assert.True(t.X < -2.685, $"anode {t.Name}'s contact is at {t.X}"));
    }

    /// <summary>
    /// A TOLL (MCC MCTL300N10Y, library part 1539; request 20261214-1040), as the STEP library's
    /// example: the gate and seven sources on the left at 1.20, the drain tab on the right, one piece
    /// with a long off-centre drain pad (6.95 of underside from the tab's tip: 0.89 out, 0.30 of L,
    /// 5.76 of pad).
    /// </summary>
    private static PackageDefinition Toll(List<LeadCombDefinition>? combs)
    {
        PackageDefinition p = PackageFamilyTests.Package("flat-lead", new()
        {
            ["D"] = new Dimension(10.28, 10.38, 10.48), ["E1"] = new Dimension(9.80, 9.90, 10.00), ["E"] = new Dimension(11.48, 11.68, 11.88),
            ["A"] = new Dimension(2.20, 2.30, 2.40), ["c"] = 0.50, ["L"] = new Dimension(1.09, 1.19, 1.29),
            ["e"] = 1.20, ["b"] = new Dimension(0.70, 0.80, 0.90), ["b2"] = new Dimension(7.90, 8.00, 8.10),
        }, """{ "leftLeads": 8, "rightLeads": 1, "draft": 8 }""");
        p.ExposedPads = [new ExposedPadDefinition { Number = "10", Width = Dimension.Exact(5.76), Height = Dimension.Exact(8.00), X = 1.77, Joins = ["9"] }];
        p.Body = combs is null ? null : new BodyOptions { LeadCombs = combs };
        return p;
    }

    [Fact]
    public void A_toll_s_source_comb_joins_its_leads_in_the_body()
    {
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(Toll(null), "X", issues)!;
        BodyResult comb = BodyGenerator.Generate(Toll([new LeadCombDefinition { Pins = ["2", "3", "4", "5", "6", "7", "8"], Length = 0.45 }]), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain("'comb", plain.StepText, StringComparison.Ordinal);
        Assert.Contains("'comb 2-3'", comb.StepText, StringComparison.Ordinal);
        Assert.Contains("'comb 7-8'", comb.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("'comb 1-2'", comb.StepText, StringComparison.Ordinal);

        // Each lead keeps its own pad: the IPC lands are one a lead, and the tab joins the pad.
        (PackageGeometry? g, IssueList read) = Describe(Toll(null));
        Assert.False(read.HasErrors, string.Join("; ", read.All));
        Assert.Equal(9, g!.AllLeads.Count());
    }

    [Theory]
    [InlineData(new[] { "2" }, 0.45, "package.body.leadCombs[0].pins")]
    [InlineData(new[] { "2", "3" }, 0.0, "package.body.leadCombs[0].length")]
    [InlineData(new[] { "2", "12" }, 0.45, "package")]
    [InlineData(new[] { "1", "9" }, 0.45, "package")]
    public void A_bad_comb_is_refused(string[] pins, double length, string path)
    {
        var issues = new IssueList();
        BodyGenerator.Generate(Toll([new LeadCombDefinition { Pins = [.. pins], Length = length }]), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    /// <summary>
    /// An Infineon PG-HSOF-8-1 (Z8B00169619; library part 1606, request 20261214-1140), as the STEP
    /// library's example: 0.60 of stand-out and 1.80 of underside from each tip (L), so the leads run
    /// 1.20 in under the moulding; the source slots end L4 = 1.15 from the tips, so the comb lies 0.55
    /// to 1.20 inside the moulding's side.
    /// </summary>
    private static PackageDefinition Hsof(List<LeadCombDefinition>? combs)
    {
        PackageDefinition p = PackageFamilyTests.Package("flat-lead", new()
        {
            ["D"] = new Dimension(10.28, 10.38, 10.48), ["E1"] = new Dimension(9.80, 9.90, 10.00), ["E"] = new Dimension(11.00, 11.10, 11.20),
            ["A"] = new Dimension(2.20, 2.30, 2.40), ["c"] = 0.50, ["L"] = new Dimension(1.70, 1.80, 1.90),
            ["e"] = 1.20, ["b"] = new Dimension(0.70, 0.80, 0.90), ["b2"] = new Dimension(7.90, 8.00, 8.10),
        }, """{ "leftLeads": 8, "rightLeads": 1, "draft": 8 }""");
        p.ExposedPads = [new ExposedPadDefinition { Number = "10", Width = Dimension.Exact(6.75), Height = Dimension.Exact(8.00), X = 0.375, Joins = ["9"] }];
        p.Body = combs is null ? null : new BodyOptions { LeadCombs = combs };
        return p;
    }

    [Fact]
    public void An_hsof_s_source_comb_lies_under_the_moulding_beyond_the_slots()
    {
        var issues = new IssueList();
        string[] sources = ["2", "3", "4", "5", "6", "7", "8"];
        BodyResult under = BodyGenerator.Generate(Hsof([new LeadCombDefinition { Pins = [.. sources], SlotLength = 1.15 }]), "X", issues)!;
        BodyResult outside = BodyGenerator.Generate(Hsof([new LeadCombDefinition { Pins = [.. sources], Length = 0.3 }]), "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains("'comb 2-3'", under.StepText, StringComparison.Ordinal);
        Assert.Contains("'comb 7-8'", under.StepText, StringComparison.Ordinal);
        Assert.NotEqual(outside.StepText, under.StepText);
    }

    [Theory]
    [InlineData(null, 0.0, "package.body.leadCombs[0].slotLength")] // slotLength 0
    [InlineData(null, -1.0, "package.body.leadCombs[0].slotLength")]
    [InlineData(0.0, 1.15, "package.body.leadCombs[0].length")]
    [InlineData(null, 2.0, "package")] // the slots would end past the leads' inner ends (0.60 + 1.20 from the tips)
    public void A_bad_comb_under_the_moulding_is_refused(double? length, double slotLength, string path)
    {
        var issues = new IssueList();
        BodyGenerator.Generate(Hsof([new LeadCombDefinition { Pins = ["2", "3", "4"], Length = length, SlotLength = slotLength }]), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_comb_outside_the_moulding_needs_its_length()
    {
        var issues = new IssueList();
        BodyGenerator.Generate(Hsof([new LeadCombDefinition { Pins = ["2", "3"] }]), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.leadCombs[0].length");
    }

    [Fact]
    public void The_body_marks_pin_1_only_when_asked()
    {
        // Most flat-lead drawings show no mark (request 20261214-2230); onsemi DFNW5 (CASE 507BD;
        // request 20261214-1130) shows a dot, given by pin1Dot.
        var issues = new IssueList();
        BodyResult plain = BodyGenerator.Generate(PowerDi5(), "X", issues)!;
        PackageDefinition markedPackage = PowerDi5();
        markedPackage.Body = new BodyOptions { Pin1Dot = true };
        BodyResult marked = BodyGenerator.Generate(markedPackage, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(marked.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
        Assert.DoesNotContain(plain.Notes, n => n.StartsWith("assumed pin-1 mark diameter", StringComparison.Ordinal));
        Assert.NotEqual(plain.StepText, marked.StepText);
    }

    [Fact]
    public void A_diode_s_band_goes_on_its_cathode_lead_listed_first()
    {
        // PowerDI5's cathode tab is pin 1, listed first: the band marks it.
        var issues = new IssueList();
        PackageDefinition banded = PowerDi5();
        banded.Body = new BodyOptions { Pin1Band = true };
        Assert.NotNull(BodyGenerator.Generate(banded, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));

        // Listed anode first, the mark would sit at the anode end: refused.
        PackageDefinition anodeFirst = PowerDi5();
        anodeFirst.Terminals = [anodeFirst.Terminals![1], anodeFirst.Terminals[0], anodeFirst.Terminals[2]];
        anodeFirst.Body = new BodyOptions { Pin1Dot = true };
        var refused = new IssueList();
        BodyGenerator.Generate(anodeFirst, "X", refused);
        Assert.Contains(refused.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.pin1Dot" && i.Message.Contains("list the cathode", StringComparison.Ordinal));
    }

    [Fact]
    public void Uniform_rows_number_down_the_left_and_up_the_right()
    {
        Dictionary<string, Dimension> dims = Dims();
        dims["e"] = 1.84;
        dims["b"] = new Dimension(0.80, 0.89, 0.99);
        dims["b2"] = new Dimension(1.70, 1.78, 1.88);
        dims["L"] = new Dimension(0.75, 0.85, 0.95);
        (PackageGeometry? g, IssueList issues) = Describe(PackageFamilyTests.Package("flat-lead", dims, """{ "leftLeads": 2, "rightLeads": 1 }"""));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        var leads = g!.AllLeads.ToDictionary(x => x.Lead.Designator);
        Assert.Equal((PackageSide.Left, 0.92), (leads["1"].Row.Side, leads["1"].Lead.Offset));
        Assert.Equal((PackageSide.Left, -0.92), (leads["2"].Row.Side, leads["2"].Lead.Offset));
        Assert.Equal((PackageSide.Right, 0.0), (leads["3"].Row.Side, leads["3"].Lead.Offset));
        Assert.Equal(1.78, (leads["3"].Lead.Width ?? leads["3"].Row.TerminalWidth).Nominal, 6);
    }

    [Theory]
    [InlineData("E", "package.dims.E")]
    [InlineData("short", "package.terminals[1].length")]
    [InlineData("top", "package.terminals[0].side")]
    public void Wrong_inputs_are_refused(string what, string path)
    {
        PackageDefinition p = PowerDi5();
        switch (what)
        {
            case "E": p.Dims["E"] = 5.3; break;
            case "short": p.Terminals![1].Length = Dimension.Tolerance(0.40, 0.05); break;
            case "top": p.Terminals![0].Side = TerminalSide.Top; break;
        }

        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    /// <summary>Diodes' suggested pad layout (DS39577 p.4): two anode lands, one cathode land over the tab and the pad.</summary>
    internal static ManufacturerLandPattern DiodesLands() => new()
    {
        Shape = PadShapeName.Rect,
        Pads =
        [
            new ManufacturerPad { Number = "2", X = -2.862, Y = 0.92, Width = 1.40, Height = 1.39 },
            new ManufacturerPad { Number = "3", X = -2.862, Y = -0.92, Width = 1.40, Height = 1.39 },
            new ManufacturerPad { Numbers = ["4", "1"], X = 1.12, Y = 0, Width = 4.86, Height = 3.36, ExposedPad = true },
        ],
    };

    [Fact]
    public void One_manufacturer_land_can_carry_several_pad_numbers()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("flat-lead")!.Describe(PowerDi5(), issues)!;
        Footprint m = FootprintGenerator.Generate(g, "X", DiodesLands(), Rotation.None, new StyleProfile(), issues)
            .Single(r => r.Footprint.Variant == FootprintVariant.Manufacturer).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4"], m.Pads.Select(p => p.Designator).Order(StringComparer.Ordinal));
        Pad cathode = m.Pads.Single(p => p.Designator == "4"), tab = m.Pads.Single(p => p.Designator == "1");
        Assert.Equal((cathode.Centre, cathode.Width, cathode.Height), (tab.Centre, tab.Width, tab.Height));
        Assert.False(tab.PasteEnabled);
    }

    [Theory]
    [InlineData(new[] { "4" }, "")]
    [InlineData(new[] { "4", "4" }, "")]
    [InlineData(new[] { "4", "1" }, "1")]
    public void Wrong_land_numbers_are_refused(string[] numbers, string number)
    {
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "Diodes", PartNumber = "X" },
            Package = new PackageDefinition { Family = "flat-lead" },
            LandPatterns = new LandPatternsDefinition { Manufacturer = new ManufacturerLandPattern { Pads = [new ManufacturerPad { Number = number, Numbers = [.. numbers], Width = 1, Height = 1 }] } },
        };
        var issues = new IssueList();
        DefinitionValidator.Validate(definition, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.StartsWith("landPatterns.manufacturer.pads[0].number", StringComparison.Ordinal));
    }

    [Fact]
    public void Pieces_of_one_pin_keep_no_spacing_between_their_lands()
    {
        // PowerDI5's cathode pad with a strip of the same pin along its far side (TO-277A's tie bar;
        // request 20261214-2110): both are pad 4, touching, and joined through the tab, lead 1.
        PackageDefinition p = PowerDi5();
        p.ExposedPads!.Add(new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(0.25), Height = Dimension.Exact(3.6), X = 2.53 });
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Footprint n = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint).Single(f => f.Variant == FootprintVariant.IpcNominal);
        List<Pad> pieces = [.. n.Pads.Where(x => x.Designator == "4")];
        Assert.Equal(2, pieces.Count);
        Pad strip = pieces.Single(x => x.Width < 1);
        Assert.Equal(0.25, strip.Width, 6);
        Assert.Equal(3.6, strip.Height, 6);
    }

    [Fact]
    public void An_exposed_pad_can_t_take_a_lead_s_number()
    {
        PackageDefinition p = PowerDi5();
        p.ExposedPads!.Add(new ExposedPadDefinition { Number = "2", Width = Dimension.Exact(0.25), Height = Dimension.Exact(1.0), X = 2.53 });
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[1].number");
    }

    [Fact]
    public void A_tab_may_stand_out_of_the_moulding_s_sides_as_a_lead_frame_ear()
    {
        // The tie-bar strip's ears out through the long sides (TO-277A; request 20261214-2110).
        PackageDefinition p = PowerDi5();
        double halfD = p.Dims["D"].Nominal / 2;
        // From the pad's top edge (1.525) to 0.2 out of the moulding.
        p.ExposedPads![0].Tabs = [new PadTabDefinition { Width = Dimension.Exact(0.4), Height = Dimension.Exact(halfD - 1.525 + 0.2), X = 0.63, Y = (1.525 + halfD + 0.2) / 2 }];
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(g!.ExposedPads[0].Tabs[0].Max.Y > halfD);

        // The body draws the ear out of the side wall, one piece with the pad (terminal 4).
        var bodyIssues = new IssueList();
        BodyResult body = BodyGenerator.Generate(p, "X", bodyIssues)!;
        Assert.False(bodyIssues.HasErrors, string.Join("; ", bodyIssues.All));
        Assert.DoesNotContain(bodyIssues.All, i => i.Severity == IssueSeverity.Warning && i.Path.StartsWith("package.exposedPads", StringComparison.Ordinal));
        Assert.NotEqual(BodyGenerator.Generate(PowerDi5(), "X", new IssueList())!.StepText, body.StepText);
        Assert.Contains(body.Terminals, t => t.Name == "4");
    }

    [Fact]
    public void A_pad_can_t_reach_past_the_lead_tips()
    {
        PackageDefinition p = PowerDi5();
        p.ExposedPads![0].X = p.Dims["E"].Nominal / 2;
        Assert.Contains(Describe(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0]");
    }

    [Fact]
    public void Touching_pieces_of_one_pin_are_one_piece_in_the_body()
    {
        PackageDefinition p = PowerDi5();
        p.ExposedPads!.Add(new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(0.25), Height = Dimension.Exact(3.6), X = 2.53 });
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path.StartsWith("package.exposedPads", StringComparison.Ordinal));
        Assert.Contains("'pad'", body.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("'pad 2'", body.StepText, StringComparison.Ordinal);
        Assert.Single(body.Terminals, t => t.Name == "4");
    }

    [Fact]
    public void Apart_pads_are_pieces_of_their_own_numbered_in_order()
    {
        PackageDefinition p = PowerDi5();
        p.ExposedPads![0] = new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(2.0), Height = Dimension.Exact(3.05), X = 1.405, Joins = ["1"] };
        p.ExposedPads.Add(new ExposedPadDefinition { Number = "5", Width = Dimension.Exact(0.6), Height = Dimension.Exact(1.0), X = -1.2 });
        p.Pinout!["5"] = "NC";
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains("'pad 2'", body.StepText, StringComparison.Ordinal);
        Assert.Contains(body.Terminals, t => t.Name == "4" && t.X > 0);
        Assert.Contains(body.Terminals, t => t.Name == "5" && t.X < 0);
    }

    [Fact]
    public void Overlapping_pieces_of_one_pin_lay_no_paste_opening_on_another()
    {
        // A tie bar overlapping the heat sink's far edge (TO-277A; request 20261214-2150).
        PackageDefinition p = PowerDi5();
        p.ExposedPads!.Add(new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(0.6), Height = Dimension.Exact(3.6), X = 2.2 });
        (PackageGeometry? g, IssueList issues) = Describe(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        foreach (Footprint f in FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues).Select(r => r.Footprint))
        {
            List<Rect2> openings = [.. f.On(FootprintLayer.TopPaste).OfType<FootprintPolygon>().Select(x => Rect2.Bounding(x.Points))];
            Assert.NotEmpty(openings);
            for (int i = 0; i < openings.Count; i++)
            {
                for (int j = i + 1; j < openings.Count; j++)
                {
                    bool overlap = Math.Min(openings[i].Max.X, openings[j].Max.X) - Math.Max(openings[i].Min.X, openings[j].Min.X) > 1e-6
                        && Math.Min(openings[i].Max.Y, openings[j].Max.Y) - Math.Max(openings[i].Min.Y, openings[j].Min.Y) > 1e-6;
                    Assert.False(overlap, $"{f.Variant}: paste openings {openings[i]} and {openings[j]} overlap");
                }
            }
        }

        Assert.Contains(issues.All, i => i.Message.Contains("paste opening(s) dropped", StringComparison.Ordinal));
    }
}
