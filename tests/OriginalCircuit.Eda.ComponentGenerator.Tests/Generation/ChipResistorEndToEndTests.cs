using System.Text.Json;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Core;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

public class ChipResistorEndToEndTests
{
    private static async Task<GenerationResult> GenerateExampleAsync(string name = "resistor-0603.json")
    {
        string json = await File.ReadAllTextAsync(TestPaths.Example(name));
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return result;
    }

    private static async Task<PcbLibrary> ReadBackAsync(GeneratedFile file)
    {
        using var stream = new MemoryStream(file.Content);
        return (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
    }

    [Fact]
    public async Task Generates_the_requested_files()
    {
        GenerationResult result = await GenerateExampleAsync();
        Assert.Equal(
            [GeneratedFileKind.PcbLib, GeneratedFileKind.Step, GeneratedFileKind.Manifest, GeneratedFileKind.Report],
            result.Files.Select(f => f.Kind));
        Assert.Equal("PCB - RESISTOR - CHIP - RES 0603_1608.PcbLib", result.File(GeneratedFileKind.PcbLib)!.Name);
        Assert.Equal("RES 0603_1608.step", result.File(GeneratedFileKind.Step)!.Name);
    }

    [Fact]
    public async Task Designator_text_is_only_on_the_designator_layer_pair()
    {
        PcbLibrary library = await ReadBackAsync((await GenerateExampleAsync()).File(GeneratedFileKind.PcbLib)!);
        PcbMechanicalLayer top = library.MechanicalLayers.Find(PcbMechanicalLayerKind.DesignatorTop)!;
        Assert.Equal(7, top.Number);
        Assert.Equal(8, library.MechanicalLayers.Find(PcbMechanicalLayerKind.DesignatorBottom)!.Number);
        foreach (PcbComponent c in library.Components.Cast<PcbComponent>())
        {
            PcbText text = Assert.Single(c.Texts.Cast<PcbText>());
            Assert.Equal((".Designator", top.LayerId), (text.Text, text.Layer));
        }
    }

    [Fact]
    public async Task PcbLib_reads_back_without_diagnostics()
    {
        GenerationResult result = await GenerateExampleAsync();
        PcbLibrary library = await ReadBackAsync(result.File(GeneratedFileKind.PcbLib)!);
        Assert.Empty(library.Diagnostics);
        Assert.Equal(["RES 0603_1608", "RES 0603_1608 - IPC L", "RES 0603_1608 - IPC N", "RES 0603_1608 - IPC M"], library.Components.Select(c => c.Name));
        Assert.Single(library.Models);
        Assert.All(library.Components.Cast<PcbComponent>(), c => Assert.Single(c.ComponentBodies));
        Assert.Equal(PcbMechanicalLayer.LayerIdOf(13), library.MechanicalLayers.GetComponentLayerPair(PcbComponentLayerType.Assembly)!.Value.TopLayer);
        Assert.Equal(PcbMechanicalLayer.LayerIdOf(15), library.MechanicalLayers.GetComponentLayerPair(PcbComponentLayerType.Courtyard)!.Value.TopLayer);
    }

    [Fact]
    public async Task PcbLib_matches_the_golden_dump()
    {
        GenerationResult result = await GenerateExampleAsync();
        PcbLibrary library = await ReadBackAsync(result.File(GeneratedFileKind.PcbLib)!);
        TestPaths.AssertGolden("resistor-0603.PcbLib.txt", AltiumTextDump.Dump(library));
    }

    [Fact]
    public async Task Embedded_and_standalone_step_parse_and_match()
    {
        GenerationResult result = await GenerateExampleAsync();
        string step = System.Text.Encoding.UTF8.GetString(result.File(GeneratedFileKind.Step)!.Content);
        StepFile parsed = StepFile.Parse(step);
        Assert.NotEmpty(parsed.ToText());
        PcbLibrary library = await ReadBackAsync(result.File(GeneratedFileKind.PcbLib)!);
        Assert.Equal(step, library.Models[0].StepData);
    }

    [Fact]
    public async Task Same_input_gives_the_same_library_and_manifest()
    {
        GenerationResult a = await GenerateExampleAsync();
        GenerationResult b = await GenerateExampleAsync();
        Assert.Equal(AltiumTextDump.Dump(await ReadBackAsync(a.File(GeneratedFileKind.PcbLib)!)), AltiumTextDump.Dump(await ReadBackAsync(b.File(GeneratedFileKind.PcbLib)!)));
        Assert.Equal(a.File(GeneratedFileKind.Step)!.Content, b.File(GeneratedFileKind.Step)!.Content);
        Assert.Equal(a.File(GeneratedFileKind.Manifest)!.Content, b.File(GeneratedFileKind.Manifest)!.Content);
        Assert.Equal(a.File(GeneratedFileKind.Report)!.Content, b.File(GeneratedFileKind.Report)!.Content);
    }

    [Fact]
    public async Task Manifest_lists_the_footprints_and_variants()
    {
        GenerationResult result = await GenerateExampleAsync();
        Manifest m = result.Manifest!;
        Assert.Equal(["mfr", "ipc-l", "ipc-n", "ipc-m"], m.Footprints.Select(f => f.Variant));
        Assert.All(m.Footprints, f => Assert.Equal("RES 0603_1608.step", f.Model));
        Assert.Equal("RES 0603_1608", m.Package!.Key);
        using JsonDocument doc = JsonDocument.Parse(result.File(GeneratedFileKind.Manifest)!.Content);
        Assert.Equal("chip-resistor", doc.RootElement.GetProperty("package").GetProperty("family").GetString());
    }

    [Fact]
    public async Task Footprint_only_needs_no_pins_and_symbol_only_needs_no_package()
    {
        var gen = new ComponentGenerator();
        string json = await File.ReadAllTextAsync(TestPaths.Example("resistor-0603.json"));
        Assert.DoesNotContain(gen.Validate(json), i => i.Path.StartsWith("pins", StringComparison.Ordinal));

        IReadOnlyList<Issue> symbolOnly = gen.Validate("""{"outputs":["schlib"],"pins":[{"number":"1","name":"A"}]}""");
        Assert.DoesNotContain(symbolOnly, i => i.Path.StartsWith("package", StringComparison.Ordinal) || i.Path.StartsWith("orientation", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Missing_orientation_is_an_error_for_a_footprint_only()
    {
        var gen = new ComponentGenerator();
        string json = (await File.ReadAllTextAsync(TestPaths.Example("resistor-0603.json")))
            .Replace("\"orientation\": { \"pin1\": \"left\" }", "\"orientation\": null", StringComparison.Ordinal)
            .Replace("[\"pcblib\", \"step\"]", "[\"step\"]", StringComparison.Ordinal);
        Assert.DoesNotContain(gen.Validate(json), i => i.Severity == IssueSeverity.Error);
        GenerationResult step = await gen.GenerateAsync(json);
        Assert.True(step.Success);
        Assert.Null(step.File(GeneratedFileKind.PcbLib));

        GenerationResult pcb = await gen.GenerateAsync(json.Replace("[\"step\"]", "[\"pcblib\"]", StringComparison.Ordinal));
        Assert.False(pcb.Success);
        Assert.Contains(pcb.Issues, i => i.Path == "orientation");
        Assert.Empty(pcb.Files);
    }

    [Fact]
    public async Task Pin1_at_the_bottom_turns_every_footprint()
    {
        string json = (await File.ReadAllTextAsync(TestPaths.Example("resistor-0603.json")))
            .Replace("\"pin1\": \"left\"", "\"pin1\": \"bottom\"", StringComparison.Ordinal);
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        PcbLibrary library = await ReadBackAsync(result.File(GeneratedFileKind.PcbLib)!);
        foreach (PcbComponent c in library.Components.Cast<PcbComponent>())
        {
            var pad1 = (PcbPad)c.Pads.Single(p => p.Designator == "1");
            Assert.Equal(0, pad1.Location.X.ToRaw());
            Assert.True(pad1.Location.Y.ToRaw() < 0);
            Assert.Equal(90, ((PcbComponentBody)c.ComponentBodies[0]).Model3DRotZ, 6);
        }
    }
}
