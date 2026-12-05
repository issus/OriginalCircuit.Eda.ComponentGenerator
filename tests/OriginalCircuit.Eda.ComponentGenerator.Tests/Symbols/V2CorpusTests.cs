using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// The classifier against the v2 library: Data/v2-pin-sides.json counts the side every pin name
/// drawn at least 20 times was drawn on across the 7,869 v2 symbols (written by
/// tools/SymbolCorpus). Where v2 is consistent (90% or more on one side), the role the
/// classifier gives a name must put it on the same side, unless the name is a listed exception.
/// </summary>
public class V2CorpusTests
{
    /// <summary>
    /// Names v3 deliberately places differently from v2, and why.
    /// </summary>
    private static readonly Dictionary<string, string> s_exceptions = new(StringComparer.Ordinal)
    {
        // Straps and settings go bottom left, above the grounds (the v3 house style); v2 often drew them right.
        ["MODE"] = "config straps bottom left in v3",
        ["RT"] = "config straps bottom left in v3",
        ["ISET"] = "config straps bottom left in v3",
        ["IREF"] = "config straps bottom left in v3",
        ["ADJ"] = "config straps bottom left in v3",
        ["CT"] = "config straps bottom left in v3",
        ["ADDR"] = "config straps bottom left in v3",
        ["A0"] = "config straps bottom left in v3",
        ["MD0"] = "config straps bottom left in v3",
        ["TEST"] = "config straps bottom left in v3",
        ["ILIM"] = "config straps bottom left in v3",
        ["COMP"] = "config straps bottom left in v3",
        ["SS/TR"] = "config straps bottom left in v3",

        // One MCU family (351 symbols) draws its ADC references on the right; references are supplies.
        ["AVRH"] = "references with the supplies",
        ["AVRL"] = "references with the supplies",
        ["AREF"] = "references with the supplies",

        // v2 regulators split between drawing the output sense left and right; v3 keeps feedback by the output.
        ["VSENSE"] = "feedback beside the output",
        ["SENSE"] = "feedback beside the output",

        // A v2 MCU family draws USB and the JTAG select on the left; v3 keeps host interfaces right.
        ["USB_VBUS"] = "host interfaces on the right",
        ["JTAGSEL"] = "debug on the right",
        ["USB_D+"] = "host interfaces on the right",
        ["USB_D-"] = "host interfaces on the right",
        ["USB_DP"] = "host interfaces on the right",
        ["USB_DM"] = "host interfaces on the right",

        // Thermal pads go with the grounds, bottom left; v2 drew pins named PAD, TAB and Thermal_Pad right (EP left).
        ["PAD"] = "thermal pad with the grounds",
        ["TAB"] = "thermal pad with the grounds",
        ["Thermal_Pad"] = "thermal pad with the grounds",

        // Single families in v2 that drew these on the other side.
        ["BOOT1"] = "boot mode straps bottom left in v3",
        ["BOOT2"] = "boot mode straps bottom left in v3",
        ["FSEL"] = "config straps bottom left in v3",
        ["IADJ"] = "config straps bottom left in v3",
        ["BYPASS"] = "regulator decoupling beside the output",
        ["ISNS"] = "current sense inputs on the left",
        ["VSSAON"] = "grounds bottom left",
        ["VSSAPMU"] = "grounds bottom left",
        ["~SD"] = "controls on the left",
        ["USB_D+"] = "host interfaces on the right",
        ["USB_D-"] = "host interfaces on the right",
        ["USB_DP"] = "host interfaces on the right",
        ["USB_DM"] = "host interfaces on the right",

        // Thermal pads go with the grounds, bottom left; v2 drew pins named PAD, TAB and Thermal_Pad right (EP left).
        ["PAD"] = "thermal pad with the grounds",
        ["TAB"] = "thermal pad with the grounds",
        ["Thermal_Pad"] = "thermal pad with the grounds",

        // Single families in v2 that drew these on the other side.
        ["BOOT1"] = "boot mode straps bottom left in v3",
        ["BOOT2"] = "boot mode straps bottom left in v3",
        ["FSEL"] = "config straps bottom left in v3",
        ["IADJ"] = "config straps bottom left in v3",
        ["BYPASS"] = "regulator decoupling beside the output",
        ["ISNS"] = "current sense inputs on the left",
        ["VSSAON"] = "grounds bottom left",
        ["VSSAPMU"] = "grounds bottom left",
        ["~SD"] = "controls on the left",
    };

    private static Dictionary<string, Dictionary<string, int>> Corpus()
    {
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(TestPaths.Root, "tests", "OriginalCircuit.Eda.ComponentGenerator.Tests", "Data", "v2-pin-sides.json")));
        return doc.RootElement.GetProperty("names").EnumerateObject().ToDictionary(
            n => n.Name,
            n => n.Value.EnumerateObject().ToDictionary(s => s.Name, s => s.Value.GetInt32(), StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    [Fact]
    public void Classifier_places_consistent_v2_names_on_the_v2_side()
    {
        var mismatches = new List<string>();
        int compared = 0;
        foreach ((string name, Dictionary<string, int> sides) in Corpus())
        {
            int left = sides.GetValueOrDefault("left"), right = sides.GetValueOrDefault("right");
            if (left + right < 20 || Math.Max(left, right) < 0.9 * (left + right))
            {
                continue;
            }

            Classification c = PinClassifier.Classify(name, [name]);
            if (c.Role is null || c.Confidence < 0.6 || Roles.Find(c.Role) is not PinRole role)
            {
                continue;
            }

            compared++;
            string v2 = left > right ? "left" : "right";
            if (!role.Side.ToString().Equals(v2, StringComparison.OrdinalIgnoreCase) && !s_exceptions.ContainsKey(name))
            {
                mismatches.Add($"{name}: {c.Role} ({role.Side}), v2 {v2} {Math.Max(left, right)}/{left + right}");
            }
        }

        Assert.True(compared > 200, $"only {compared} names compared");
        Assert.True(mismatches.Count == 0, $"{mismatches.Count} of {compared} names differ from v2:\n{string.Join("\n", mismatches)}");
    }

    [Fact]
    public void Classifier_covers_most_of_the_v2_pins()
    {
        int total = 0, classified = 0;
        foreach ((string name, Dictionary<string, int> sides) in Corpus())
        {
            int n = sides.Values.Sum();
            total += n;
            if (PinClassifier.Classify(name, [name]).Role is not null)
            {
                classified += n;
            }
        }

        // Measured at 84% of all v2 pins with whole-part context; names seen 20+ times only, alone, here.
        Assert.True(classified >= 0.8 * total, $"classified {classified} of {total} pins");
    }
}
