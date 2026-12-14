using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A fused lead, one dfn terminal that is several pins (package.terminals[].numbers; request
/// 20261214-1120): Infineon PG-TDSON-8 FL, source pins 1 to 3 as one bar. Its land is written once
/// for each number, the paste opening with the first, so every pin has its pad.
/// </summary>
public class FusedLeadTests
{
    private static JsonObject Tdson(JsonNode? manufacturer = null, string family = "dfn")
    {
        static JsonObject T(JsonNode number, string side, double offset, double width, double length)
        {
            var t = new JsonObject { ["side"] = side, ["offset"] = offset, ["width"] = new JsonObject { ["min"] = width - 0.1, ["max"] = width + 0.1 }, ["length"] = new JsonObject { ["min"] = length - 0.1, ["max"] = length + 0.1 } };
            t[number is JsonArray ? "numbers" : "number"] = number;
            return t;
        }

        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["orientation"] = new JsonObject { ["pin1"] = "top-left" },
            ["part"] = new JsonObject { ["manufacturer"] = "Infineon", ["description"] = "PG-TDSON-8 FL" },
            ["package"] = new JsonObject
            {
                ["family"] = family,
                ["name"] = "TDSON-8 FL",
                ["dims"] = new JsonObject
                {
                    ["D"] = new JsonObject { ["min"] = 5.05, ["max"] = 5.35 }, ["E"] = new JsonObject { ["min"] = 5.9, ["max"] = 6.25 },
                    ["A"] = new JsonObject { ["max"] = 1.1 },
                },
                ["terminals"] = new JsonArray(
                    T(new JsonArray("1", "2", "3"), "left", 0.635, 3.0, 0.6),
                    T("4", "left", -1.905, 0.4, 0.6),
                    T("5", "right", -1.905, 0.4, 0.6), T("6", "right", -0.635, 0.4, 0.6), T("7", "right", 0.635, 0.4, 0.6), T("8", "right", 1.905, 0.4, 0.6)),
            },
        };
        if (manufacturer is not null)
        {
            definition["landPatterns"] = new JsonObject { ["manufacturer"] = manufacturer };
        }

        return definition;
    }

    private static async Task<(GenerationResult Result, List<PcbComponent> Footprints)> GenerateAsync(JsonObject definition, StyleProfile? profile = null)
    {
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (result, [.. library.Components.Cast<PcbComponent>()]);
    }

    [Fact]
    public async Task Every_ipc_pattern_has_one_pad_for_the_fused_pins()
    {
        (_, List<PcbComponent> footprints) = await GenerateAsync(Tdson());
        Assert.Equal(3, footprints.Count);
        foreach (PcbComponent fp in footprints)
        {
            var pads = fp.Pads.Cast<PcbPad>().ToList();
            // One pad per land (request 20261214-2200): the fused pins 1-3 are pad 1.
            Assert.Equal(["1", "4", "5", "6", "7", "8"], pads.Select(p => p.Designator).Order(StringComparer.Ordinal));
            var fused = pads.Where(p => p.Designator == "1").ToList();
            Assert.Single(fused);

            // The bar is the 3.0-wide terminal's land, wider across than a 0.4 lead's.
            Assert.True(fused[0].SizeTop.Y.ToMm() > 2.9 || fused[0].SizeTop.X.ToMm() > 2.9);
        }
    }

    [Fact]
    public async Task A_manufacturer_pattern_gives_the_fused_land_once()
    {
        var mfr = new JsonObject
        {
            ["source"] = "test",
            ["pads"] = new JsonArray(
                new JsonObject { ["number"] = "1", ["x"] = -2.9, ["y"] = 0.635, ["width"] = 0.8, ["height"] = 3.2 },
                new JsonObject { ["number"] = "4", ["x"] = -2.9, ["y"] = -1.905, ["width"] = 0.8, ["height"] = 0.6 },
                new JsonObject { ["number"] = "5", ["x"] = 2.9, ["y"] = -1.905, ["width"] = 0.8, ["height"] = 0.6 },
                new JsonObject { ["number"] = "6", ["x"] = 2.9, ["y"] = -0.635, ["width"] = 0.8, ["height"] = 0.6 },
                new JsonObject { ["number"] = "7", ["x"] = 2.9, ["y"] = 0.635, ["width"] = 0.8, ["height"] = 0.6 },
                new JsonObject { ["number"] = "8", ["x"] = 2.9, ["y"] = 1.905, ["width"] = 0.8, ["height"] = 0.6 }),
        };
        (GenerationResult merged, List<PcbComponent> footprints) = await GenerateAsync(Tdson(mfr));
        Assert.DoesNotContain(merged.Issues, i => i.Message.Contains("pads of different numbers overlap", StringComparison.Ordinal));
        PcbComponent manufacturer = footprints.First();
        var pads = manufacturer.Pads.Cast<PcbPad>().ToList();
        Assert.Equal(["1", "4", "5", "6", "7", "8"], pads.Select(p => p.Designator).Order(StringComparer.Ordinal));

        // A profile that keeps a pad per number writes the fused land once for each.
        var each = new StyleProfile();
        each.Footprint.OnePadPerLand = false;
        (GenerationResult copied, List<PcbComponent> stacked) = await GenerateAsync(Tdson(mfr.DeepClone()), each);
        Assert.Contains(copied.Issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("pads of different numbers overlap (1 and 2", StringComparison.Ordinal));
        var copies = stacked.First().Pads.Cast<PcbPad>().ToList();
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8"], copies.Select(p => p.Designator).Order(StringComparer.Ordinal));
        Assert.Equal(3, copies.Count(p => p.Location == copies.Single(q => q.Designator == "1").Location));
    }

    [Theory]
    [InlineData("""["1"]""", "package.terminals[0].numbers")]
    [InlineData("""["1", "4"]""", "package.terminals[1].number")] // the clash shows at the later terminal
    public async Task Wrong_numbers_are_refused(string numbers, string path)
    {
        JsonObject definition = Tdson();
        definition["package"]!["terminals"]![0]!["numbers"] = JsonNode.Parse(numbers);
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path.StartsWith(path, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Number_and_numbers_together_are_refused()
    {
        JsonObject definition = Tdson();
        definition["package"]!["terminals"]![0]!["number"] = "1";
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.terminals[0].numbers");
    }
}
