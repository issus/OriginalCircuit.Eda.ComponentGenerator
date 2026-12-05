using System.Text.Json;
using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

/// <summary>The published JSON Schema matches the C# model, and the examples conform to it.</summary>
public class DefinitionSchemaTests
{
    private static readonly string SchemaPath = Path.Combine(TestPaths.Root, "schemas", "component-definition.schema.json");

    private static readonly JsonDocumentOptions Lenient = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    [Fact]
    public void Published_schema_matches_the_model()
    {
        string generated = DefinitionSchema.Generate();
        if (Environment.GetEnvironmentVariable("OCGEN_UPDATE_GOLDEN") == "1")
        {
            File.WriteAllText(SchemaPath, generated);
        }

        Assert.True(File.Exists(SchemaPath), "Run 'ocgen schema > schemas/component-definition.schema.json'.");
        Assert.Equal(generated, File.ReadAllText(SchemaPath).ReplaceLineEndings("\n"));
    }

    public static TheoryData<string> Examples() => ExampleData();

    private static TheoryData<string> ExampleData()
    {
        var data = new TheoryData<string>();
        foreach (string f in Directory.GetFiles(TestPaths.Examples, "*.json").Order(StringComparer.Ordinal))
        {
            data.Add(Path.GetFileName(f));
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(Examples))]
    public void Examples_conform_to_the_schema(string example)
    {
        var validator = new MiniSchemaValidator((JsonObject)JsonNode.Parse(DefinitionSchema.Generate())!);
        JsonNode? instance = JsonNode.Parse(File.ReadAllText(TestPaths.Example(example)), documentOptions: Lenient);
        Assert.Empty(validator.Validate(instance));
    }

    [Theory]
    [InlineData("""{ "outputs": ["pcblib"], "package": { "family": "soic", "dims": { "D": 1 } } }""", "missing 'E1'")]
    [InlineData("""{ "outputs": ["pcblib"], "package": { "family": "soic", "dims": { "Q": 1 } } }""", "$.package.dims.Q")]
    [InlineData("""{ "outputs": ["gerber"] }""", "$.outputs[0]")]
    [InlineData("""{ "package": { "family": "nope" } }""", "$.package.family")]
    [InlineData("""{ "package": { "family": "chip-resistor", "dims": { "L": { "min": 1, "typ": 2 } } } }""", "$.package.dims.L")]
    [InlineData("""{ "pakage": {} }""", "$.pakage")]
    public void Schema_rejects_bad_definitions(string json, string expected)
    {
        var validator = new MiniSchemaValidator((JsonObject)JsonNode.Parse(DefinitionSchema.Generate())!);
        List<string> errors = validator.Validate(JsonNode.Parse(json));
        Assert.Contains(errors, e => e.Contains(expected, StringComparison.Ordinal));
    }
}
