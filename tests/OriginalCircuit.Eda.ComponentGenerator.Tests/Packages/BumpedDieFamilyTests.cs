using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The die family: a bare die on bumps and solder bars placed one by one (request 20261214-1000).
/// EPC2215 (library part 1468; datasheet p.5 die outline, p.6 land pattern): a 4.60 × 1.60 die
/// 0.518 thick on six 0.275-wide bars 0.120 high, along Y, at x -2, -1, 0, 1, 2; the gate and the
/// first source share the left column.
/// </summary>
public class BumpedDieFamilyTests
{
    private static readonly (string Number, double X, double Y, double Length)[] Epc2215Bars =
    [
        ("1", -2.0, 0.5, 0.45), ("2", -2.0, -0.375, 0.70), ("3", -1.0, 0, 1.21),
        ("4", 0, 0, 1.45), ("5", 1.0, 0, 1.21), ("6", 2.0, 0, 1.45),
    ];

    private static JsonObject Epc2215(Action<JsonArray>? change = null)
    {
        var bumps = new JsonArray([.. Epc2215Bars.Select(b => (JsonNode)new JsonObject { ["number"] = b.Number, ["x"] = b.X, ["y"] = b.Y, ["width"] = 0.275, ["length"] = b.Length, ["rotation"] = 90 })]);
        change?.Invoke(bumps);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["part"] = new JsonObject { ["manufacturer"] = "EPC", ["partNumber"] = "EPC2215" },
            ["package"] = new JsonObject
            {
                ["family"] = "die",
                ["name"] = "DIE 4.6x1.6",
                ["pinout"] = new JsonObject { ["1"] = "G", ["2"] = "S", ["3"] = "D", ["4"] = "S", ["5"] = "D", ["6"] = "S" },
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["min"] = 1.57, ["nom"] = 1.60, ["max"] = 1.63 },
                    ["E"] = new JsonObject { ["min"] = 4.57, ["nom"] = 4.60, ["max"] = 4.63 },
                    ["A"] = new JsonObject { ["nom"] = 0.638, ["max"] = 0.675 },
                    ["A1"] = new JsonObject { ["nom"] = 0.120, ["tol"] = 0.012 },
                    ["A2"] = new JsonObject { ["nom"] = 0.518, ["tol"] = 0.025 },
                },
                ["bumps"] = bumps,
            },
            ["landPatterns"] = new JsonObject
            {
                ["manufacturer"] = new JsonObject
                {
                    ["source"] = "EPC2215 datasheet p.6, as the bars",
                    ["pads"] = new JsonArray([.. Epc2215Bars.Select(b => (JsonNode)new JsonObject { ["number"] = b.Number, ["x"] = b.X, ["y"] = b.Y, ["width"] = 0.275, ["height"] = b.Length, ["shape"] = "obround" })]),
                },
            },
        };
    }

    [Fact]
    public async Task A_die_on_solder_bars_gets_its_body_and_the_manufacturer_s_lands()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Epc2215().ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);

        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("'bar 1'", step, StringComparison.Ordinal);
        Assert.Contains("'bar 6'", step, StringComparison.Ordinal);
        Assert.Contains("'die'", step, StringComparison.Ordinal);

        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent footprint = Assert.Single(library.Components.Cast<PcbComponent>());
        Assert.Equal(6, footprint.Pads.Count);
        Assert.NotEmpty(footprint.ComponentBodies);
    }

    [Fact]
    public void A_die_needs_the_manufacturer_s_land_pattern()
    {
        PackageDefinition p = System.Text.Json.JsonSerializer.Deserialize<ComponentDefinition>(Epc2215().ToJsonString(), DefinitionJson.Options)!.Package!;
        PackageGeometry g = new BumpedDieFamily().Describe(p, new IssueList())!;
        Assert.Contains("bumped", g.ManufacturerOnly, StringComparison.Ordinal);
        Assert.Equal(6, g.Points.Count);
        Assert.Equal(0.12, g.Standoff, 6);
    }

    [Fact]
    public async Task Bumps_and_bars_may_share_a_pad_number()
    {
        // Split the middle source bar in two, both pad 4.
        JsonObject definition = Epc2215(bumps =>
        {
            bumps[3] = new JsonObject { ["number"] = "4", ["x"] = 0, ["y"] = 0.4, ["width"] = 0.275, ["length"] = 0.6, ["rotation"] = 90 };
            bumps.Add(new JsonObject { ["number"] = "4", ["x"] = 0, ["y"] = -0.45, ["width"] = 0.275 });
        });
        var pads = (JsonArray)definition["landPatterns"]!["manufacturer"]!["pads"]!;
        pads[3] = new JsonObject { ["number"] = "4", ["x"] = 0, ["y"] = 0.4, ["width"] = 0.275, ["height"] = 0.6, ["shape"] = "obround" };
        pads.Add(new JsonObject { ["number"] = "4", ["x"] = 0, ["y"] = -0.45, ["width"] = 0.275, ["height"] = 0.275, ["shape"] = "circle" });
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("'bump 4#2'", step, StringComparison.Ordinal);
    }

    public static TheoryData<string, string> Bad => new()
    {
        { """{ "number": "7", "x": 2.3, "y": 0, "width": 0.275 }""", "package.bumps[6]" }, // past the die's edge
        { """{ "number": "7", "x": 2.0, "y": 0.6, "width": 0.275 }""", "package.bumps[6]" }, // on bar 6
        { """{ "number": "7", "x": 1.5, "y": 0, "width": 0.275, "length": 0.2, "rotation": 90 }""", "package.bumps[6].length" }, // shorter than wide
        { """{ "number": "7", "x": 1.5, "y": 0, "width": 0.275, "rotation": 90 }""", "package.bumps[6].rotation" }, // a bump has no turn
        { """{ "number": "", "x": 1.5, "y": 0, "width": 0.275 }""", "package.bumps[6].number" },
    };

    [Theory]
    [MemberData(nameof(Bad))]
    public void A_bad_bump_is_refused_at_its_path(string bump, string path)
    {
        PackageDefinition p = System.Text.Json.JsonSerializer.Deserialize<ComponentDefinition>(Epc2215(b => b.Add(JsonNode.Parse(bump))).ToJsonString(), DefinitionJson.Options)!.Package!;
        var issues = new IssueList();
        Assert.Null(new BumpedDieFamily().Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Only_the_die_family_takes_bumps()
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64();
        p.Bumps = [new DieBumpDefinition { Number = "1", Width = 0.2 }];
        var issues = new IssueList();
        new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.bumps");
    }

    /// <summary>
    /// EPC's laser dot over the gate on the die's back (EPC2012C, EPC2014C, EPC2619; library parts
    /// 1795, 1796, 1800, request 20261215-0100 item 5): drawn only when asked, at the corner of the
    /// top nearest the marked pad (pad 1, the gate, at the top left here).
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("6")]
    public async Task The_die_takes_an_orientation_dot_when_asked(string? markPad)
    {
        static string Step(GenerationResult r) => System.Text.Encoding.UTF8.GetString(r.File(GeneratedFileKind.Step)!.Content);
        JsonObject plain = Epc2215();
        JsonObject marked = Epc2215();
        marked["package"]!["body"] = new JsonObject { ["pin1Dot"] = true };
        if (markPad is not null)
        {
            marked["package"]!["params"] = new JsonObject { ["markPad"] = markPad };
        }

        GenerationResult without = await new ComponentGenerator().GenerateAsync(plain.ToJsonString());
        GenerationResult with = await new ComponentGenerator().GenerateAsync(marked.ToJsonString());
        Assert.True(with.Success, string.Join("\n", with.Issues));
        Assert.DoesNotContain(with.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.DoesNotContain("white marking", Step(without), StringComparison.Ordinal);
        Assert.Contains("white marking", Step(with), StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_mark_pad_must_be_a_bump()
    {
        JsonObject marked = Epc2215();
        marked["package"]!["body"] = new JsonObject { ["pin1Dot"] = true };
        marked["package"]!["params"] = new JsonObject { ["markPad"] = "9" };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(marked.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.markPad");
    }
}
