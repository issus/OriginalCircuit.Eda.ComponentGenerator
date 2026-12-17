using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>
/// The JSON Schema (draft 2020-12) of the component definition, generated from the C# input model
/// and the package family registry so the two cannot drift apart. The published copy lives in
/// <c>schemas/component-definition.schema.json</c>; a test keeps it equal to this output.
/// </summary>
public static class DefinitionSchema
{
    /// <summary>The schema's <c>$id</c>.</summary>
    public const string Id = "https://originalcircuit.com/schemas/component-definition/1.0.json";

    /// <summary>The schema as indented JSON text, with a trailing newline.</summary>
    public static string Generate() => Build().ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }).ReplaceLineEndings("\n") + "\n";

    /// <summary>The schema as a JSON node.</summary>
    public static JsonObject Build()
    {
        var exporter = new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) =>
            {
                Type type = Nullable.GetUnderlyingType(context.TypeInfo.Type) ?? context.TypeInfo.Type;
                JsonNode result = type == typeof(Dimension) ? new JsonObject { ["$ref"] = "#/$defs/dimension" } : node;
                if (result is JsonObject o && context.PropertyInfo?.AttributeProvider?.GetCustomAttributes(typeof(System.ComponentModel.DescriptionAttribute), false) is [System.ComponentModel.DescriptionAttribute d, ..])
                {
                    o.Insert(0, "description", d.Description);
                }

                return result;
            },
        };

        var schema = (JsonObject)DefinitionJson.Options.GetJsonSchemaAsNode(typeof(ComponentDefinition), exporter);
        var root = new JsonObject
        {
            ["$schema"] = "https://json-schema.org/draft/2020-12/schema",
            ["$id"] = Id,
            ["title"] = "Component definition",
            ["description"] = "A component's package, land patterns, orientation, pins and symbol options, from which ocgen generates its Altium SchLib, PcbLib and STEP model. All lengths are in millimetres.",
        };
        foreach ((string key, JsonNode? value) in schema.ToList())
        {
            schema.Remove(key);
            root[key] = value;
        }

        root["$defs"] = new JsonObject { ["dimension"] = DimensionSchema() };
        if (root["properties"]?["schemaVersion"] is JsonObject version)
        {
            version["const"] = ComponentDefinition.CurrentSchemaVersion;
        }

        if (root["properties"]?["package"] is JsonObject package)
        {
            AddFamilies(package);
        }

        return root;
    }

    private static JsonObject DimensionSchema() => new()
    {
        ["description"] = "A length in mm: a number (exact), or its limits from the drawing. Give min and max where the drawing shows them; nom defaults to their mean; tol gives nom ± tol; basic gives a basic (boxed) size, exact without a warning.",
        ["oneOf"] = new JsonArray(
            new JsonObject { ["type"] = "number" },
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["min"] = new JsonObject { ["type"] = "number" },
                    ["nom"] = new JsonObject { ["type"] = "number" },
                    ["max"] = new JsonObject { ["type"] = "number" },
                    ["tol"] = new JsonObject { ["type"] = "number", ["minimum"] = 0 },
                    ["basic"] = new JsonObject { ["type"] = "number" },
                },
                ["additionalProperties"] = false,
                ["minProperties"] = 1,
            }),
    };

    /// <summary>The family list and, per family, its dimensions and parameters.</summary>
    private static void AddFamilies(JsonObject package)
    {
        // The package object may be wrapped as nullable ("type": ["object", "null"]); its properties are what matter.
        if (package["properties"] is not JsonObject properties)
        {
            return;
        }

        if (properties["dims"] is JsonObject dimsNode)
        {
            dimsNode["description"] = "The package dimensions, by the symbols of the family's drawing (see the family rules below).";
            dimsNode["additionalProperties"] = new JsonObject { ["$ref"] = "#/$defs/dimension" };
        }

        properties["family"] = new JsonObject
        {
            ["description"] = "The package family; it decides which dims and params apply.",
            ["enum"] = new JsonArray([.. PackageFamilies.All.Select(f => (JsonNode)f.Id)]),
        };

        var rules = new JsonArray();
        foreach (PackageFamily family in PackageFamilies.All)
        {
            var dims = new JsonObject();
            foreach (DimensionSpec d in family.Dimensions)
            {
                dims[d.Name] = new JsonObject { ["$ref"] = "#/$defs/dimension", ["description"] = d.Description };
            }

            var parameters = new JsonObject();
            foreach (ParameterSpec p in family.Parameters)
            {
                parameters[p.Name] = ParameterSchema(p);
            }

            var then = new JsonObject
            {
                ["description"] = family.Description,
                ["properties"] = new JsonObject
                {
                    ["dims"] = new JsonObject
                    {
                        ["properties"] = dims,
                        ["required"] = new JsonArray([.. family.Dimensions.Where(d => d.Required).Select(d => (JsonNode)d.Name)]),
                        ["additionalProperties"] = false,
                    },
                    ["params"] = new JsonObject
                    {
                        ["properties"] = parameters,
                        ["additionalProperties"] = false,
                    },
                },
            };
            string[] requiredParams = [.. family.Parameters.Where(p => p.Required).Select(p => p.Name)];
            if (requiredParams.Length > 0)
            {
                ((JsonObject)then["properties"]!["params"]!)["required"] = new JsonArray([.. requiredParams.Select(n => (JsonNode)n)]);
                then["required"] = new JsonArray("params");
            }

            rules.Add(new JsonObject
            {
                ["if"] = new JsonObject
                {
                    ["properties"] = new JsonObject { ["family"] = new JsonObject { ["const"] = family.Id } },
                    ["required"] = new JsonArray("family"),
                },
                ["then"] = then,
            });
        }

        package["allOf"] = rules;
    }

    private static JsonObject ParameterSchema(ParameterSpec p)
    {
        JsonObject s = p.Type switch
        {
            ParameterType.Integer => new JsonObject { ["type"] = "integer" },
            ParameterType.Boolean => new JsonObject { ["type"] = "boolean" },
            ParameterType.Number => new JsonObject { ["type"] = "number" },
            ParameterType.IntegerList => new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "integer" } },
            ParameterType.StringList => new JsonObject { ["type"] = "array", ["items"] = new JsonObject { ["type"] = "string" } },
            _ => new JsonObject { ["type"] = "string" },
        };
        s["description"] = p.Description;
        if (p.Allowed is { Count: > 0 } allowed)
        {
            s["enum"] = new JsonArray([.. allowed.Select(a => (JsonNode)a)]);
        }

        return s;
    }
}
