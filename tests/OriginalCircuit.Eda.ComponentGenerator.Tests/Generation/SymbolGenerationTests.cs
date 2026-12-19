using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>Symbol-only requests, and the pin ↔ pad checks.</summary>
public class SymbolGenerationTests
{
    private static async Task<byte[]> FootprintLibraryAsync()
    {
        JsonNode d = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json")))!;
        d["outputs"] = new JsonArray("pcblib");
        d.AsObject().Remove("pins");
        GenerationResult r = await new ComponentGenerator().GenerateAsync(d.ToJsonString());
        Assert.True(r.Success, string.Join("\n", r.Issues));
        return r.File(GeneratedFileKind.PcbLib)!.Content;
    }

    private static string SymbolOnly(int pins, string? footprint)
    {
        JsonNode d = JsonNode.Parse(File.ReadAllText(TestPaths.Example("ti-tlv75533p-dbv.json")))!;
        d["outputs"] = new JsonArray("schlib");
        d.AsObject().Remove("package");
        d.AsObject().Remove("orientation");
        var list = d["pins"]!.AsArray();
        if (pins > list.Count)
        {
            list.Add(new JsonObject { ["number"] = "6", ["name"] = "NC" });
        }

        if (footprint is not null)
        {
            d["symbol"] = new JsonObject { ["footprint"] = footprint };
        }

        return d.ToJsonString();
    }

    [Fact]
    public async Task Symbol_only_needs_no_package_and_links_the_named_footprint()
    {
        GenerationResult r = await new ComponentGenerator().GenerateAsync(SymbolOnly(5, "TI SOT-23-5 DBV0005A"));
        Assert.True(r.Success, string.Join("\n", r.Issues));
        Assert.Null(r.File(GeneratedFileKind.PcbLib));
        using var stream = new MemoryStream(r.File(GeneratedFileKind.SchLib)!.Content);
        var library = (SchLibrary)await AltiumLibrary.OpenSchLibAsync(stream);
        var component = (SchComponent)library.Components.Single();
        SchImplementation link = Assert.Single(component.Implementations.Cast<SchImplementation>());
        Assert.Equal("TI SOT-23-5 DBV0005A", link.ModelName);
        Assert.True(link.IsCurrent);
        Assert.Equal("TI TLV75533PDBV", r.Manifest!.Symbol!.Name.Replace(" SOT-23-5", "", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Pins_are_checked_against_an_existing_footprint()
    {
        byte[] library = await FootprintLibraryAsync();
        var generator = new ComponentGenerator();

        GenerationResult ok = await generator.GenerateAsync(SymbolOnly(5, "TI SOT-23-5 DBV0005A-N"), new GenerationInputs { FootprintLibrary = library });
        Assert.True(ok.Success, string.Join("\n", ok.Issues));

        GenerationResult extraPin = await generator.GenerateAsync(SymbolOnly(6, "TI SOT-23-5 DBV0005A-N"), new GenerationInputs { FootprintLibrary = library });
        Assert.Contains(extraPin.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "pins" && i.Message.Contains("no pad for pin 6", StringComparison.Ordinal));

        GenerationResult missing = await generator.GenerateAsync(SymbolOnly(5, "NOPE"), new GenerationInputs { FootprintLibrary = library });
        Assert.Contains(missing.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "symbol.footprint");

        GenerationResult garbage = await generator.GenerateAsync(SymbolOnly(5, "X"), new GenerationInputs { FootprintLibrary = [1, 2, 3, 4] });
        Assert.Contains(garbage.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "symbol.footprintLibrary");
    }

    [Fact]
    public async Task Unnamed_land_patterns_of_one_package_are_checked_without_a_name()
    {
        // Request 20261219-1030: a PcbLib with the IPC levels (and the manufacturer's land pattern)
        // of one package shares its pad numbers, so the symbol needs no symbol.footprint to check.
        byte[] library = await FootprintLibraryAsync();
        using (var stream = new MemoryStream(library))
        {
            Assert.True(((PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream)).Components.Count() > 1);
        }

        var generator = new ComponentGenerator();
        GenerationResult ok = await generator.GenerateAsync(SymbolOnly(5, null), new GenerationInputs { FootprintLibrary = library });
        Assert.True(ok.Success, string.Join("\n", ok.Issues));

        GenerationResult extraPin = await generator.GenerateAsync(SymbolOnly(6, null), new GenerationInputs { FootprintLibrary = library });
        Assert.Contains(extraPin.Issues, i => i.Severity == IssueSeverity.Error && i.Path == "pins" && i.Message.Contains("no pad for pin 6", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Generated_footprints_are_checked_against_the_pins()
    {
        JsonNode d = JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json")))!;
        d["pins"]!.AsArray().RemoveAt(3);
        GenerationResult r = await new ComponentGenerator().GenerateAsync(d.ToJsonString());
        Assert.True(r.Success, string.Join("\n", r.Issues));
        Assert.Contains(r.Issues, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("pad 4 has no symbol pin", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Symbol_output_is_deterministic_in_structure()
    {
        string json = await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json"));
        GenerationResult a = await new ComponentGenerator().GenerateAsync(json);
        GenerationResult b = await new ComponentGenerator().GenerateAsync(json);
        async Task<string> Dump(GenerationResult r)
        {
            using var s = new MemoryStream(r.File(GeneratedFileKind.SchLib)!.Content);
            return Altium.AltiumTextDump.Dump((SchLibrary)await AltiumLibrary.OpenSchLibAsync(s), new Altium.AltiumTextDump.Options(IncludeDefaults: true));
        }

        Assert.Equal(await Dump(a), await Dump(b));
    }
}
