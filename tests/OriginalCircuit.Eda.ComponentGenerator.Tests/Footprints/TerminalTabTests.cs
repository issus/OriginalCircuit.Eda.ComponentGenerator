using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Terminal tabs (request 20261221-1930 item 2): TI's hot-rod RPA0010A, its PGND and SW bars and
/// VIN's L-shaped fingers running to the body edge. Marked terminal, their IPC lands run past the
/// edge by the peripheral leads' toe (0.375 beyond the 3.0 body at the nominal level), as the leads'
/// lands do; unmarked, they stop at the edge.
/// </summary>
public class TerminalTabTests
{
    private static string Rpa(bool terminal, double barTabY = 1.425)
    {
        string t = terminal ? """, "terminal": true""" : "";
        var root = (JsonObject)JsonNode.Parse($$"""
            {
              "schemaVersion": "1.0", "outputs": ["pcblib"],
              "part": { "manufacturer": "Texas Instruments", "partNumber": "TPS56838RPAR" },
              "package": {
                "family": "qfn", "name": "VQFN-HR-10", "code": "RPA0010A",
                "dims": { "D": { "min": 2.9, "max": 3.1 }, "E": { "min": 2.9, "max": 3.1 }, "A": { "min": 0.8, "max": 1.0 }, "A1": { "min": 0.0, "max": 0.05 } },
                "terminals": [
                  { "number": "1", "side": "left", "offset": 0.75, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "2", "side": "left", "offset": 0.25, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "3", "side": "left", "offset": -0.25, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "4", "side": "left", "offset": -0.75, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "5", "side": "bottom", "offset": -0.93, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "7", "side": "bottom", "offset": 0.87, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } },
                  { "number": "10", "side": "top", "offset": -0.93, "width": { "min": 0.2, "max": 0.3 }, "length": { "min": 0.3, "max": 0.5 } }
                ],
                "exposedPads": [
                  { "number": "9", "x": -0.205, "y": 0.475, "width": 0.4, "height": 1.75, "tabs": [ { "x": -0.205, "y": {{barTabY}}, "width": 0.4, "height": 0.15{{t}} } ] },
                  { "number": "6", "x": 0.37, "y": -0.675, "width": 0.25, "height": 1.35, "tabs": [ { "x": 0.37, "y": -1.425, "width": 0.25, "height": 0.15{{t}} } ] },
                  { "number": "8", "x": 0.945, "y": 0.475, "width": 0.4, "height": 1.75, "tabs": [
                    { "x": 0.945, "y": 1.425, "width": 0.4, "height": 0.15{{t}} },
                    { "x": 1.3225, "y": 0.75, "width": 0.355, "height": 0.25{{t}} },
                    { "x": 1.3225, "y": 0.25, "width": 0.355, "height": 0.25{{t}} },
                    { "x": 1.3225, "y": -0.25, "width": 0.355, "height": 0.25{{t}} }
                  ] }
                ]
              },
              "orientation": { "pin1": "top-left" }
            }
            """)!;
        return root.ToJsonString();
    }

    private static async Task<List<PcbRegion>> NominalCopper(string json)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        PcbComponent n = library.Components.Cast<PcbComponent>().Single(c => c.Name.EndsWith("-N", StringComparison.Ordinal));
        return [.. n.Regions.Cast<PcbRegion>().Where(r => r.Layer == PcbLibWriter.TopLayer)];
    }

    private static double Reach(IEnumerable<PcbRegion> copper, Func<(double X, double Y), double> along) =>
        copper.SelectMany(r => r.Outline).Select(v => along((v.X.ToMm(), v.Y.ToMm()))).Max();

    [Fact]
    public async Task Terminal_tabs_take_the_leads_toe()
    {
        List<PcbRegion> copper = await NominalCopper(Rpa(terminal: true));

        // The bars and the fingers run out to 1.875, as pin 10's and pins 1-4's lands do.
        Assert.Equal(1.875, Reach(copper, v => v.Y), 3);
        Assert.Equal(1.875, Reach(copper, v => -v.Y), 3);
        Assert.Equal(1.875, Reach(copper, v => v.X), 3);
    }

    [Fact]
    public async Task Unmarked_tabs_stop_at_the_body_edge()
    {
        List<PcbRegion> copper = await NominalCopper(Rpa(terminal: false));
        Assert.Equal(1.5, Reach(copper, v => v.X), 3);
    }

    [Fact]
    public async Task A_terminal_tab_must_reach_the_edge()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Rpa(terminal: true, barTabY: 1.3));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.exposedPads[0].tabs[0].terminal");
    }
}
