using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// The house style names a polarised capacitor's pads A (pin 1, positive) and K, as a diode's,
/// and keeps the package's shared footprint name: no AK suffix.
/// </summary>
public class CapacitorPadTests
{
    private static JsonNode Example(string name) => JsonNode.Parse(File.ReadAllText(TestPaths.Example(name)))!;

    private static async Task<(GenerationResult Result, List<string> Names, List<string> Pads)> GenerateAsync(JsonNode definition, StyleProfile? profile = null)
    {
        GenerationResult result = await new ComponentGenerator(profile).GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        var pads = library.Components.Cast<PcbComponent>().SelectMany(c => c.Pads.Cast<PcbPad>()).Select(p => p.Designator ?? "").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
        return (result, result.Manifest!.Footprints.Select(f => f.Name).ToList(), pads);
    }

    private static StyleProfile Numbered()
    {
        var profile = new StyleProfile();
        profile.Footprint.AnodeCathodeCapacitorPads = false;
        return profile;
    }

    [Fact]
    public async Task A_moulded_capacitor_s_pads_are_A_and_K_under_its_shared_name()
    {
        (_, List<string> numberedNames, List<string> numberedPads) = await GenerateAsync(Example("kemet-t491-case-b.json"), Numbered());
        Assert.Equal(["1", "2"], numberedPads);

        (_, List<string> names, List<string> pads) = await GenerateAsync(Example("kemet-t491-case-b.json"));
        Assert.Equal(["A", "K"], pads);
        Assert.Equal(numberedNames, names);
    }

    [Fact]
    public async Task A_pinout_given_as_A_and_K_adds_no_suffix_but_another_does()
    {
        JsonNode given = Example("kemet-t491-case-b.json");
        given["package"]!["pinout"] = new JsonObject { ["1"] = "A", ["2"] = "K" };
        (_, List<string> names, _) = await GenerateAsync(given);
        (_, List<string> defaulted, _) = await GenerateAsync(Example("kemet-t491-case-b.json"));
        Assert.Equal(defaulted, names);

        JsonNode other = Example("kemet-t491-case-b.json");
        other["package"]!["pinout"] = new JsonObject { ["1"] = "P", ["2"] = "N" };
        (_, List<string> suffixed, List<string> pads) = await GenerateAsync(other);
        Assert.Equal(["N", "P"], pads);
        Assert.All(suffixed, n => Assert.Contains(" PN", n, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pins_numbered_1_and_2_keep_the_pads_numbered_and_say_why()
    {
        JsonNode definition = Example("kemet-t491-case-b.json");
        definition["outputs"] = new JsonArray("schlib", "pcblib");
        definition["part"]!["partNumber"] = "T491B106K016AT";
        definition["symbol"] = new JsonObject { ["designatorPrefix"] = "C" };
        definition["pins"] = new JsonArray(
            new JsonObject { ["number"] = "1", ["name"] = "+", ["role"] = "analog.in" },
            new JsonObject { ["number"] = "2", ["name"] = "-", ["role"] = "analog.in" });
        (GenerationResult result, _, List<string> pads) = await GenerateAsync(definition);
        Assert.Equal(["1", "2"], pads);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Info && i.Path == "pins" && i.Message.Contains("number the pins A and K", StringComparison.Ordinal));

        definition["pins"]![0]!["number"] = "A";
        definition["pins"]![1]!["number"] = "K";
        (_, _, pads) = await GenerateAsync(definition);
        Assert.Equal(["A", "K"], pads);
    }

    [Fact]
    public async Task A_radial_capacitor_takes_A_and_K_only_when_polarised()
    {
        (_, _, List<string> pads) = await GenerateAsync(Example("wurth-wcap-atg5-860020672005.json"));
        Assert.Equal(["A", "K"], pads);

        JsonNode film = Example("wurth-wcap-atg5-860020672005.json");
        film["package"]!["params"] = new JsonObject { ["polarised"] = false };
        (_, _, pads) = await GenerateAsync(film);
        Assert.Equal(["1", "2"], pads);
    }

    [Fact]
    public async Task An_axial_diode_stays_numbered_and_an_axial_capacitor_takes_A_and_K()
    {
        (_, _, List<string> pads) = await GenerateAsync(Example("vishay-1n4007-do-41.json"));
        Assert.Equal(["1", "2"], pads);

        JsonNode capacitor = Example("vishay-1n4007-do-41.json");
        capacitor["package"]!["params"] = new JsonObject { ["polarity"] = "positive-first" };
        (_, _, pads) = await GenerateAsync(capacitor);
        Assert.Equal(["A", "K"], pads);
    }

    [Fact]
    public async Task A_centre_terminal_under_a_moulded_capacitor_is_a_second_cathode()
    {
        // Panasonic SP-Cap GX-L: a 7343-19 chip with a centre cathode terminal under the body, given
        // as an exposed pad. Without a manufacturer pattern the IPC variants are made; its pads are A, K, K.
        JsonNode definition = Example("kemet-t491-case-b.json");
        definition["landPatterns"]!.AsObject().Remove("manufacturer");
        definition["package"]!["dims"] = JsonNode.Parse("""
            { "L": { "nom": 7.3, "tol": 0.2 }, "W": { "nom": 4.3, "tol": 0.2 }, "H": { "nom": 1.8, "tol": 0.1 },
              "F": { "nom": 2.4, "tol": 0.1 }, "S": { "nom": 1.3, "tol": 0.2 } }
            """);
        definition["package"]!["exposedPads"] = JsonNode.Parse("""[ { "width": { "nom": 0.8, "tol": 0.1 }, "height": { "nom": 2.4, "tol": 0.1 } } ]""");

        (GenerationResult result, List<string> names, List<string> pads) = await GenerateAsync(definition);
        Assert.Equal(["A", "K"], pads);
        Assert.Equal(3, names.Count);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.All(library.Components.Cast<PcbComponent>(), c => Assert.Equal(2, c.Pads.Cast<PcbPad>().Count(p => p.Designator == "K")));

        // The 3D body's third terminal lands on the centre pad: no warning that it is off it.
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        string report = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);
        Assert.DoesNotContain("shows none", report, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Dummy_terminal_pads_MP_need_no_pin()
    {
        // An anti-vibration V-chip whose dummies sit well apart from the terminals (J 8.0): four
        // pads MP of their own, which neither the pinout nor the symbol's pins need to name.
        JsonNode definition = JsonNode.Parse("""
            {
              "schemaVersion": "1.0",
              "outputs": ["schlib", "pcblib", "step"],
              "part": { "manufacturer": "Test", "partNumber": "AV10" },
              "pins": [ { "number": "A", "name": "+", "role": "analog.in" }, { "number": "K", "name": "-", "role": "analog.in" } ],
              "package": {
                "family": "aluminium-electrolytic",
                "dims": {
                  "D": { "nom": 10.0, "tol": 0.5 }, "H": { "nom": 10.4, "tol": 0.5 }, "A": { "nom": 10.3, "tol": 0.2 },
                  "B": { "nom": 10.8, "tol": 0.2 }, "C": { "nom": 11.2, "tol": 0.2 }, "W": { "min": 0.9, "max": 1.2 },
                  "P": { "nom": 4.6, "tol": 0.2 }, "J": { "nom": 8.0, "tol": 0.2 }, "Wd": { "nom": 1.0, "tol": 0.1 }
                },
                "params": { "antiVibration": true }
              },
              "orientation": { "pin1": "left" }
            }
            """)!;
        (GenerationResult result, _, List<string> pads) = await GenerateAsync(definition);
        Assert.Equal(["A", "K", "MP"], pads);
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
    }
}
