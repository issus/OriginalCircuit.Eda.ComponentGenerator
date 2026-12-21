using System.Text.Json;
using System.Text.Json.Serialization;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>Reads and writes component definitions as JSON.</summary>
public static class DefinitionJson
{
    /// <summary>The largest definition accepted, in bytes (a 2,000-pin part is well under this).</summary>
    public const int MaxBytes = 4 * 1024 * 1024;

    /// <summary>
    /// The serializer options for definitions: camelCase names, comments and trailing commas
    /// allowed (agents and people write these by hand), and unknown properties rejected so a
    /// misspelt field is reported instead of silently ignored.
    /// </summary>
    public static JsonSerializerOptions Options { get; } = CreateOptions();

    private static JsonSerializerOptions CreateOptions()
    {
        var o = new JsonSerializerOptions
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = null,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
            WriteIndented = true,
            MaxDepth = 32,
        };
        o.MakeReadOnly(populateMissingResolver: true);
        return o;
    }

    /// <summary>
    /// Parses a definition. A syntax or type error is reported as an error issue with the JSON
    /// path where it occurred, and the result is null.
    /// </summary>
    public static ComponentDefinition? Parse(string json, IssueList issues)
    {
        ArgumentNullException.ThrowIfNull(json);
        ArgumentNullException.ThrowIfNull(issues);
        if (json.Length > MaxBytes)
        {
            issues.Error("", $"The definition is larger than {MaxBytes / (1024 * 1024)} MB.");
            return null;
        }

        try
        {
            ComponentDefinition? definition = JsonSerializer.Deserialize<ComponentDefinition>(json, Options);
            if (definition is null)
            {
                issues.Error("", "The definition is empty (null).");
            }

            return definition;
        }
        catch (JsonException ex)
        {
            issues.Error(CleanPath(ex.Path), Describe(ex));
            return null;
        }
    }

    /// <summary>Writes a definition as indented JSON.</summary>
    public static string Write(ComponentDefinition definition) => JsonSerializer.Serialize(definition, Options);

    /// <summary>Turns "$.package.dims.E1" into "package.dims.E1".</summary>
    public static string CleanPath(string? path) =>
        string.IsNullOrEmpty(path) || path == "$" ? "" : path.StartsWith("$.", StringComparison.Ordinal) ? path[2..] : path.TrimStart('$');

    /// <summary>
    /// What a value should have been, for System.Text.Json's "could not be converted to {type}": an
    /// enum's accepted names (request 20261222-0100 item 5: "openCollector" for open-collector), or
    /// the kind of value; null for any other message.
    /// </summary>
    private static string? Expected(string text)
    {
        const string Marker = "could not be converted to ";
        int at = text.IndexOf(Marker, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        string name = text[(at + Marker.Length)..].TrimEnd('.', ' ');
        if (name.StartsWith("System.Nullable`1[", StringComparison.Ordinal) && name.EndsWith(']'))
        {
            name = name["System.Nullable`1[".Length..^1];
        }

        Type? type = typeof(DefinitionJson).Assembly.GetType(name) ?? Type.GetType(name);
        if (type is { IsEnum: true })
        {
            IEnumerable<string> names = type.GetFields(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static)
                .Select(f => f.GetCustomAttributes(typeof(JsonStringEnumMemberNameAttribute), false).OfType<JsonStringEnumMemberNameAttribute>().FirstOrDefault()?.Name ?? f.Name);
            return $"Not an accepted value: use one of {string.Join(", ", names)}.";
        }

        return type == typeof(double) || type == typeof(decimal) || type == typeof(float) ? "Expected a number."
            : type == typeof(int) || type == typeof(long) ? "Expected a whole number."
            : type == typeof(bool) ? "Expected true or false."
            : type == typeof(string) ? "Expected a string (in quotes)."
            : null;
    }

    private static string Describe(JsonException ex)
    {
        string message = ex.Message;

        // System.Text.Json appends "Path: $... | LineNumber: .." to its own messages; the path is
        // reported separately, so keep the human part and the line number.
        int cut = message.IndexOf(" Path: ", StringComparison.Ordinal);
        string text = cut >= 0 ? message[..cut] : message;
        if (text.Contains("could not be mapped to any .NET member", StringComparison.Ordinal))
        {
            text = "Unknown property. Check the spelling against the schema (property names are camelCase).";
        }
        else if (Expected(text) is string expected)
        {
            text = expected;
        }

        return ex.LineNumber is long line ? $"{text} (line {line + 1})" : text;
    }
}
