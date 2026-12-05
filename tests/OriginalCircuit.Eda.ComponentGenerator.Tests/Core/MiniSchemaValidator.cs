using System.Text.Json;
using System.Text.Json.Nodes;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

/// <summary>
/// A small JSON Schema (2020-12) validator covering the keywords the definition schema uses:
/// type, const, enum, properties, required, additionalProperties, items, minProperties, minimum,
/// oneOf, anyOf, allOf, if/then/else and local $ref. Enough to check examples against the
/// published schema without taking a dependency for it.
/// </summary>
internal sealed class MiniSchemaValidator(JsonObject root)
{
    private static readonly HashSet<string> s_known =
    [
        "$schema", "$id", "$defs", "$ref", "title", "description", "type", "const", "enum", "properties", "required",
        "additionalProperties", "items", "minProperties", "minimum", "oneOf", "anyOf", "allOf", "if", "then", "else", "default",
    ];

    public List<string> Validate(JsonNode? instance)
    {
        var errors = new List<string>();
        Check(root, instance, "$", errors);
        return errors;
    }

    private void Check(JsonNode? schemaNode, JsonNode? value, string path, List<string> errors)
    {
        if (schemaNode is JsonValue b && b.TryGetValue(out bool allow))
        {
            if (!allow)
            {
                errors.Add($"{path}: not allowed");
            }

            return;
        }

        if (schemaNode is not JsonObject schema)
        {
            throw new InvalidOperationException($"Bad schema at {path}");
        }

        foreach (string key in schema.Select(p => p.Key))
        {
            if (!s_known.Contains(key))
            {
                throw new InvalidOperationException($"The validator does not know the keyword '{key}' (at {path}).");
            }
        }

        if (schema["$ref"]?.GetValue<string>() is string reference)
        {
            JsonNode? target = root;
            foreach (string part in reference.TrimStart('#', '/').Split('/'))
            {
                target = target?[part];
            }

            Check(target, value, path, errors);
        }

        if (schema["type"] is JsonNode type)
        {
            string[] types = type is JsonArray a ? [.. a.Select(t => t!.GetValue<string>())] : [type.GetValue<string>()];
            if (!types.Any(t => IsType(value, t)))
            {
                errors.Add($"{path}: expected {string.Join(" or ", types)}");
                return;
            }
        }

        if (schema["const"] is JsonNode c && !JsonNode.DeepEquals(c, value))
        {
            errors.Add($"{path}: must be {c.ToJsonString()}");
        }

        if (schema["enum"] is JsonArray e && !e.Any(x => JsonNode.DeepEquals(x, value)))
        {
            errors.Add($"{path}: {value?.ToJsonString()} is not one of {e.ToJsonString()}");
        }

        if (schema["minimum"] is JsonNode min && value is JsonValue v && v.TryGetValue(out double d) && d < min.GetValue<double>())
        {
            errors.Add($"{path}: below the minimum");
        }

        if (value is JsonObject obj)
        {
            var props = schema["properties"] as JsonObject;
            foreach (JsonNode? r in schema["required"] as JsonArray ?? [])
            {
                if (!obj.ContainsKey(r!.GetValue<string>()))
                {
                    errors.Add($"{path}: missing '{r}'");
                }
            }

            if (schema["minProperties"] is JsonNode mp && obj.Count < mp.GetValue<int>())
            {
                errors.Add($"{path}: too few properties");
            }

            foreach ((string key, JsonNode? child) in obj)
            {
                if (props?[key] is JsonNode p)
                {
                    Check(p, child, $"{path}.{key}", errors);
                }
                else if (schema["additionalProperties"] is JsonNode ap)
                {
                    Check(ap, child, $"{path}.{key}", errors);
                }
            }
        }

        if (value is JsonArray arr && schema["items"] is JsonNode items)
        {
            for (int i = 0; i < arr.Count; i++)
            {
                Check(items, arr[i], $"{path}[{i}]", errors);
            }
        }

        foreach (JsonNode? s in schema["allOf"] as JsonArray ?? [])
        {
            Check(s, value, path, errors);
        }

        if (schema["anyOf"] is JsonArray any && !any.Any(s => Validate(s, value)))
        {
            errors.Add($"{path}: matches none of anyOf");
        }

        if (schema["oneOf"] is JsonArray one && one.Count(s => Validate(s, value)) != 1)
        {
            errors.Add($"{path}: must match exactly one of oneOf");
        }

        if (schema["if"] is JsonNode condition)
        {
            JsonNode? branch = Validate(condition, value) ? schema["then"] : schema["else"];
            if (branch is not null)
            {
                Check(branch, value, path, errors);
            }
        }
    }

    private bool Validate(JsonNode? schema, JsonNode? value)
    {
        var errors = new List<string>();
        Check(schema, value, "$", errors);
        return errors.Count == 0;
    }

    private static bool IsType(JsonNode? value, string type) => type switch
    {
        "null" => value is null,
        "object" => value is JsonObject,
        "array" => value is JsonArray,
        "string" => value is JsonValue s && s.GetValueKind() == JsonValueKind.String,
        "boolean" => value is JsonValue b && b.GetValueKind() is JsonValueKind.True or JsonValueKind.False,
        "number" => value is JsonValue n && n.GetValueKind() == JsonValueKind.Number,
        "integer" => value is JsonValue i && i.GetValueKind() == JsonValueKind.Number && i.TryGetValue(out double x) && Math.Floor(x) == x,
        _ => throw new InvalidOperationException($"Unknown type '{type}'"),
    };
}
