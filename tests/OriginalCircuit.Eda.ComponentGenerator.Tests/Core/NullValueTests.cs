using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

/// <summary>
/// A null where a definition has no use for one, found with request 20261224-0650: a null list entry
/// threw instead of giving an error, as did a null for outputs, part or package.dims.
/// </summary>
public class NullValueTests
{
    [Theory]
    [InlineData("""{ "package": { "keepouts": [ { "width": 1, "height": 1 }, null ] } }""", "package.keepouts[1]")]
    [InlineData("""{ "package": { "holes": [ null ] } }""", "package.holes[0]")]
    [InlineData("""{ "pins": [ null ] }""", "pins[0]")]
    [InlineData("""{ "landPatterns": { "manufacturer": { "pads": [ { "outline": [ [0, 0], null ] } ] } } }""", "landPatterns.manufacturer.pads[0].outline[1]")]
    public void A_null_list_entry_is_an_error_at_its_place(string json, string path)
    {
        var issues = new IssueList();
        Assert.Null(DefinitionJson.Parse(json, issues));
        Issue issue = Assert.Single(issues.All);
        Assert.Equal((IssueSeverity.Error, path), (issue.Severity, issue.Path));
        Assert.Contains("may not be null", issue.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_null_for_a_property_that_takes_none_leaves_it_out()
    {
        var issues = new IssueList();
        ComponentDefinition left = DefinitionJson.Parse("""{ "package": { "family": "custom" } }""", issues)!;
        ComponentDefinition given = DefinitionJson.Parse("""{ "outputs": null, "part": null, "package": { "family": "custom", "dims": null } }""", issues)!;
        Assert.Empty(issues.All);
        Assert.Equal(DefinitionJson.Write(left), DefinitionJson.Write(given));
    }

    /// <summary>A null in every place of a definition, one at a time, gives a result or an error, never an exception.</summary>
    [Theory]
    [MemberData(nameof(Examples))]
    public async Task No_null_throws(string example)
    {
        string json = await File.ReadAllTextAsync(Path.Combine(TestPaths.Examples, example));
        JsonNode root = JsonNode.Parse(json, documentOptions: new() { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true })!;
        var generator = new ComponentGenerator();
        foreach (string path in Places(root).Select(n => n.GetPath()).ToList())
        {
            JsonNode copy = root.DeepClone();
            JsonNode at = Places(copy).First(n => n.GetPath() == path);
            if (at.Parent is JsonObject parent)
            {
                parent[at.GetPropertyName()] = null;
            }
            else
            {
                ((JsonArray)at.Parent!)[at.GetElementIndex()] = null;
            }

            Exception? thrown = Record.Exception(() => generator.Validate(copy.ToJsonString()));
            Assert.True(thrown is null, $"{path}: {thrown}");
        }
    }

    public static TheoryData<string> Examples() => new(Directory.GetFiles(TestPaths.Examples, "*.json").Select(f => Path.GetFileName(f)).Order(StringComparer.Ordinal));

    private static IEnumerable<JsonNode> Places(JsonNode node)
    {
        IEnumerable<JsonNode?> children = node switch
        {
            JsonObject o => o.Select(p => p.Value),
            JsonArray a => a,
            _ => [],
        };
        return children.OfType<JsonNode>().SelectMany(c => Places(c).Prepend(c));
    }
}
