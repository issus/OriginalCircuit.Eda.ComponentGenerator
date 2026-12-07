using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>Footprint names: the IPC density letter suffix and Altium's 31-character limit.</summary>
public class FootprintNameTests
{
    /// <summary>The SOT-23-5 LDO example with its package renamed.</summary>
    private static string Definition(string name, string code, string? footprintName = null)
    {
        JsonNode node = JsonNode.Parse(File.ReadAllText(TestPaths.Example("ti-tlv75533p-dbv.json")))!;
        node["package"]!["name"] = name;
        node["package"]!["code"] = code;
        if (footprintName is not null)
        {
            node["package"]!["footprintName"] = footprintName;
        }

        return node.ToJsonString();
    }

    [Fact]
    public async Task IPC_variants_end_in_the_density_letter_and_keep_the_pin_count()
    {
        // TI DYY0016A: 26 characters of base name leave room for the 2-character suffix. (The
        // example gives no manufacturer land pattern, so there are only the IPC levels.)
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition("SOT-23-THIN-16", "DYY0016A"));
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.Equal(
            ["TI SOT-23-THIN-16 DYY0016A-L", "TI SOT-23-THIN-16 DYY0016A-N", "TI SOT-23-THIN-16 DYY0016A-M"],
            result.Manifest!.Footprints.Select(f => f.Name));
    }

    [Fact]
    public async Task A_name_longer_than_Altium_keeps_is_refused_with_the_room_the_base_has()
    {
        // 30 characters of base: the IPC names (32) are too long for Altium.
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition("SOT-23-THIN-16X", "DYY0016AXXX"));
        Assert.False(result.Success);
        Issue error = Assert.Single(result.Issues, i => i.Severity == IssueSeverity.Error);
        Assert.Equal("package.name", error.Path);
        Assert.Contains("'TI SOT-23-THIN-16X DYY0016AXXX-L' (32)", error.Message, StringComparison.Ordinal);
        Assert.Contains("is 30 characters and may be at most 29", error.Message, StringComparison.Ordinal);
        Assert.Null(result.File(GeneratedFileKind.PcbLib));
    }

    [Fact]
    public async Task An_explicit_footprint_name_is_held_to_the_same_limit()
    {
        GenerationResult result = await new ComponentGenerator().GenerateAsync(Definition("SOT-23-5", "DBV0005A", footprintName: new string('X', 32)));
        Issue error = Assert.Single(result.Issues, i => i.Severity == IssueSeverity.Error);
        Assert.Equal("package.footprintName", error.Path);
        Assert.Contains("may be at most 29", error.Message, StringComparison.Ordinal);
    }
}
