using System.Text.Json.Nodes;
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
        GenerationResult result = await GenerateAsync(PowerPak(pinout: null));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0].joins" && i.Message.Contains("Lead 5", StringComparison.Ordinal));

        GenerationResult named = await GenerateAsync(PowerPak());
        Assert.True(named.Success, string.Join("\n", named.Issues));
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
    public async Task An_off_centre_pad_s_body_is_reported_as_lacking_it()
    {
        GenerationResult result = await GenerateAsync(Pqfn(Drain(), Source()));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains("the body has no exposed pads on its underside", System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content), StringComparison.Ordinal);
    }

    private static async Task<GenerationResult> GenerateAsync(PackageDefinition package)
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["package"] = JsonNode.Parse(System.Text.Json.JsonSerializer.Serialize(package, DefinitionJson.Options)),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
        };
        definition["package"]!["name"] = "DFN";
        return await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
    }
}
