using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// A pads-only dfn (terminals: []) takes a pin-1 band at the end nearest its first pad (request
/// 20261222-0115 item 3, STEP 783c9c4).
/// </summary>
public class PadsOnlyBandTests
{
    private static async Task<GenerationResult> GenerateAsync(bool band)
    {
        var definition = (JsonObject)JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("epc-epc2366-pqfn-bars.json")))!;
        definition["outputs"] = new JsonArray("pcblib", "step");
        if (band)
        {
            definition["package"]!["body"] = new JsonObject { ["pin1Band"] = true };
        }

        return await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
    }

    [Fact]
    public async Task A_pads_only_dfn_takes_the_band()
    {
        GenerationResult plain = await GenerateAsync(band: false);
        GenerationResult banded = await GenerateAsync(band: true);
        Assert.True(banded.Success, string.Join("\n", banded.Issues));
        Assert.DoesNotContain(banded.Issues, i => i.Severity == IssueSeverity.Warning && i.Path.StartsWith("package.body", StringComparison.Ordinal));
        Assert.NotEqual(plain.File(GeneratedFileKind.Step)!.Content, banded.File(GeneratedFileKind.Step)!.Content);
    }
}
