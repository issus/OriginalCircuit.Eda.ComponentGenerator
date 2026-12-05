using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Core;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>Every example definition generates cleanly, reads back, and matches its golden dump.</summary>
public class ExampleTests
{
    public static TheoryData<string> Examples()
    {
        var data = new TheoryData<string>();
        foreach (string f in Directory.GetFiles(TestPaths.Examples, "*.json").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(f));
        }

        return data;
    }

    private static async Task<(ComponentDefinition Definition, GenerationResult Result)> GenerateAsync(string example)
    {
        string json = await File.ReadAllTextAsync(TestPaths.Example(example));
        ComponentDefinition definition = DefinitionJson.Parse(json, new IssueList())!;
        GenerationResult result = await new ComponentGenerator().GenerateAsync(json);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return (definition, result);
    }

    private static async Task<PcbLibrary> ReadPcbLibAsync(GenerationResult result)
    {
        using var stream = new MemoryStream(result.File(GeneratedFileKind.PcbLib)!.Content);
        return (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Generates_without_warnings(string example)
    {
        (_, GenerationResult result) = await GenerateAsync(example);
        Assert.DoesNotContain(result.Issues, i => i.Severity != IssueSeverity.Info);
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task PcbLib_reads_back_and_matches_golden(string example)
    {
        (ComponentDefinition definition, GenerationResult result) = await GenerateAsync(example);
        if (!definition.Wants(OutputKind.PcbLib))
        {
            return;
        }

        PcbLibrary library = await ReadPcbLibAsync(result);
        Assert.Empty(library.Diagnostics);
        TestPaths.AssertGolden(Path.ChangeExtension(example, ".PcbLib.txt"), AltiumTextDump.Dump(library));
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task SchLib_reads_back_and_matches_golden(string example)
    {
        (ComponentDefinition definition, GenerationResult result) = await GenerateAsync(example);
        if (!definition.Wants(OutputKind.SchLib))
        {
            return;
        }

        using var stream = new MemoryStream(result.File(GeneratedFileKind.SchLib)!.Content);
        var library = (SchLibrary)await AltiumLibrary.OpenSchLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        TestPaths.AssertGolden(Path.ChangeExtension(example, ".SchLib.txt"), AltiumTextDump.Dump(library));
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Step_parses(string example)
    {
        (ComponentDefinition definition, GenerationResult result) = await GenerateAsync(example);
        if (definition.Wants(OutputKind.Step))
        {
            StepFile step = StepFile.ParseBytes(result.File(GeneratedFileKind.Step)!.Content);
            Assert.NotEmpty(step.ToText());
        }
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Pin1_sits_where_the_definition_says(string example)
    {
        (ComponentDefinition definition, GenerationResult result) = await GenerateAsync(example);
        if (!definition.Wants(OutputKind.PcbLib) || definition.Orientation?.Pin1 is not Pin1Position pin1)
        {
            return;
        }

        PcbLibrary library = await ReadPcbLibAsync(result);
        foreach (PcbComponent c in library.Components.Cast<PcbComponent>())
        {
            var pad = (PcbPad)c.Pads.Single(p => p.Designator is "1" or "A1");
            double x = pad.Location.X.ToMm(), y = pad.Location.Y.ToMm();
            switch (pin1)
            {
                case Pin1Position.TopLeft: Assert.True(x < 0 && y > 0, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.TopRight: Assert.True(x > 0 && y > 0, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.BottomLeft: Assert.True(x < 0 && y < 0, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.BottomRight: Assert.True(x > 0 && y < 0, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.Left: Assert.True(x < 0 && Math.Abs(y) < 1e-6, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.Right: Assert.True(x > 0 && Math.Abs(y) < 1e-6, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.Top: Assert.True(y > 0 && Math.Abs(x) < 1e-6, $"{c.Name}: pin 1 at ({x}, {y})"); break;
                case Pin1Position.Bottom: Assert.True(y < 0 && Math.Abs(x) < 1e-6, $"{c.Name}: pin 1 at ({x}, {y})"); break;
            }
        }
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public async Task Courtyard_encloses_every_pad(string example)
    {
        (ComponentDefinition definition, GenerationResult result) = await GenerateAsync(example);
        if (!definition.Wants(OutputKind.PcbLib))
        {
            return;
        }

        PcbLibrary library = await ReadPcbLibAsync(result);
        int courtyard = PcbMechanicalLayer.LayerIdOf(15);
        foreach (PcbComponent c in library.Components.Cast<PcbComponent>())
        {
            var tracks = c.Tracks.Cast<PcbTrack>().Where(t => t.Layer == courtyard).ToList();
            Assert.Equal(4, tracks.Count);
            double minX = tracks.Min(t => Math.Min(t.Start.X.ToMm(), t.End.X.ToMm())), maxX = tracks.Max(t => Math.Max(t.Start.X.ToMm(), t.End.X.ToMm()));
            double minY = tracks.Min(t => Math.Min(t.Start.Y.ToMm(), t.End.Y.ToMm())), maxY = tracks.Max(t => Math.Max(t.Start.Y.ToMm(), t.End.Y.ToMm()));
            foreach (PcbPad p in c.Pads.Cast<PcbPad>())
            {
                double hx = p.SizeTop.X.ToMm() / 2, hy = p.SizeTop.Y.ToMm() / 2, px = p.Location.X.ToMm(), py = p.Location.Y.ToMm();
                Assert.True(px - hx > minX && px + hx < maxX && py - hy > minY && py + hy < maxY, $"{c.Name}: pad {p.Designator} outside the courtyard");
            }
        }
    }
}
