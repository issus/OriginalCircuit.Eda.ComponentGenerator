using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A flat-lead terminal that widens under the moulding (request 20261216-0100): ROHM TUMD2M
/// (SOD-323HE), whose cathode is b 0.80 where it leaves the body and b6 1.00 underneath, and
/// Toshiba US2H, whose cathode widens to 1.0 for the inner 1.1 mm of its underside. A 2.0 × 1.4
/// moulding, 2.5 over the leads; the cathode's underside runs 1.5 in from its tip, the anode's 0.4.
/// </summary>
public class WidenedLeadTests
{
    private static JsonObject Range(double min, double nom, double max) => new() { ["min"] = min, ["nom"] = nom, ["max"] = max };

    private static JsonObject Definition(Action<JsonObject>? cathode = null, string family = "flat-lead")
    {
        var k = new JsonObject
        {
            ["number"] = "1", ["side"] = "left", ["offset"] = 0, ["width"] = Range(0.75, 0.80, 0.85),
            ["bodyWidth"] = Range(0.90, 1.00, 1.10), ["length"] = Range(1.40, 1.50, 1.60),
        };
        cathode?.Invoke(k);
        return new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "T1" },
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["package"] = new JsonObject
            {
                ["family"] = family,
                ["name"] = "SOD-323HE",
                ["dims"] = new JsonObject
                {
                    ["D"] = Range(1.30, 1.40, 1.50), ["E1"] = Range(1.90, 2.00, 2.10), ["E"] = Range(2.30, 2.50, 2.70),
                    ["A"] = Range(0.50, 0.60, 0.80), ["c"] = Range(0.12, 0.17, 0.27),
                },
                ["terminals"] = new JsonArray(
                    k,
                    new JsonObject { ["number"] = "2", ["side"] = "right", ["offset"] = 0, ["width"] = Range(0.75, 0.80, 0.85), ["length"] = Range(0.30, 0.40, 0.50) }),
                ["pinout"] = new JsonObject { ["1"] = "K", ["2"] = "A" },
                ["body"] = new JsonObject { ["pin1Band"] = true },
            },
        };
    }

    private static PackageGeometry Geometry(JsonObject definition)
    {
        ComponentDefinition parsed = DefinitionJson.Parse(definition.ToJsonString(), new IssueList())!;
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("flat-lead")!.Describe(parsed.Package!, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g;
    }

    [Fact]
    public void The_wider_part_runs_out_from_the_inner_end_to_the_moulding_by_default()
    {
        // The cathode's inner end is at −1.25 + 1.5 = 0.25, the moulding's edge at −1.0.
        ExposedPad wide = Assert.Single(Geometry(Definition()).ExposedPads);
        Assert.True(wide.Widening);
        Assert.Equal("1", wide.Designator);
        Assert.Equal(["1"], wide.Joins);
        Assert.Equal(-0.375, wide.Centre.X, 6);
        Assert.Equal(1.25, wide.Width.Nominal, 6);
        Assert.Equal(1.00, wide.Height.Nominal, 6);
    }

    [Fact]
    public void Body_length_sets_how_far_the_wider_part_runs()
    {
        // US2H: the inner 1.1 mm, from 0.25 out to −0.85.
        ExposedPad wide = Assert.Single(Geometry(Definition(k => k["bodyLength"] = 1.1)).ExposedPads);
        Assert.Equal(-0.3, wide.Centre.X, 6);
        Assert.Equal(1.1, wide.Width.Nominal, 6);
    }

    private static async Task<List<PcbComponent>> FootprintsAsync(JsonObject definition, StyleProfile? profile = null)
    {
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Message.Contains("exposed pad", StringComparison.Ordinal));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        Assert.Contains("'pad'", step, StringComparison.Ordinal);
        return [.. library.Components.Cast<PcbComponent>()];
    }

    [Fact]
    public async Task Each_land_widens_over_the_wider_part_as_one_pad()
    {
        List<PcbComponent> footprints = await FootprintsAsync(Definition(k => k["bodyLength"] = 1.1));
        Assert.Equal(3, footprints.Count);
        foreach (PcbComponent fp in footprints)
        {
            var pads = fp.Pads.Cast<PcbPad>().ToList();
            Assert.Equal(["A", "K"], pads.Select(p => p.Designator).Order(StringComparer.Ordinal));

            // The cathode land and the 1.0 wide part under the moulding, one copper outline that
            // reaches 0.5 either side of the lead's axis.
            PcbPad k = pads.Single(p => p.Designator == "K");
            PcbRegion outline = Assert.Single(fp.GetCustomPadShapes(k));
            Assert.Equal(0.5, outline.Outline.Max(v => v.Y.ToMm()), 3);
        }
    }

    [Fact]
    public async Task Without_one_pad_per_land_the_wider_part_keeps_a_pad_of_the_lead_s_number()
    {
        var profile = new StyleProfile();
        profile.Footprint.OnePadPerLand = false;
        foreach (PcbComponent fp in await FootprintsAsync(Definition(), profile))
        {
            Assert.Equal(2, fp.Pads.Cast<PcbPad>().Count(p => p.Designator == "K"));
        }
    }

    [Theory]
    [InlineData("narrower", "package.terminals[0].bodyWidth")]
    [InlineData("past-moulding", "package.terminals[0].bodyWidth")]
    [InlineData("too-long", "package.terminals[0].bodyLength")]
    [InlineData("length-alone", "package.terminals[0].bodyLength")]
    public async Task Bad_wider_parts_are_refused(string what, string path)
    {
        JsonObject definition = Definition(k =>
        {
            switch (what)
            {
                case "narrower": k["bodyWidth"] = Range(0.70, 0.75, 0.80); break;
                case "past-moulding": k["bodyWidth"] = Range(1.40, 1.50, 1.60); break;
                case "too-long": k["bodyLength"] = 1.3; break;
                default: k.Remove("bodyWidth"); k["bodyLength"] = 1.0; break;
            }
        });
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public async Task Only_flat_lead_terminals_take_a_body_width()
    {
        JsonObject definition = Definition(family: "dfn");
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.terminals[0].bodyWidth");
    }
}
