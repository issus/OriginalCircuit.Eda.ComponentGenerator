using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Ui;

/// <summary>A dimension as the form edits it: the three text boxes.</summary>
/// <param name="Min">The minimum, or "".</param>
/// <param name="Nom">The nominal value, or "".</param>
/// <param name="Max">The maximum, or "".</param>
public sealed record DimensionText(string Min, string Nom, string Max)
{
    /// <summary>No value.</summary>
    public static DimensionText Empty { get; } = new("", "", "");
}

/// <summary>
/// The definition the browser UI edits. The JSON is the single source of truth: the form reads
/// and writes fields of it, and the raw JSON view shows and replaces it whole, so nothing the form
/// does not know about (land patterns, placements) is lost.
/// </summary>
public sealed class DefinitionDraft
{
    private static readonly JsonSerializerOptions s_indented = new() { WriteIndented = true };

    private JsonObject _root;

    /// <summary>A new, empty definition.</summary>
    public DefinitionDraft()
        : this(new JsonObject { ["schemaVersion"] = ComponentDefinition.CurrentSchemaVersion, ["outputs"] = new JsonArray("schlib", "pcblib", "step"), ["part"] = new JsonObject() })
    {
    }

    private DefinitionDraft(JsonObject root) => _root = root;

    /// <summary>Reads a definition, or returns an error message when it is not a JSON object.</summary>
    public static (DefinitionDraft? Draft, string? Error) Parse(string json)
    {
        try
        {
            return JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = 32, CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true }) is JsonObject o
                ? (new DefinitionDraft(o), null)
                : (null, "The definition must be a JSON object.");
        }
        catch (JsonException ex)
        {
            return (null, $"Not valid JSON: {ex.Message}");
        }
    }

    /// <summary>The definition as indented JSON.</summary>
    public string ToJson() => _root.ToJsonString(s_indented);

    /// <summary>Whether an output is requested.</summary>
    public bool HasOutput(string output) => _root["outputs"] is JsonArray a && a.Any(n => n?.GetValue<string>() == output);

    /// <summary>Requests or drops an output, keeping the canonical order.</summary>
    public void SetOutput(string output, bool on)
    {
        var set = new HashSet<string>(new[] { "schlib", "pcblib", "step" }.Where(HasOutput), StringComparer.Ordinal);
        if (on)
        {
            set.Add(output);
        }
        else
        {
            set.Remove(output);
        }

        _root["outputs"] = new JsonArray(new[] { "schlib", "pcblib", "step" }.Where(set.Contains).Select(s => (JsonNode?)JsonValue.Create(s)).ToArray());
    }

    /// <summary>A part field (manufacturer, partNumber, description, category, datasheet).</summary>
    public string Part(string field) => Text(Object("part")?[field]);

    /// <summary>Sets a part field; an empty value removes it.</summary>
    public void SetPart(string field, string? value) => SetText(Object("part", create: true)!, field, value);

    /// <summary>A symbol field (name, layout, footprint, designatorPrefix).</summary>
    public string Symbol(string field) => Text(Object("symbol")?[field]);

    /// <summary>Sets a symbol field; an empty value removes it, and an empty symbol object goes too.</summary>
    public void SetSymbol(string field, string? value)
    {
        SetText(Object("symbol", create: true)!, field, value);
        if (Object("symbol") is { Count: 0 })
        {
            _root.Remove("symbol");
        }
    }

    /// <summary>The package family, or "".</summary>
    public string Family => Text(Object("package")?["family"]);

    /// <summary>A package field (name, code, footprintName).</summary>
    public string Package(string field) => Text(Object("package")?[field]);

    /// <summary>Sets a package field.</summary>
    public void SetPackage(string field, string? value) => SetText(Object("package", create: true)!, field, value);

    /// <summary>
    /// Chooses the package family. Dimensions and parameters the new family does not read are
    /// dropped, so the definition stays valid for it.
    /// </summary>
    public void SetFamily(string family)
    {
        if (string.IsNullOrEmpty(family))
        {
            _root.Remove("package");
            return;
        }

        JsonObject package = Object("package", create: true)!;
        package["family"] = family;
        if (Packages.PackageFamilies.Find(family) is { } f)
        {
            Prune(package["dims"] as JsonObject, f.Dimensions.Select(d => d.Name));
            Prune(package["params"] as JsonObject, f.Parameters.Select(p => p.Name));
        }
    }

    /// <summary>A dimension's values as text; nom ± tol is shown as its limits.</summary>
    public DimensionText Dimension(string name)
    {
        JsonNode? node = Object("package")?["dims"]?[name];
        if (node is JsonValue v)
        {
            return new DimensionText("", Number(v), "");
        }

        if (node is not JsonObject o)
        {
            return DimensionText.Empty;
        }

        string min = Number(o["min"]), nom = Number(o["nom"]), max = Number(o["max"]);
        if (o["basic"] is JsonValue basic && basic.GetValueKind() == JsonValueKind.Number)
        {
            nom = Number(basic);
        }

        if (o["tol"] is JsonValue t && t.GetValueKind() == JsonValueKind.Number && o["nom"] is JsonValue n && n.GetValueKind() == JsonValueKind.Number)
        {
            double tol = t.GetValue<double>(), centre = n.GetValue<double>();
            min = min.Length > 0 ? min : Format(centre - tol);
            max = max.Length > 0 ? max : Format(centre + tol);
        }

        return new DimensionText(min, nom, max);
    }

    /// <summary>
    /// Sets a dimension from its text boxes: a lone nominal value is written as a number, anything
    /// else as an object. Returns an error message when a box does not hold a number.
    /// </summary>
    public string? SetDimension(string name, DimensionText value)
    {
        ArgumentNullException.ThrowIfNull(value);
        var parsed = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach ((string key, string text) in new[] { ("min", value.Min), ("nom", value.Nom), ("max", value.Max) })
        {
            if (string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double d) || !double.IsFinite(d))
            {
                return $"{name} {key}: '{text}' is not a number (use a point for decimals).";
            }

            parsed[key] = d;
        }

        JsonObject package = Object("package", create: true)!;
        if (parsed.Count == 0)
        {
            (package["dims"] as JsonObject)?.Remove(name);
            return null;
        }

        var dims = package["dims"] as JsonObject ?? new JsonObject();
        package["dims"] = dims;
        dims[name] = parsed.Count == 1 && parsed.TryGetValue("nom", out double nom)
            ? JsonValue.Create(nom)
            : new JsonObject(parsed.Select(p => KeyValuePair.Create(p.Key, (JsonNode?)JsonValue.Create(p.Value))));
        return null;
    }

    /// <summary>A package parameter as text (an integer list as "1, 5").</summary>
    public string Parameter(string name) => Object("package")?["params"]?[name] switch
    {
        JsonArray a => string.Join(", ", a.Select(n => n is JsonValue s && s.GetValueKind() == JsonValueKind.String ? s.GetValue<string>() : n?.ToJsonString())),
        JsonValue v when v.GetValueKind() == JsonValueKind.String => v.GetValue<string>(),
        JsonNode n => n.ToJsonString(),
        null => "",
    };

    /// <summary>Sets a package parameter from text, by its type. Returns an error message for a bad value.</summary>
    public string? SetParameter(string name, Packages.ParameterType type, string? text)
    {
        JsonObject package = Object("package", create: true)!;
        if (string.IsNullOrWhiteSpace(text))
        {
            (package["params"] as JsonObject)?.Remove(name);
            return null;
        }

        JsonNode? value;
        switch (type)
        {
            case Packages.ParameterType.Integer:
                if (!int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int i))
                {
                    return $"{name}: '{text}' is not a whole number.";
                }

                value = i;
                break;
            case Packages.ParameterType.Number:
                if (!double.TryParse(text.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out double x) || !double.IsFinite(x))
                {
                    return $"{name}: '{text}' is not a number.";
                }

                value = x;
                break;
            case Packages.ParameterType.Boolean:
                if (!bool.TryParse(text.Trim(), out bool b))
                {
                    return $"{name}: use true or false.";
                }

                value = b;
                break;
            case Packages.ParameterType.IntegerList:
                var list = new JsonArray();
                foreach (string part in text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries))
                {
                    if (!int.TryParse(part, NumberStyles.Integer, CultureInfo.InvariantCulture, out int n))
                    {
                        return $"{name}: '{part}' is not a whole number.";
                    }

                    list.Add(n);
                }

                value = list;
                break;
            case Packages.ParameterType.StringList:
                value = new JsonArray([.. text.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries).Select(s => (JsonNode)JsonValue.Create(s.Trim())!)]);
                break;
            default:
                value = text.Trim();
                break;
        }

        var parameters = package["params"] as JsonObject ?? new JsonObject();
        package["params"] = parameters;
        parameters[name] = value;
        return null;
    }

    /// <summary>Pin 1's corner or side in the machine frame, or "".</summary>
    public string Pin1 => Text(Object("orientation")?["pin1"]);

    /// <summary>Sets pin 1's corner or side; "" removes the orientation.</summary>
    public void SetPin1(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            _root.Remove("orientation");
            return;
        }

        _root["orientation"] = new JsonObject { ["pin1"] = value };
    }

    /// <summary>The pins as (number, name, role) rows.</summary>
    public IReadOnlyList<(string Number, string Name, string Role)> Pins =>
        _root["pins"] is JsonArray a
            ? a.OfType<JsonObject>().Select(p => (Text(p["number"]), Text(p["name"]), Text(p["role"]))).ToList()
            : [];

    /// <summary>Replaces the pins.</summary>
    public void SetPins(IEnumerable<PinRow> pins)
    {
        ArgumentNullException.ThrowIfNull(pins);
        var array = new JsonArray();
        foreach (PinRow p in pins)
        {
            var pin = new JsonObject { ["number"] = p.Number, ["name"] = p.Name };
            if (p.Role is { Length: > 0 })
            {
                pin["role"] = p.Role;
            }

            if (p.Description is { Length: > 0 })
            {
                pin["description"] = p.Description;
            }

            array.Add(pin);
        }

        if (array.Count == 0)
        {
            _root.Remove("pins");
        }
        else
        {
            _root["pins"] = array;
        }
    }

    /// <summary>
    /// Takes an imported part's definition: its pins replace any there are, its part fields
    /// (manufacturer, part number, parameters) are set where it has them, and a symbol is made.
    /// </summary>
    public void ApplyImport(JsonObject imported)
    {
        ArgumentNullException.ThrowIfNull(imported);
        if (imported["pins"] is JsonArray pins)
        {
            _root["pins"] = pins.DeepClone();
        }

        if (imported["part"] is JsonObject part)
        {
            JsonObject target = Object("part", create: true)!;
            foreach ((string key, JsonNode? value) in part)
            {
                if (key == "parameters" && value is JsonObject parameters && target["parameters"] is JsonObject existing)
                {
                    foreach ((string name, JsonNode? p) in parameters)
                    {
                        existing[name] = p?.DeepClone();
                    }
                }
                else
                {
                    target[key] = value?.DeepClone();
                }
            }
        }

        if (Family.Length == 0)
        {
            // No package yet: the import is symbol-only until one is given.
            SetOutput("pcblib", false);
            SetOutput("step", false);
        }

        SetOutput("schlib", true);
    }

    /// <summary>Sets one pin's role; "" removes it, so the pin is classified from its name.</summary>
    public void SetPinRole(int index, string? role)
    {
        if (_root["pins"] is JsonArray a && index >= 0 && index < a.Count && a[index] is JsonObject pin)
        {
            SetText(pin, "role", role);
        }
    }

    private JsonObject? Object(string name, bool create = false)
    {
        if (_root[name] is JsonObject o)
        {
            return o;
        }

        if (!create)
        {
            return null;
        }

        var made = new JsonObject();
        _root[name] = made;
        return made;
    }

    private static void SetText(JsonObject o, string field, string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            o.Remove(field);
        }
        else
        {
            o[field] = value.Trim();
        }
    }

    private static void Prune(JsonObject? o, IEnumerable<string> keep)
    {
        if (o is null)
        {
            return;
        }

        var allowed = keep.ToHashSet(StringComparer.Ordinal);
        foreach (string key in o.Select(kv => kv.Key).Where(k => !allowed.Contains(k)).ToList())
        {
            o.Remove(key);
        }
    }

    private static string Text(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.String ? v.GetValue<string>() : node?.ToJsonString() ?? "";

    private static string Number(JsonNode? node) =>
        node is JsonValue v && v.GetValueKind() == JsonValueKind.Number ? Format(v.GetValue<double>()) : "";

    private static string Format(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);
}

