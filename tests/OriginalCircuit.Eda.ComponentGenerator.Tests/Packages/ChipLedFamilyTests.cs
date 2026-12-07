using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.Primitives;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The chip-led family on the STEP library's ChipLed template: top-emitting, anode-first,
/// reverse-mount (with its board hole), right-angle and multi-colour parts, taken from the
/// template's documented examples.
/// </summary>
public class ChipLedFamilyTests
{
    /// <summary>The 0603 of the template's documentation: L 1.6, W 0.8, A 0.8, T 0.4.</summary>
    private const string Top0603 = """
        {
          "family": "chip-led",
          "dims": {
            "L": { "min": 1.50, "nom": 1.60, "max": 1.70 }, "W": { "min": 0.70, "nom": 0.80, "max": 0.90 },
            "A": { "min": 0.70, "nom": 0.80, "max": 0.90 }, "T": { "min": 0.30, "nom": 0.40, "max": 0.50 },
            "S": 0.28, "d": 0.30, "L1": 1.10, "L2": 0.95, "R": 0.10, "M": 0.25
          },
          "params": { "bottomMark": "tab" }
        }
        """;

    /// <summary>The reverse-mount part of the template's documentation, with LiteOn's 2.1 × 2.3 lens hole.</summary>
    private const string Reverse3412 = """
        {
          "family": "chip-led",
          "dims": {
            "L": { "min": 3.30, "nom": 3.40, "max": 3.50 }, "W": { "min": 1.15, "nom": 1.25, "max": 1.35 },
            "A": { "min": 1.00, "nom": 1.10, "max": 1.20 }, "T": { "min": 0.35, "nom": 0.50, "max": 0.65 },
            "T2": { "min": 0.35, "nom": 0.50, "max": 0.65 }, "S": 0.30, "d": 0, "L1": 1.20, "L2": 1.10
          },
          "params": { "mounting": "reverse" },
          "boardHole": { "width": 2.1, "height": 2.3 }
        }
        """;

    /// <summary>The right-angle part of the template's documentation, standing on its edge.</summary>
    private const string RightAngle3210 = """
        {
          "family": "chip-led",
          "dims": {
            "L": { "min": 3.10, "nom": 3.20, "max": 3.30 }, "W": { "min": 0.90, "nom": 1.00, "max": 1.10 },
            "A": { "min": 1.40, "nom": 1.50, "max": 1.60 }, "T": 0.30, "T2": 0.30, "S": 0.50, "d": 0, "L1": 2.60
          },
          "params": { "mounting": "right-angle", "lens": "dome" }
        }
        """;

    /// <summary>The 1010 RGB of the template's documentation, entered as drawn: pin 1 at the top right, turned 90° to the top left.</summary>
    private const string Rgb1010 = """
        {
          "family": "chip-led",
          "dims": {
            "L": { "min": 0.90, "nom": 1.00, "max": 1.10 }, "W": { "min": 0.90, "nom": 1.00, "max": 1.10 },
            "A": 0.65, "T": { "nom": 0.29, "tol": 0.03 }, "S": 0.30, "d": 0.20, "L1": 1.00, "L2": 1.00, "R": 0
          },
          "terminals": [
            { "side": "right", "offset": 0.355, "width": 0.29, "castellation": "corner" },
            { "side": "right", "offset": -0.355, "width": 0.29, "castellation": "corner" },
            { "side": "left", "offset": -0.355, "width": 0.29, "castellation": "corner" },
            { "side": "left", "offset": 0.355, "width": 0.29, "castellation": "corner" }
          ],
          "params": { "pinFunctions": ["A", "R", "G", "B"], "fill": "diffused", "bottomMark": "none", "rotation": 90 }
        }
        """;

    private const string RightAngleLands = """
        { "manufacturer": { "pads": [
          { "number": "1", "x": -1.35, "y": 0.4, "width": 0.9, "height": 1.0 },
          { "number": "2", "x": 1.35, "y": 0.4, "width": 0.9, "height": 1.0 } ] } }
        """;

    private static JsonObject Definition(string package, string? lands = null, Action<JsonObject>? edit = null)
    {
        var definition = new JsonObject
        {
            ["schemaVersion"] = "1.0",
            ["outputs"] = new JsonArray("pcblib", "step"),
            ["part"] = new JsonObject { ["manufacturer"] = "Test", ["partNumber"] = "LED1" },
            ["package"] = JsonNode.Parse(package),
            ["orientation"] = new JsonObject { ["pin1"] = package.Contains("\"terminals\"", StringComparison.Ordinal) ? "top-left" : "left" },
        };
        if (lands is not null)
        {
            definition["landPatterns"] = JsonNode.Parse(lands);
        }

        edit?.Invoke((JsonObject)definition["package"]!);
        return definition;
    }

