using System.Xml.Linq;
using OriginalCircuit.Eda.ComponentGenerator.Preview;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

public class PreviewTests
{
    private static async Task<IReadOnlyList<PreviewImage>> PreviewAsync(string example, bool model = true)
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(await File.ReadAllTextAsync(TestPaths.Example(example)));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = model, ModelWidth = 160, ModelHeight = 120 });
    }

    [Fact]
    public async Task Draws_the_symbol_every_footprint_and_the_model()
    {
        IReadOnlyList<PreviewImage> images = await PreviewAsync("ti-tlv75533p-dbv.json");
        Assert.Single(images, i => i.Kind == PreviewKind.Symbol);
        Assert.Equal(["TI SOT-23-5 DBV0005A - IPC L", "TI SOT-23-5 DBV0005A - IPC N", "TI SOT-23-5 DBV0005A - IPC M"], images.Where(i => i.Kind == PreviewKind.Footprint).Select(i => i.Name));
        foreach (PreviewImage svg in images.Where(i => i.MediaType == "image/svg+xml"))
        {
            using var stream = new MemoryStream(svg.Content);
            Assert.Equal("svg", XDocument.Load(stream).Root!.Name.LocalName);
        }

        PreviewImage png = Assert.Single(images, i => i.Kind == PreviewKind.Model);
        Assert.Equal([0x89, (byte)'P', (byte)'N', (byte)'G'], png.Content.Take(4));
    }

    [Fact]
    public async Task Footprints_show_the_designator_of_their_symbol()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(await File.ReadAllTextAsync(TestPaths.Example("ti-tlv75533p-dbv.json")));
        Assert.True(result.Success, string.Join("\n", result.Issues));

        async Task<IReadOnlyList<byte[]>> FootprintsAsync(string? designator) =>
            (await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = false, Designator = designator }))
            .Where(i => i.Kind == PreviewKind.Footprint).Select(i => i.Content).ToList();

        // The symbol's designator is IC?, so its footprints read IC1 as a board would number it.
        IReadOnlyList<byte[]> derived = await FootprintsAsync(null);
        Assert.Equal(await FootprintsAsync("IC1"), derived);
        Assert.NotEqual(await FootprintsAsync("U1"), derived);
    }

    [Fact]
    public async Task Draws_each_part_of_a_multi_part_symbol()
    {
        IReadOnlyList<PreviewImage> images = await PreviewAsync("ti-tlv9002-opamp.json", model: false);
        Assert.Equal([1, 2], images.Where(i => i.Kind == PreviewKind.Symbol).Select(i => i.Part));
    }
}
