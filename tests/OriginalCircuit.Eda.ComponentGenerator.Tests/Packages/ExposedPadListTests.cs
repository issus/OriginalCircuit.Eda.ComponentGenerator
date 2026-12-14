using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>The package's exposedPads list: off-centre, several, and lead-joined exposed pads (power MOSFET DFNs).</summary>
public class ExposedPadListTests
{
    private static readonly FootprintStyle Style = new();

    /// <summary>Infineon PQFN 2 × 2 (IRLHS6242): six terminals, an off-centre drain pad and a source strip.</summary>
    private static PackageDefinition Pqfn(params ExposedPadDefinition[] pads)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(2.0, 0.1), ["A"] = Dimension.Tolerance(0.9, 0.1),
            ["e"] = 0.65, ["b"] = Dimension.Tolerance(0.30, 0.05), ["L"] = Dimension.Tolerance(0.25, 0.05),
        }, """{ "pinsPerSide": 3 }""");
        p.ExposedPads = [.. pads];
        return p;
    }

    private static ExposedPadDefinition Drain() => new() { Width = Dimension.Tolerance(1.20, 0.05), Height = Dimension.Tolerance(1.00, 0.05), Y = 0.28, Chamfer = 0.15 };

    private static ExposedPadDefinition Source() => new() { Width = Dimension.Tolerance(0.785, 0.05), Height = Dimension.Tolerance(0.23, 0.05), Y = -0.735 };

    /// <summary>Vishay PowerPAK 1212-8 (SI7106DN) in outline: eight terminals, the drain paddle off centre toward leads 5–8 and one piece with them.</summary>
    private static PackageDefinition PowerPak(string? pinout = """{ "1": "S", "2": "S", "3": "S", "4": "G", "5": "D", "6": "D", "7": "D", "8": "D", "9": "D" }""")
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(3.30, 0.1), ["E"] = Dimension.Tolerance(3.30, 0.1), ["A"] = Dimension.Tolerance(0.97, 0.07),
            ["e"] = 0.65, ["b"] = Dimension.Tolerance(0.30, 0.05), ["L"] = Dimension.Tolerance(0.40, 0.1),
        }, """{ "pinsPerSide": 4 }""");
        p.ExposedPads = [new ExposedPadDefinition { Width = Dimension.Tolerance(1.60, 0.05), Height = Dimension.Tolerance(2.11, 0.05), X = 0.44, Joins = ["5", "6", "7", "8"] }];
        p.Pinout = pinout is null ? null : System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(pinout);
        return p;
    }

    private static LandPattern Nominal(PackageGeometry g, IssueList? issues = null) =>
        LandPatterns.FromIpc(g, IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, Style, IpcDataSet.Ipc7351_2005, issues ?? new IssueList()), Style, issues);

    [Fact]
    public void Listed_pads_are_numbered_after_the_leads_and_keep_their_offsets()
    {
        PackageGeometry g = PackageFamilyTests.Describe(Pqfn(Drain(), Source()));
        Assert.Equal(["7", "8"], g.ExposedPads.Select(p => p.Designator));
        Assert.Equal(new Vec2(0, 0.28), g.ExposedPads[0].Centre);
        Assert.Equal(0.15, g.ExposedPads[0].Chamfer, 6);
        Assert.Equal(PadCorner.TopLeft, g.ExposedPads[0].ChamferCorner);
        Assert.Equal(0.785, g.ExposedPads[1].Width.Nominal, 6);
    }

    [Fact]
    public void Each_listed_pad_gets_its_own_land_clear_of_the_leads_and_of_each_other()
    {
        LandPattern lands = Nominal(PackageFamilyTests.Describe(Pqfn(Drain(), Source())));
        Pad drain = lands.Pads.Single(p => p.Designator == "7"), source = lands.Pads.Single(p => p.Designator == "8");
        Assert.Equal(0.28, drain.Centre.Y, 6);
        Assert.Equal(1.00, drain.Height, 6);
        Assert.Equal(-0.735, source.Centre.Y, 6);
        foreach (Pad pad in new[] { drain, source })
        {
            foreach (Pad other in lands.Pads.Where(p => !ReferenceEquals(p, pad)))
            {
                Assert.False(pad.Bounds.Inflate(Style.MinExposedPadSpacing - 1e-6).Overlaps(other.Bounds), $"pad {pad.Designator} is within {Style.MinExposedPadSpacing} of pad {other.Designator}");
            }
        }
    }

    [Fact]
    public void A_pad_too_close_to_an_earlier_one_is_cut_back_from_it()
    {
        // A second pad 0.1 below the drain pad: it gives way, the drain pad keeps its size.
        var close = new ExposedPadDefinition { Width = Dimension.Exact(0.4), Height = Dimension.Exact(0.4), Y = 0.28 - 0.5 - 0.1 - 0.2 };
        LandPattern lands = Nominal(PackageFamilyTests.Describe(Pqfn(Drain(), close)));
        Pad drain = lands.Pads.Single(p => p.Designator == "7"), second = lands.Pads.Single(p => p.Designator == "8");
        Assert.Equal(1.00, drain.Height, 6);
        Assert.Equal(0.3, second.Height, 6);
        Assert.Equal(drain.Bounds.Min.Y - Style.MinExposedPadSpacing, second.Bounds.Max.Y, 6);
    }

    [Fact]
    public void Joined_lead_lands_run_in_to_meet_the_pad_and_the_pad_keeps_its_size()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(PowerPak());
        LandPattern lands = Nominal(g, issues);
        Pad drain = lands.Pads.Single(p => p.Designator == "9");
        Assert.Equal(1.60, drain.Width, 6);
        Assert.Equal(2.11, drain.Height, 6);
        foreach (string lead in new[] { "5", "6", "7", "8" })
        {
            Pad land = lands.Pads.Single(p => p.Designator == lead);
            Assert.True(land.Bounds.Overlaps(drain.Bounds), $"lead {lead}'s land meets the drain pad");
            Assert.True(land.Bounds.Min.X <= drain.Bounds.Max.X - 0.05 + 1e-9, $"lead {lead}'s land overlaps the drain pad by at least 0.05");
        }

        // The source and gate leads keep clear of it.
        foreach (string lead in new[] { "1", "2", "3", "4" })
        {
            Assert.False(lands.Pads.Single(p => p.Designator == lead).Bounds.Inflate(Style.MinExposedPadSpacing - 1e-6).Overlaps(drain.Bounds));
        }

        Assert.Contains(issues.All, i => i.Message.Contains("leads 5, 6, 7, 8 run in to join exposed pad 9", StringComparison.Ordinal));
    }

    [Fact]
    public void A_joined_land_short_of_the_pad_is_run_in_to_overlap_it()
    {
        // The paddle 0.2 off centre ends at x = 1.0; the IPC lands' heels are at 1.075, so they
        // run in to 1.0 - 0.05, and their toes stay put.
        PackageDefinition p = PowerPak();
        p.ExposedPads![0].X = 0.2;
        PackageGeometry g = PackageFamilyTests.Describe(p);
        PackageDefinition bare = PowerPak(pinout: null);
        bare.ExposedPads = null;
        LandPattern plain = Nominal(PackageFamilyTests.Describe(bare));
        LandPattern lands = Nominal(g);
        foreach (string lead in new[] { "5", "6", "7", "8" })
        {
            Pad before = plain.Pads.Single(x => x.Designator == lead), after = lands.Pads.Single(x => x.Designator == lead);
            Assert.Equal(0.95, after.Bounds.Min.X, 6);
            Assert.Equal(before.Bounds.Max.X, after.Bounds.Max.X, 6);
            Assert.Equal(before.Height, after.Height, 6);
        }
    }

    [Fact]
    public async Task Joined_leads_named_differently_from_their_pad_are_refused()
    {
        // Where the profile keeps a pad per number (by default they are one pad, so nothing shorts).
        var each = new StyleProfile();
        each.Footprint.OnePadPerLand = false;
        GenerationResult result = await GenerateAsync(PowerPak(pinout: null), profile: each);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0].joins" && i.Message.Contains("Lead 5", StringComparison.Ordinal));

        GenerationResult named = await GenerateAsync(PowerPak());
        Assert.True(named.Success, string.Join("\n", named.Issues));
    }

    private static JsonArray PowerPakPins(string paddle) => new(
        new JsonObject { ["number"] = "1", ["name"] = "S", ["role"] = "ground" }, new JsonObject { ["number"] = "2", ["name"] = "S", ["role"] = "ground" },
        new JsonObject { ["number"] = "3", ["name"] = "S", ["role"] = "ground" }, new JsonObject { ["number"] = "4", ["name"] = "G", ["role"] = "signal.in" },
        new JsonObject { ["number"] = "5", ["name"] = "D", ["role"] = "power.in" }, new JsonObject { ["number"] = "6", ["name"] = "D", ["role"] = "power.in" },
        new JsonObject { ["number"] = "7", ["name"] = "D", ["role"] = "power.in" }, new JsonObject { ["number"] = "8", ["name"] = "D", ["role"] = "power.in" },
        new JsonObject { ["number"] = "9", ["name"] = paddle, ["role"] = "power.in" });

    [Fact]
    public async Task Joined_leads_keep_their_own_numbers_when_their_pins_are_one_net()
    {
        // Vishay PowerPAK MLP: VIN 7 and 8 with paddle 29, each keeping its number (request
        // 20261214-1000), where the profile keeps a pad per number. Pins of one name are one net, so
        // the copper shorts nothing.
        var each = new StyleProfile();
        each.Footprint.OnePadPerLand = false;
        GenerationResult result = await GenerateAsync(PowerPak(pinout: null), PowerPakPins("D"), each);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("pads 5, 6, 7, 8 and 9 are one piece of copper with their own numbers: wire their pins (D) to one net", report, StringComparison.Ordinal);

        GenerationResult apart = await GenerateAsync(PowerPak(pinout: null), PowerPakPins("PAD"), each);
        Assert.Contains(apart.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0].joins" && i.Message.Contains("same name", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Joined_leads_and_their_pad_are_one_pad_by_default()
    {
        // One pad per land (request 20261214-2200, the library's rule #1229): the paddle and the leads
        // it joins become pad 5, the lowest, and a symbol pin for each number is refused.
        PackageDefinition p = PowerPak(pinout: null);
        GenerationResult pads = await GenerateAsync(p);
        Assert.True(pads.Success, string.Join("\n", pads.Issues));
        string report = System.Text.Encoding.UTF8.GetString(pads.File(GeneratedFileKind.Report)!.Content);
        Assert.Contains("pads 6, 7, 8, 9 are one land with pad 5: one pad, numbered 5", report, StringComparison.Ordinal);

        GenerationResult pins = await GenerateAsync(PowerPak(pinout: null), PowerPakPins("D"));
        Assert.Contains(pins.Issues, i => i.Severity == IssueSeverity.Error && i.Message.Contains("6 (one land with pad 5)", StringComparison.Ordinal));
    }

    [Fact]
    public void A_joined_lead_runs_in_to_the_pad_s_nearest_tab()
    {
        // Vishay SiC453's GL arm (request 20261214-1000): the paddle sits back from the right row,
        // with a 0.2 wide tab running out toward lead 6. Its land meets the tab, not the paddle.
        PackageDefinition p = PowerPak(pinout: null);
        p.ExposedPads = [new ExposedPadDefinition
        {
            Width = Dimension.Tolerance(0.6, 0.05), Height = Dimension.Tolerance(0.6, 0.05), X = -0.3, Y = -0.6, Joins = ["6"],
            Tabs = [new PadTabDefinition { X = 0.6, Y = -0.325, Width = Dimension.Exact(1.2), Height = Dimension.Exact(0.2) }],
        }];
        var issues = new IssueList();
        LandPattern lands = Nominal(PackageFamilyTests.Describe(p), issues);
        Assert.DoesNotContain(issues.All, i => i.Message.Contains("does not face", StringComparison.Ordinal));
        Pad lead = lands.Pads.Single(x => x.Designator == "6");
        List<Pad> pieces = [.. lands.Pads.Where(x => x.Designator == "9")];
        Assert.Equal(2, pieces.Count);
        Assert.True(lead.Bounds.Overlaps(pieces[1].Bounds), "lead 6's land meets the tab");

        // It faces the paddle too, but runs only as far as the tab: the shorter run.
        Assert.True(lead.Bounds.Min.X > pieces[0].Bounds.Max.X + 0.5, $"lead 6's land runs to {lead.Bounds.Min.X}, past the tab to the paddle");
    }

    [Theory]
    [InlineData("both", "package.dims.D2")]
    [InlineData("outside", "package.exposedPads[0]")]
    [InlineData("unknown lead", "package.exposedPads[0].joins[0]")]
    [InlineData("clashing number", "package.exposedPads[0].number")]
    [InlineData("big chamfer", "package.exposedPads[0].chamfer")]
    public void Bad_lists_are_refused_by_path(string fault, string path)
    {
        ExposedPadDefinition pad = Drain();
        PackageDefinition p = Pqfn(pad);
        switch (fault)
        {
            case "both": p.Dims["D2"] = 1.0; p.Dims["E2"] = 1.0; break;
            case "outside": pad.X = 0.6; break;
            case "unknown lead": pad.Joins = ["9"]; break;
            case "clashing number": pad.Number = "3"; break;
            default: pad.Chamfer = 0.6; break;
        }

        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_family_without_exposed_pads_refuses_the_list()
    {
        PackageDefinition p = PackageFamilyTests.Package("sot-23", new()
        {
            ["D"] = Dimension.Range(2.8, 3.0), ["E1"] = Dimension.Range(1.5, 1.7), ["E"] = Dimension.Range(2.6, 3.0), ["A"] = 1.45,
            ["e"] = 0.95, ["b"] = Dimension.Range(0.3, 0.5), ["L"] = Dimension.Range(0.3, 0.6),
        }, """{ "pinsPerSide": 3 }""");
        p.ExposedPads = [Drain()];
        var issues = new IssueList();
        PackageFamilies.Find("sot-23")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads");
    }

    [Fact]
    public async Task One_centred_listed_pad_builds_the_same_body_as_D2_and_E2()
    {
        PackageDefinition listed = Pqfn(new ExposedPadDefinition { Width = Dimension.Tolerance(1.2, 0.05), Height = Dimension.Tolerance(1.0, 0.05) });
        PackageDefinition dims = Pqfn();
        dims.Dims["E2"] = Dimension.Tolerance(1.2, 0.05);
        dims.Dims["D2"] = Dimension.Tolerance(1.0, 0.05);
        GenerationResult a = await GenerateAsync(listed), b = await GenerateAsync(dims);
        Assert.True(a.Success, string.Join("\n", a.Issues));
        Assert.Equal(b.File(GeneratedFileKind.Step)!.Content, a.File(GeneratedFileKind.Step)!.Content);
    }

    [Fact]
    public async Task Off_centre_pads_are_drawn_on_the_body_where_the_footprint_has_them()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Pqfn(Drain(), Source()), "PQFN", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(body.Notes, n => n.Contains("exposed pad", StringComparison.Ordinal));
        // Pads are numbered on from the six terminals, in list order; the drain's chamfer moves its centroid a little.
        Assert.Equal(0.28, body.Terminals.Single(t => t.Name == "7").Y, 0.03);
        Assert.Equal(-0.735, body.Terminals.Single(t => t.Name == "8").Y, 0.001);

        // End to end, every body terminal's contact is on the footprint pad of its number.
        GenerationResult result = await GenerateAsync(Pqfn(Drain(), Source()));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void The_body_s_pads_carry_the_definition_s_numbers()
    {
        ExposedPadDefinition drain = Drain(), source = Source();
        drain.Number = "10";
        source.Number = "20";
        BodyResult body = BodyGenerator.Generate(Pqfn(drain, source), "PQFN", new IssueList())!;
        Assert.Equal(["1", "10", "2", "20", "3", "4", "5", "6"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void A_pad_joined_to_its_leads_is_drawn_one_piece_with_them()
    {
        // Diodes U-DFN2020-6 Type E (DMN2011UFDE): a drain band reaching out to leads 1, 2, 5 and 6.
        ExposedPadDefinition band = new() { Width = Dimension.Tolerance(1.50, 0.05), Height = Dimension.Tolerance(0.95, 0.05), Y = 0.325, Joins = ["1", "2", "5", "6"] };
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Pqfn(band), "UDFN", issues)!;
        Assert.DoesNotContain(issues.All, i => i.Severity != IssueSeverity.Info);
        Assert.Equal(0.325, body.Terminals.Single(t => t.Name == "7").Y, 0.001);
    }

    [Fact]
    public void A_pad_corner_may_be_shaped_once()
    {
        ExposedPadDefinition drain = Drain();
        drain.Corners = [new CornerDefinition { Corner = PadCorner.TopLeft, Shape = CornerShape.Round, Size = 0.1 }];
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(Pqfn(drain), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0].corners[0].corner");

        drain.Corners[0].Corner = PadCorner.BottomRight;
        BodyResult body = BodyGenerator.Generate(Pqfn(drain), "PQFN", issues = new IssueList())!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(body.Terminals, t => t.Name == "7");
    }

    [Fact]
    public void A_pad_the_template_refuses_is_left_off_the_body_with_a_warning()
    {
        // The PowerPAK paddle stops 0.01 short of leads 5-8, which it joins: the template wants it to reach them.
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(PowerPak(), "PPAK", issues)!;
        Assert.NotNull(body);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.exposedPads" && i.Message.Contains("without its exposed pads", StringComparison.Ordinal));
        Assert.Equal(8, body.Terminals.Count);
    }

    private static async Task<GenerationResult> GenerateAsync(PackageDefinition package, JsonArray? pins = null, StyleProfile? profile = null)
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = pins is null ? new JsonArray("pcblib", "step") : new JsonArray("schlib", "pcblib", "step"),
            ["pins"] = pins,
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["package"] = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(package, DefinitionJson.Options)),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        definition["package"]!["name"] = "DFN";
        return await new ComponentGenerator(profile).GenerateAsync(definition.ToJsonString());
    }

    /// <summary>
    /// Diodes PowerDI5 as a dfn (request 20261212-2230): the cathode tab (pin 1) on the right, 1.78 wide
    /// and 0.85 long, runs into the 3.55 × 3.05 pad at x 0.63, so their lands overlap; two anode
    /// leads on the left.
    /// </summary>
    private static PackageDefinition PowerDi5()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = new Dimension(3.90, 3.966, 4.05), ["E"] = new Dimension(6.40, 6.51, 6.60), ["A"] = new Dimension(1.05, 1.10, 1.15),
        });
        TerminalDefinition T(TerminalSide side, double offset, string number, double width) => new()
        {
            Side = side, Offset = offset, Number = number, Width = Dimension.Tolerance(width, 0.09), Length = Dimension.Tolerance(0.85, 0.1),
        };
        p.Terminals = [T(TerminalSide.Right, 0, "1", 1.78), T(TerminalSide.Left, 0.92, "2", 0.89), T(TerminalSide.Left, -0.92, "3", 0.89)];
        p.ExposedPads = [new ExposedPadDefinition { Number = "4", Width = Dimension.Exact(3.55), Height = Dimension.Exact(3.05), X = 0.63, Joins = ["1"] }];
        return p;
    }

    [Fact]
    public void A_wide_tab_s_land_that_overlaps_its_pad_is_joined_without_a_warning()
    {
        // Diodes PowerDI5 as a dfn (request 20261212-2230): the cathode tab, 1.78 wide and 0.85 long,
        // runs into the 3.55 × 3.05 pad at x 0.63, so their lands overlap. The tab's land is taller
        // than it is long.
        PackageDefinition p = PowerDi5();
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(p, issues);
        foreach (FootprintVariant v in new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost })
        {
            LandPatterns.FromIpc(g, IpcCalculator.Calculate(g, v, Style, IpcDataSet.Ipc7351_2005, issues), Style, issues);
        }

        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("does not face", StringComparison.Ordinal));
    }

    [Fact]
    public void The_assembly_chamfer_is_at_the_corner_nearest_pad_1()
    {
        // Pad 1 is the tab on the right at y 0: the top-right corner, as the silkscreen chamfer takes it.
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(PowerDi5(), issues);
        Footprint f = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues)[0].Footprint;
        FootprintLine chamfer = f.On(FootprintLayer.TopAssembly).OfType<FootprintLine>()
            .Single(l => Math.Abs(l.Start.X - l.End.X) > 1e-6 && Math.Abs(l.Start.Y - l.End.Y) > 1e-6);
        Assert.True(chamfer.Start.X > 0 && chamfer.End.X > 0 && chamfer.Start.Y > 0 && chamfer.End.Y > 0, $"{chamfer.Start} → {chamfer.End}");
    }
}
