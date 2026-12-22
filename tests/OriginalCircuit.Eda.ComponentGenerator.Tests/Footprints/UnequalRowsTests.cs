using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Opposite rows of unequal terminals (request 20261222-0230 item 4, TI RLT0007A): four short
/// terminals (0.3-0.5) against three long ones (1.2-1.4) on a 2 mm body. Each row's IPC heel alone
/// left the lands 0.125 apart; the pair's rule sets them the 0.2 minimum apart, centred in the
/// terminals' 0.3 nominal gap (E − T1 − T2), at every level.
/// </summary>
public class UnequalRowsTests
{
    [Fact]
    public async Task Unequal_rows_keep_the_minimum_spacing()
    {
        string Terminal(string n, string side, double offset, double w, double l) => FormattableString.Invariant(
            $$"""{ "number": "{{n}}", "side": "{{side}}", "offset": {{offset}}, "width": { "min": {{w - 0.05}}, "max": {{w + 0.05}} }, "length": { "min": {{l - 0.1}}, "max": {{l + 0.1}} } }""");
        string terminals = string.Join(", ",
            Terminal("1", "left", 0.75, 0.25, 0.4), Terminal("2", "left", 0.25, 0.25, 0.4), Terminal("3", "left", -0.25, 0.25, 0.4), Terminal("4", "left", -0.75, 0.25, 0.4),
            Terminal("5", "right", -0.6, 0.3, 1.3), Terminal("6", "right", 0, 0.3, 1.3), Terminal("7", "right", 0.6, 0.3, 1.3));
        string json = JsonNode.Parse($$"""
            {
              "schemaVersion": "1.0", "outputs": ["pcblib"],
              "part": { "manufacturer": "Texas Instruments", "partNumber": "TPS62085RLTR" },
              "package": {
                "family": "dfn", "name": "VSON-HR-7", "code": "RLT0007A",
                "dims": { "D": { "min": 1.9, "max": 2.1 }, "E": { "min": 1.9, "max": 2.1 }, "A": { "max": 1.0 }, "A1": { "min": 0.0, "max": 0.05 } },
                "terminals": [ {{terminals}} ]
              },
              "orientation": { "pin1": "top-left" }
            }
            """)!.ToJsonString();
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        foreach (string level in new[] { "-L", "-N", "-M" })
        {
            PcbComponent c = library.Components.Cast<PcbComponent>().Single(x => x.Name.EndsWith(level, StringComparison.Ordinal));
            Dictionary<string, PcbPad> pads = c.Pads.Cast<PcbPad>().ToDictionary(p => p.Designator!);
            double leftInner = pads["1"].Location.X.ToMm() + (pads["1"].SizeTop.X.ToMm() / 2);
            double rightInner = pads["7"].Location.X.ToMm() - (pads["7"].SizeTop.X.ToMm() / 2);
            Assert.Equal(0.2, rightInner - leftInner, 3);
            Assert.Equal(-0.55, leftInner, 3);
        }
    }
}