    private static async Task<GenerationResult> GenerateAsync(JsonObject definition)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        return result;
    }

    private static async Task<List<PcbComponent>> FootprintsAsync(GenerationResult result)
    {
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return [.. library.Components.Cast<PcbComponent>()];
    }

    private static string Report(GenerationResult result) => System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Report)!.Content);

    private static PcbPad Pad(PcbComponent c, string designator) => (PcbPad)c.Pads.Single(p => p.Designator == designator);

    private static double Mm(Coord c) => Math.Round(c.ToMm(), 4);

    [Fact]
    public async Task A_top_emitting_part_gets_the_chip_lands_its_K_and_A_pads_and_a_template_body_on_them()
    {
        GenerationResult result = await GenerateAsync(Definition(Top0603));
        Assert.True(result.Success, string.Join("\n", result.Issues));

        // Every body terminal sits on its pad (else a warning), and nothing else is amiss.
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        List<PcbComponent> footprints = await FootprintsAsync(result);
        Assert.Equal(["LEDC1608X80 KA-L", "LEDC1608X80 KA-M", "LEDC1608X80 KA-N"], footprints.Select(f => f.Name).Order(StringComparer.Ordinal));

        // IPC-7351 Table 3-5 (1608 and up), nominal: pin 1, the cathode, on the left.
        PcbComponent n = footprints.Single(f => f.Name.EndsWith("-N", StringComparison.Ordinal));
        Assert.True(Mm(Pad(n, "K").Location.X) < 0);
        Assert.True(Mm(Pad(n, "A").Location.X) > 0);
        Assert.Contains("Table 3-5", Report(result), StringComparison.Ordinal);
        Assert.Single(n.ComponentBodies);
    }

    [Fact]
    public async Task An_anode_first_part_names_its_pads_A_K_and_marks_the_cathode_at_the_right()
    {
        GenerationResult result = await GenerateAsync(Definition(Top0603, edit: p => p["params"]!["anodeFirst"] = true));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        PcbComponent n = (await FootprintsAsync(result)).Single(f => f.Name == "LEDC1608X80 AK-N");
        Assert.True(Mm(Pad(n, "A").Location.X) < 0);

        // The bold polarity bar is beyond the cathode, at the right; the plain lines are thinner.
        double bold = n.Tracks.Where(t => t.Layer == 33).Max(t => Mm(t.Width));
        var bars = n.Tracks.Where(t => t.Layer == 33 && Mm(t.Width) == bold).ToList();
        Assert.All(bars, t => Assert.True(Mm(t.Start.X) > Mm(Pad(n, "K").Location.X)));
    }

    [Fact]
    public async Task A_reverse_mount_part_cuts_its_lens_hole_and_stops_its_lands_at_the_hole()
    {
        GenerationResult result = await GenerateAsync(Definition(Reverse3412));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains("reverse-mount: IPC-7351 has no land pattern", Report(result), StringComparison.Ordinal);

        foreach (PcbComponent fp in await FootprintsAsync(result))
        {
            Assert.StartsWith("LEDC3412X110-RV KA", fp.Name, StringComparison.Ordinal);

            // A board cutout as Altium keeps one in a footprint (LiteOn LTST-C230KFKT's form).
            var cutout = fp.Regions.Cast<PcbRegion>().Single(r => r.IsBoardCutout == true);
            Assert.Equal(56, cutout.Layer);
            Assert.Equal("MULTILAYER", cutout.V7LayerName);
            Assert.Equal("KEEPOUT", cutout.BoardRegionLayer);
            Assert.True(cutout.BoardRegionKeepout);
            Assert.Equal(-1.05, cutout.Outline.Min(v => Mm(v.X)), 3);
            Assert.Equal(1.15, cutout.Outline.Max(v => Mm(v.Y)), 3);

            // The lands' heels stop at the hole's edge.
            PcbPad k = Pad(fp, "K"), a = Pad(fp, "A");
            Assert.Equal(-1.05, Mm(k.Location.X) + (Mm(k.SizeTop.X) / 2), 2);
            Assert.Equal(1.05, Mm(a.Location.X) - (Mm(a.SizeTop.X) / 2), 2);

            // The lens hangs through the board: the body stands 0.8 below it, 0.3 above.
            PcbComponentBody body = (PcbComponentBody)fp.ComponentBodies.Single();
            Assert.Equal(-0.8, Mm(body.StandoffHeight), 3);
            Assert.Equal(0.3, Mm(body.OverallHeight), 3);
        }
    }

    [Fact]
    public async Task A_right_angle_part_has_only_the_manufacturer_s_land_and_its_body_stands_on_it()
    {
        GenerationResult result = await GenerateAsync(Definition(RightAngle3210, RightAngleLands));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        PcbComponent fp = Assert.Single(await FootprintsAsync(result));
        Assert.Equal("LEDC3210X150-RA KA", fp.Name);
        Assert.Contains("No IPC-7351 density levels", Report(result), StringComparison.Ordinal);

        // Without the manufacturer's land there is no footprint at all.
        GenerationResult bare = await GenerateAsync(Definition(RightAngle3210));
        Assert.Contains(bare.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");
    }

    [Fact]
    public async Task A_multi_colour_part_takes_its_pin_functions_and_turns_pin_1_to_the_top_left()
    {
        GenerationResult result = await GenerateAsync(Definition(Rgb1010));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        PcbComponent n = (await FootprintsAsync(result)).Single(f => f.Name == "LEDC1010X65-4 ARGB-N");
        PcbPad pin1 = Pad(n, "A");
        Assert.True(Mm(pin1.Location.X) < 0 && Mm(pin1.Location.Y) > 0);

        // Placed side by side, neighbouring lands keep the 0.2 mm gap.
        PcbPad r = Pad(n, "R");
        Assert.True(Mm(r.Location.X) - Mm(pin1.Location.X) - Mm(pin1.SizeTop.X) >= 0.2 - 1e-6);
    }

    [Fact]
    public void Body_terminals_carry_the_listed_terminal_numbers()
    {
        PackageDefinition p = DefinitionJson.Parse(Definition(Rgb1010).ToJsonString(), new IssueList())!.Package!;
        BodyResult body = BodyGenerator.Generate(p, "RGB", new IssueList())!;
        Assert.Equal(["1", "2", "3", "4"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        BodyTerminal pin1 = body.Terminals.Single(t => t.Name == "1");
        Assert.True(pin1.X < 0 && pin1.Y > 0);
    }

    [Theory]
    [InlineData("no hole", "package.boardHole")]
    [InlineData("hole on a top part", "package.boardHole")]
    [InlineData("pads underneath only", "package.params.wrapRound")]
    [InlineData("anode first with terminals", "package.params.anodeFirst")]
    [InlineData("wrong pin function count", "package.params.pinFunctions")]
    [InlineData("terminal length", "package.terminals[0].length")]
    [InlineData("terminal on top", "package.terminals[0].side")]
    [InlineData("odd rotation", "package.params.rotation")]
    [InlineData("rotation without terminals", "package.params.rotation")]
    [InlineData("castellation on a dfn", "package.terminals[0].castellation")]
    public async Task Bad_inputs_are_refused_by_path(string fault, string path)
    {
        JsonObject definition = fault switch
        {
            "no hole" => Definition(Reverse3412, edit: p => p.Remove("boardHole")),
            "hole on a top part" => Definition(Top0603, edit: p => p["boardHole"] = new JsonObject { ["width"] = 1, ["height"] = 1 }),
            "pads underneath only" => Definition(Reverse3412, edit: p => p["params"]!["wrapRound"] = false),
            "anode first with terminals" => Definition(Rgb1010, edit: p => p["params"]!["anodeFirst"] = true),
            "wrong pin function count" => Definition(Rgb1010, edit: p => p["params"]!["pinFunctions"] = new JsonArray("A", "R")),
            "terminal length" => Definition(Rgb1010, edit: p => p["terminals"]![0]!["length"] = 0.3),
            "terminal on top" => Definition(Rgb1010, edit: p => p["terminals"]![0]!["side"] = "top"),
            "odd rotation" => Definition(Rgb1010, edit: p => p["params"]!["rotation"] = 45),
            "rotation without terminals" => Definition(Top0603, edit: p => p["params"]!["rotation"] = 90),
            _ => CastellatedDfn(),
        };
        GenerationResult result = await GenerateAsync(definition);
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    private static JsonObject CastellatedDfn()
    {
        PackageDefinition dfn = PlacedTerminalTests.VDfn3020();
        dfn.Terminals![0].Castellation = Castellation.Middle;
        var definition = Definition(System.Text.Json.JsonSerializer.Serialize(dfn, DefinitionJson.Options));
        definition["package"]!["name"] = "DFN";
        return definition;
    }

    [Fact]
    public async Task Pin_functions_that_are_not_designators_leave_the_pads_numbered()
    {
        GenerationResult result = await GenerateAsync(Definition(Rgb1010, edit: p => p["params"]!["pinFunctions"] = new JsonArray("A", "R+", "G+", "B+")));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Info && i.Path == "package.params.pinFunctions");
        PcbComponent n = (await FootprintsAsync(result)).Single(f => f.Name.EndsWith("-N", StringComparison.Ordinal));
        Assert.Equal(["1", "2", "3", "4"], n.Pads.Select(p => p.Designator).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_manufacturer_land_over_the_hole_is_an_error()
    {
        const string lands = """
            { "manufacturer": { "pads": [
              { "number": "1", "x": -1.6, "y": 0, "width": 1.5, "height": 1.6 },
              { "number": "2", "x": 1.8, "y": 0, "width": 1.5, "height": 1.6 } ] } }
            """;
        GenerationResult result = await GenerateAsync(Definition(Reverse3412, lands));
        Assert.Contains(result.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "package.boardHole" && i.Message.Contains("pad 1 reaches into the board hole", StringComparison.Ordinal));
    }

    [Fact]
    public void Underside_pads_take_the_bottom_only_rule()
    {
        PackageDefinition p = DefinitionJson.Parse(Definition(Top0603, edit: x => x["params"]!["wrapRound"] = false).ToJsonString(), new IssueList())!.Package!;
        PackageGeometry g = PackageFamilyTests.Describe(p);
        Assert.All(g.Rows, r => Assert.Equal(LeadType.BottomOnly, r.LeadType));
        Assert.Equal("LEDC1608X80", new ChipLedFamily().DefaultPackageName(p));
    }
}
