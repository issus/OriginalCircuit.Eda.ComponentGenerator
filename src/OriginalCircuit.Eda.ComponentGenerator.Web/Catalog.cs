using System.Reflection;
using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator.Web;

/// <summary>A package family as the API describes it.</summary>
public sealed record FamilyInfo(string Id, string Title, string Description, bool TwoTerminal, IReadOnlyList<DimensionInfo> Dimensions, IReadOnlyList<ParameterInfo> Parameters);

/// <summary>A dimension a family reads.</summary>
public sealed record DimensionInfo(string Name, string Description, bool Required);

/// <summary>A parameter a family reads.</summary>
public sealed record ParameterInfo(string Name, string Type, string Description, bool Required, IReadOnlyList<string>? Allowed);

/// <summary>A pin role.</summary>
public sealed record RoleInfo(string Id, string Description, string Side, string Zone);

/// <summary>
/// What the service tells callers about the format: families, roles, layouts, the guides and
/// the example definitions (embedded in this assembly from the repository's examples/ and
/// guides/ folders).
/// </summary>
public static class Catalog
{
    private static readonly Assembly s_assembly = typeof(Catalog).Assembly;

    private static readonly Lazy<IReadOnlyList<(string Name, string Json, string? Family, bool Symbol)>> s_examples = new(() =>
        s_assembly.GetManifestResourceNames().Where(n => n.StartsWith("examples/", StringComparison.Ordinal)).Order(StringComparer.Ordinal)
            .Select(n =>
            {
                string json = Read(n)!;
                using JsonDocument doc = JsonDocument.Parse(json);
                string? family = doc.RootElement.TryGetProperty("package", out JsonElement p) && p.TryGetProperty("family", out JsonElement f) ? f.GetString() : null;
                bool symbol = doc.RootElement.TryGetProperty("outputs", out JsonElement o) && o.EnumerateArray().Any(x => x.GetString() == "schlib");
                return (n["examples/".Length..], json, family, symbol);
            }).ToList());

    /// <summary>Every package family.</summary>
    public static IReadOnlyList<FamilyInfo> Families() => PackageFamilies.All.Select(Describe).ToList();

    /// <summary>One family, or null.</summary>
    public static FamilyInfo? Family(string id) => PackageFamilies.Find(id) is PackageFamily f ? Describe(f) : null;

    /// <summary>The pin roles.</summary>
    public static IReadOnlyList<RoleInfo> PinRoles() =>
        Roles.All.Select(r => new RoleInfo(r.Id, r.Description, r.Side.ToString().ToLowerInvariant(), r.Zone.ToString().ToLowerInvariant())).ToList();

    /// <summary>The symbol layouts.</summary>
    public static IReadOnlyList<(string Id, string Description)> Layouts() => ReferenceDocs.Layouts;

    /// <summary>The example definitions' names.</summary>
    public static IReadOnlyList<string> ExampleNames() => s_examples.Value.Select(e => e.Name).ToList();

    /// <summary>An example definition by name, or null.</summary>
    public static string? Example(string name) => s_examples.Value.FirstOrDefault(e => e.Name == name || e.Name == name + ".json").Json;

    /// <summary>Example definitions for a family.</summary>
    public static IReadOnlyList<(string Name, string Json)> ExamplesFor(string family) =>
        s_examples.Value.Where(e => string.Equals(e.Family, family, StringComparison.OrdinalIgnoreCase)).Select(e => (e.Name, e.Json)).ToList();

    /// <summary>Example definitions that make symbols.</summary>
    public static IReadOnlyList<(string Name, string Json)> SymbolExamples() => s_examples.Value.Where(e => e.Symbol).Select(e => (e.Name, e.Json)).ToList();

    /// <summary>The definition format guide (Markdown).</summary>
    public static string Guide() => Read("guides/definition-format.md") ?? "";

    /// <summary>The definition reference (Markdown).</summary>
    public static string Reference() => ReferenceDocs.Generate();

    /// <summary>The JSON Schema of the definition format.</summary>
    public static string Schema() => DefinitionSchema.Generate();

    /// <summary>The schema version this service reads.</summary>
    public static string SchemaVersion => ComponentDefinition.CurrentSchemaVersion;

    private static FamilyInfo Describe(PackageFamily f) => new(
        f.Id, f.Title, f.Description, f.IsTwoTerminal,
        f.Dimensions.Select(d => new DimensionInfo(d.Name, d.Description, d.Required)).ToList(),
        f.Parameters.Select(p => new ParameterInfo(p.Name, p.Type switch
        {
            ParameterType.Integer => "integer",
            ParameterType.String => "string",
            ParameterType.Boolean => "boolean",
            ParameterType.StringList => "string-list",
            ParameterType.Number => "number",
            _ => "integer-list",
        }, p.Description, p.Required, p.Allowed)).ToList());

    private static string? Read(string name)
    {
        using Stream? stream = s_assembly.GetManifestResourceStream(name);
        if (stream is null)
        {
            return null;
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