/// <summary>A pin as pasted.</summary>
/// <param name="Number">Its number.</param>
/// <param name="Name">Its name.</param>
/// <param name="Role">Its role, or null to classify it.</param>
/// <param name="Description">A description, or null.</param>
public sealed record PinRow(string Number, string Name, string? Role, string? Description);

/// <summary>
/// Reads a pin list pasted from a datasheet table or a spreadsheet: one pin per line, the number
/// then the name, then optionally a role (any column that is a known role) and a description.
/// Columns are split on tabs, commas or semicolons, or on spaces when the line has none of those.
/// </summary>
public static class PinListParser
{
    /// <summary>The most pins accepted from one paste.</summary>
    public const int MaxPins = 4096;

    /// <summary>Parses the text; lines that cannot be read are reported, not guessed.</summary>
    public static (IReadOnlyList<PinRow> Pins, IReadOnlyList<string> Errors) Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var pins = new List<PinRow>();
        var errors = new List<string>();
        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            if (pins.Count >= MaxPins)
            {
                errors.Add($"More than {MaxPins} pins; the rest were ignored.");
                break;
            }

            char[] separators = line.Contains('\t', StringComparison.Ordinal) ? ['\t']
                : line.Contains(',', StringComparison.Ordinal) ? [',']
                : line.Contains(';', StringComparison.Ordinal) ? [';']
                : [' '];
            string[] cells = line.Split(separators, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (cells.Length < 2)
            {
                errors.Add($"Line {i + 1}: expected a pin number and a name ('{Shorten(line)}').");
                continue;
            }

            // A header row ("Pin, Name, ...") is skipped.
            if (pins.Count == 0 && cells[0].ToLowerInvariant() is "pin" or "pin no." or "number" or "no." or "#")
            {
                continue;
            }

            string? role = null;
            var rest = new List<string>();
            foreach (string cell in cells.Skip(2))
            {
                if (role is null && Roles.Find(cell.ToLowerInvariant()) is not null)
                {
                    role = cell.ToLowerInvariant();
                }
                else
                {
                    rest.Add(cell);
                }
            }

            string? description = rest.Count == 0 ? null : string.Join(separators[0] == ' ' ? " " : ", ", rest);
            pins.Add(new PinRow(cells[0], cells[1], role, description));
        }

        return (pins, errors);
    }

    private static string Shorten(string s) => s.Length <= 40 ? s : s[..40] + "…";
}
