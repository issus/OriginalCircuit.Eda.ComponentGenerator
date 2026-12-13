using System.Text.Json.Nodes;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// The same definition writes the same bytes, every time; two parts that share a package write the
/// same footprint library, byte for byte: its ids derive from the package, land patterns,
/// orientation, maker and category, not the rest of the part (request 20261213-1430).
/// </summary>
public class SharedPackageTests
{
    private static JsonNode Example() => JsonNode.Parse(File.ReadAllText(TestPaths.Example("ti-ua78l09-to92.json")))!;

    private static async Task<GenerationResult> GenerateAsync(JsonNode definition) => await new ComponentGenerator().GenerateAsync(definition.ToJsonString());

    private static async Task<(string Name, string Dump)> PcbLibAsync(JsonNode definition)
    {
        GeneratedFile file = (await GenerateAsync(definition)).File(GeneratedFileKind.PcbLib)!;
        using var stream = new MemoryStream(file.Content);
        var library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream);
        Assert.Empty(library.Diagnostics);
        return (file.Name, AltiumTextDump.Dump(library));
    }

    [Fact]
    public async Task Parts_sharing_a_package_write_the_same_footprint_library()
    {
        JsonNode other = Example();
        other["part"]!["partNumber"] = "UA78L05ACLPR";
        other["part"]!["description"] = "Another output voltage on the same package";
        other["pins"]![0]!["name"] = "IN_OTHER";

        (string name, string dump) = await PcbLibAsync(Example());
        (string otherName, string otherDump) = await PcbLibAsync(other);
        Assert.Equal(name, otherName);
        Assert.Equal(dump, otherDump);
        Assert.Equal((await GenerateAsync(Example())).File(GeneratedFileKind.PcbLib)!.Content, (await GenerateAsync(other)).File(GeneratedFileKind.PcbLib)!.Content);
    }

    [Fact]
    public async Task The_same_definition_writes_the_same_bytes()
    {
        GenerationResult first = await GenerateAsync(Example());
        await Task.Delay(1100);
        GenerationResult second = await GenerateAsync(Example());
        Assert.Equal(first.Files.Select(f => f.Name), second.Files.Select(f => f.Name));
        Assert.Contains(first.Files, f => f.Kind == GeneratedFileKind.SchLib);
        Assert.Contains(first.Files, f => f.Kind == GeneratedFileKind.PcbLib);
        foreach ((GeneratedFile a, GeneratedFile b) in first.Files.Zip(second.Files))
        {
            Assert.True(a.Content.AsSpan().SequenceEqual(b.Content), $"{a.Name} differs between runs");
        }
    }

    [Fact]
    public async Task Another_package_gets_other_ids()
    {
        JsonNode other = Example();
        other["landPatterns"]!["manufacturer"]!["source"] = "another revision of the land pattern";
        (_, string dump) = await PcbLibAsync(Example());
        (_, string otherDump) = await PcbLibAsync(other);
        Assert.NotEqual(dump, otherDump);
    }
}
