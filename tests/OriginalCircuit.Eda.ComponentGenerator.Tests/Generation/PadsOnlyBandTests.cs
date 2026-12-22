using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// A pads-only dfn (terminals: []) has no edge terminals to place a pin-1 band by (request
/// 20261222-0115 item 3): the band is refused at its own path, pointing to pin1MarkAt.
/// </summary>
public class PadsOnlyBandTests
{
    [Fact]
    public async Task A_pads_only_dfn_refuses_the_band_and_points_to_pin1MarkAt()
    {
        var definition = (JsonObject)JsonNode.Parse(await File.ReadAllTextAsync(TestPaths.Example("epc-epc2366-pqfn-bars.json")))!;
        definition["outputs"] = new JsonArray("pcblib", "step");
        definition["package"]!["body"] = new JsonObject { ["pin1Band"] = true };
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition.ToJsonString());
        Issue error = Assert.Single(result.Issues, i => i.Severity == IssueSeverity.Error);
        Assert.Equal("package.body.pin1Band", error.Path);
        Assert.Contains("pin1MarkAt", error.Message, StringComparison.Ordinal);
    }
}
