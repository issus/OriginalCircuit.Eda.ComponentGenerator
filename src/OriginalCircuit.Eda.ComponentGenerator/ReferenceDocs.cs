using System.Globalization;
using System.Text;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator;

/// <summary>
/// Writes the reference half of the user documentation (guides/reference.md) from the code
/// itself: every package family with its dimensions and parameters, the pin roles with where
/// the house style places them, and the symbol layouts. A test keeps the committed file equal
/// to this output, as it does for the JSON Schema.
/// </summary>
public static class ReferenceDocs
{
    /// <summary>The symbol layouts and what each draws.</summary>
    public static IReadOnlyList<(string Id, string Description)> Layouts { get; } =
    [
        ("auto", "The same as rectangle."),
        ("rectangle", "A rectangular body: supplies top left, grounds and straps bottom left, inputs left, outputs right. Parts with more pins than symbol.maxPinsPerSide on a side are split, the system pins on part 1 and I/O ports on further parts."),
        ("logic", "A rectangle in which each gate's inputs sit level with its outputs, gates one under another. A gate's inputs read by name (A above B), whatever their pin numbers; a placement order wins. A gate is a pin's group, or the number in its name (1A, A1, 1Y). On a logic part A–F are read as inputs, Y and Q as outputs and OE and G as output enables. symbol.controlPins puts the control pins (set, reset, output enable, clock) in order above the rows."),
        ("opamp", "One triangle per amplifier: + above −, the output at the apex, the supplies on part 1's slopes, a second supply pin 100 mil toward the apex from the first. The triangle is always v2's, 800 mil tall: long supply names come closer to the slopes (50 mil in, down to 30), and names too long to meet across it are a warning. Inputs are found by + or − in the name (IN+, +INA, IN1−, VIN−, \"-In A\") or INP/INN; outputs by OUT (OUTA, 1OUT, \"Out A\"). A pin's channel (or else its group) says which amplifier it belongs to; otherwise the name does (A in +INA and OUTA, 1 in 1IN+). Not-connected pins are hidden. One other pin goes on its amplifier's triangle (by its channel or group), or the first: a shutdown, enable or chip select (or a pin placed on the top) on the upper slope beside the positive supply, on every amplifier's part at the same place, with a second negative supply moved a step toward the apex to clear its name; anything else (a latch, or a pin placed on the left) at the left edge between the inputs. Offset-null pins (NULL, OFFSET NULL, BAL, TRIM, or any pin placed on the bottom), up to three an amplifier, go on its lower slope left of the negative supply, 100 mil apart from x = −100, with their names hidden as datasheets draw them; the negative supplies move toward the apex past them (TI THS4041: NULL at −100 and 0, V− at 100). Any more other pins go on a last, rectangular part."),
        ("comparator", "The same as opamp."),
    ];

    /// <summary>Generates the reference as Markdown.</summary>
    public static string Generate()
    {
        var sb = new StringBuilder();
        sb.Append("# Definition reference\n\n");
        sb.Append("Generated from the code by `ocgen reference`; do not edit by hand. See\n");
        sb.Append("[definition-format.md](definition-format.md) for how a definition is put together.\n\n");

        sb.Append("## Package families\n\n");
        sb.Append("Dimensions are in millimetres, each a number (a basic or nominal value) or an object with any\n");
        sb.Append("of `min`, `nom`, `max` and `tol`, as the drawing gives them.\n\n");
        sb.Append("| Family | Package |\n|---|---|\n");
        foreach (PackageFamily f in PackageFamilies.All)
        {
            sb.Append(CultureInfo.InvariantCulture, $"| [`{f.Id}`](#{f.Id.Replace(" ", "-", StringComparison.Ordinal)}) | {Cell(f.Title)} |\n");
        }

        foreach (PackageFamily f in PackageFamilies.All)
        {
            sb.Append(CultureInfo.InvariantCulture, $"\n### {f.Id}\n\n{f.Title}. {f.Description}\n\n");
            sb.Append(CultureInfo.InvariantCulture, $"{(f.IsTwoTerminal ? "Two-terminal: orientation.pin1 is a side (left, right, top, bottom)." : "orientation.pin1 is a corner (top-left, top-right, bottom-left, bottom-right).")}\n\n");
            sb.Append("| Dimension | Required | Meaning |\n|---|---|---|\n");
            foreach (DimensionSpec d in f.Dimensions)
            {
                sb.Append(CultureInfo.InvariantCulture, $"| `{d.Name}` | {(d.Required ? "yes" : "no")} | {Cell(d.Description)} |\n");
            }

            if (f.Parameters.Count > 0)
            {
                sb.Append("\n| Parameter | Type | Required | Meaning |\n|---|---|---|---|\n");
                foreach (ParameterSpec p in f.Parameters)
                {
                    string allowed = p.Allowed is { Count: > 0 } a ? $" One of: {string.Join(", ", a.Select(v => $"`{v}`"))}." : "";
                    sb.Append(CultureInfo.InvariantCulture, $"| `{p.Name}` | {TypeName(p.Type)} | {(p.Required ? "yes" : "no")} | {Cell(p.Description)}{allowed} |\n");
                }
            }
        }

        sb.Append("\n## Pin roles\n\n");
        sb.Append("A pin's `role` decides where the symbol puts it. Bus roles may name the signal (`bus.spi.sck`,\n");
        sb.Append("`bus.i2c.sda`), which orders the bus's pins canonically. A pin without a role is classified\n");
        sb.Append("from its name; the report lists every such decision, and a name the classifier cannot\n");
        sb.Append("settle is an error asking for the role.\n\n");
        sb.Append("| Role | Side | Zone | Meaning |\n|---|---|---|---|\n");
        foreach (PinRole r in Roles.All)
        {
            sb.Append(CultureInfo.InvariantCulture, $"| `{r.Id}` | {r.Side.ToString().ToLowerInvariant()} | {r.Zone.ToString().ToLowerInvariant()} | {Cell(r.Description)} |\n");
        }

        sb.Append("\n## Symbol layouts\n\n| Layout | Draws |\n|---|---|\n");
        foreach ((string id, string description) in Layouts)
        {
            sb.Append(CultureInfo.InvariantCulture, $"| `{id}` | {Cell(description)} |\n");
        }

        return sb.ToString();
    }

    private static string TypeName(ParameterType type) => type switch
    {
        ParameterType.Integer => "integer",
        ParameterType.String => "string",
        ParameterType.Boolean => "boolean",
        ParameterType.StringList => "string list",
        ParameterType.Number => "number",
        _ => "integer list",
    };

    private static string Cell(string text) => text.Replace("|", "\\|", StringComparison.Ordinal).Replace("\n", " ", StringComparison.Ordinal);
}
