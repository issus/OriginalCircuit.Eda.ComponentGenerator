using System.Text.Json.Nodes;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// One symbol made with several packages (request 20261221-2330 item 4): the SchLib's ids derive
/// from the part, pins and symbol (and the footprint links it writes), not from the package, so
/// the same symbol content writes the same bytes.
/// </summary>
public class SharedSymbolTests
{
    private static async Task<byte[]> SchLibAsync(Action<JsonObject> edit)
    {
        string path = TestPaths.Example("ti-tlv75533p-dbv.json");
        var definition = (JsonObject)JsonNode.Parse(await File.ReadAllTextAsync(path))!;
        definition["outputs"] = new JsonArray("schlib");
        edit(definition);
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Assert.True(result.Success, string.Join("\n", result.Issues));
        return result.File(GeneratedFileKind.SchLib)!.Content;
    }

    [Fact]
    public async Task A_symbol_does_not_change_with_its_package_s_dimensions()
    {
        byte[] a = await SchLibAsync(_ => { });
        byte[] b = await SchLibAsync(d =>
        {
            JsonObject package = (JsonObject)d["package"]!;
            package["code"] = "DDC0005A";
            package["dims"]!["A"] = new JsonObject { ["min"] = 0.9, ["max"] = 1.1 };
            d["orientation"] = new JsonObject { ["pin1"] = "top-left" };
        });
        Assert.Equal(a, b);
    }

    [Fact]
    public async Task A_different_symbol_gets_different_ids()
    {
        byte[] a = await SchLibAsync(_ => { });
        byte[] b = await SchLibAsync(d => d["part"]!["partNumber"] = "TLV75518PDBVR");
        Assert.NotEqual(a, b);
    }
}
