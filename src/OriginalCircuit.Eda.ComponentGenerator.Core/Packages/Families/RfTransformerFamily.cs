using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Core-and-wire RF transformers, baluns and power splitters (Mini-Circuits TC, TCM and TCP;
/// MACOM MABA, MAPD and ETC; request 20261222-0130): a ferrite core glued on a base, its wire run
/// to terminals in two rows at the base's edges. The body is the STEP library's RfTransformer
/// template, whose layout this follows: rows on the left and right, places numbered from 1 at the
/// top of the left side, down the left and up the right (IPC zero orientation).
/// </summary>
/// <remarks>
/// Most of these datasheets draw the rows at the top and bottom, numbered clockwise from pin 1 at
/// the top left (Mini-Circuits DB714: 1-2-3 along the top, 6 under 1). <c>clockwise</c> lays the
/// part out so: rows along the top and bottom, pin 1 at the top left, along the top and back
/// along the bottom. That keeps pin 1 at the top left, which the orientation needs; the body is
/// the template's clockwise layout turned a quarter turn clockwise, which is the same part.
/// The land goals depend on how the terminals are made (terminalStyle):
/// <list type="bullet">
/// <item><c>wrapped</c>: a strip folded round the base's edge and back under it is a three-sided
/// wrap termination, as on a chip component: IPC-7351 (2005) Table 3-5. Its toe fillet climbs the
/// strip on the base's edge; no heel fillet forms under the base.</item>
/// <item><c>castellated</c>: plated half-holes in a laminate base's edge: Table 3-9, as lga offers.</item>
/// <item><c>gull-wing</c>: leads out of a moulded base: Tables 3-2 and 3-3, by pitch.</item>
/// </list>
/// </remarks>
public sealed class RfTransformerFamily : PackageFamily
{
    private static readonly string[] s_styles = ["wrapped", "castellated", "gull-wing"];

    /// <summary>The wrapped strip's thickness when the drawing gives neither c nor E1 (the template's).</summary>
    private const double WrappedThickness = 0.1;

    /// <inheritdoc/>
    public override string Id => "rf-transformer";

    /// <inheritdoc/>
    public override string Title => "RF transformer (ferrite core and wire on a base)";

    /// <inheritdoc/>
    public override string Description =>
        "A wound RF transformer, balun or power splitter: a ferrite core (binocular or ring) glued on a base, its wire run to terminals in two rows at the base's edges " +
        "(Mini-Circuits TC, TCM and TCP; MACOM MABA, MAPD and ETC). Draw it with the rows on the left and right, pin 1 at the top left, numbered down the left and up the right; " +
        "a part numbered clockwise (most of these datasheets: pin 1 at the top left, 1-2-3 along the top) takes params.clockwise true and is laid out with its rows along the top and bottom, as drawn. " +
        "D is the base along the rows, E the width over the terminals across them, E1 the base across them, b the terminals' width, L their length on the underside from their outer edge, e the pitch. " +
        "terminalStyle says how the terminals are made, and sets the IPC goals: wrapped (a strip folded round the base's edge and under it, Table 3-5), castellated (plated half-holes in a laminate base, Table 3-9) or gull-wing (Tables 3-2/3-3). " +
        "The core, glue and wire are cosmetic and default to fill the space the lands leave; params size them where a side view or photograph shows them.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "The base's length along the rows (DB714: B 3.81)"),
        new("E", "The width over the terminals, across the rows (DB714: A 4.06)"),
        new("E1", "The base's width across the rows: E on a castellated base, E − 2c on a wrapped one (either may be given; c defaults to 0.1), required with gull-wing leads", Required: false),
        new("A", "Overall height, the drawing's maximum (DB714: C 4.06)"),
        new("A1", "Stand-off of a gull-wing base's underside (default 0.1)", Required: false),
        new("b", "The terminals' width (DB714: G 0.71)"),
        new("L", "The terminals' length on the underside, from their outer edge; a gull-wing's foot (DB714: E 1.02)"),
        new("c", "Terminal thickness: the wrapped strip, the castellated plating or the gull-wing lead, for the 3D body (defaults: 0.1, 0.035, 0.15)", Required: false),
        new("e", "Pitch along the rows (DB714: D 1.27); needed with more than one terminal a side", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("terminalStyle", ParameterType.String, "How the terminals are made, which sets the land goals: wrapped (the default: a strip folded round the base's edge and back under it, Mini-Circuits' plastic bases), castellated (plated half-holes in a laminate base, MACOM MAPD and MABA) or gull-wing (leads out of a moulded base)", Allowed: s_styles),
        new("pinsPerSide", ParameterType.Integer, "Terminal places on each side, including empty ones (default 3)"),
        new("omit", ParameterType.IntegerList, "Empty places, numbered as if every place were filled"),
        new("numbering", ParameterType.String, "With empty places: sequence (the default: 1, 2, 3, … in order) or places (each terminal keeps its place's number)", Allowed: ["sequence", "places"]),
        new("clockwise", ParameterType.Boolean, "Number clockwise, as most of these datasheets do: pin 1 at the top left, along the top and back along the bottom, the rows laid out along the top and bottom"),
        new("unwired", ParameterType.StringList, "Terminals with no wire to them (a not-connected pin), by number, for the 3D body"),
        new("topLength", ParameterType.Number, "3D body: the terminal's land on the base's top, from its edge, mm (default L; 0.15 E1 for gull-wing leads)"),
        new("castellationDiameter", ParameterType.Number, "3D body: a castellated terminal's half-hole, mm (default 0.6 b)"),
        new("leadExitHeight", ParameterType.Number, "3D body: a gull-wing lead's centre where it leaves the base, mm (default halfway up the base)"),
        new("baseThickness", ParameterType.Number, "3D body: the base's thickness, mm (default 0.17 A; 0.3 A for gull-wing leads)"),
        new("core", ParameterType.String, "3D body: the ferrite core, binocular (the default: two holes, lying on its side) or ring (one hole, standing on its edge)", Allowed: ["binocular", "ring"]),
        new("coreAxis", ParameterType.String, "3D body: the core's holes across the rows (the default, each mouth facing a row) or along them", Allowed: ["across", "along"]),
        new("coreLength", ParameterType.Number, "3D body: the core's length along its holes, mm (default: to fill the space the lands leave)"),
        new("coreWidth", ParameterType.Number, "3D body: the core's width across its holes, mm"),
        new("coreRound", ParameterType.Number, "3D body: the rounding of the core's long edges, mm"),
        new("holeDiameter", ParameterType.Number, "3D body: a binocular core's holes, mm"),
        new("holeSpacing", ParameterType.Number, "3D body: a binocular core's holes centre to centre, mm"),
        new("ringWall", ParameterType.Number, "3D body: a ring core's wall thickness, mm"),
        new("glueThickness", ParameterType.Number, "3D body: the glue under the core, mm (default 0.05; 0 for none)"),
        new("glueSpread", ParameterType.Number, "3D body: how far the glue spreads past the core, mm"),
        new("glueColour", ParameterType.String, "3D body: the glue's colour, #RRGGBB (default red epoxy)"),
        new("wireDiameter", ParameterType.Number, "3D body: the magnet wire's diameter, mm"),
        new("turns", ParameterType.Integer, "3D body: turns on each binocular wall, or over a ring's top (default as many as fit; 0 for none)"),
        new("wireColours", ParameterType.StringList, "3D body: the colours the turns and wires take in turn, #RRGGBB (default copper, red and green enamel)"),
        new("topHatThickness", ParameterType.Number, "3D body: a flat pick-and-place cap on the core, mm (default none); it carries the pin-1 mark"),
        new("topHatLength", ParameterType.Number, "3D body: the top hat across the rows, mm"),
        new("topHatWidth", ParameterType.Number, "3D body: the top hat along the rows, mm"),
        new("topHatColour", ParameterType.String, "3D body: the top hat's colour, #RRGGBB"),
    ];

    /// <summary>The terminal style: wrapped, castellated or gull-wing.</summary>
    public static string Style(PackageDefinition package) => Text(package, "terminalStyle") ?? "wrapped";

    /// <summary>
    /// The terminal thickness the 3D body is built with: c, or on a wrapped base what E and E1
    /// leave, else null for the template's default.
    /// </summary>
    public static double? Thickness(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Dims.TryGetValue("c", out Dimension c))
        {
            return c.Nominal;
        }

        return Style(package) == "wrapped" && package.Dims.TryGetValue("E1", out Dimension e1) && package.Dims.TryGetValue("E", out Dimension e)
            ? Math.Round((e.Nominal - e1.Nominal) / 2, 6)
            : null;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A"), b = reader.Positive("b"), l = reader.Positive("L");
        foreach (string name in new[] { "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        string style = reader.String("terminalStyle", "wrapped") ?? "wrapped";
        int perSide = reader.Int("pinsPerSide", 3);
        IReadOnlyList<int> omit = reader.IntList("omit");
        bool byPlace = reader.String("numbering", "sequence") == "places";
        bool clockwise = reader.Bool("clockwise");
        IReadOnlyList<string> unwired = reader.StringList("unwired");
        foreach (string colour in new[] { "glueColour", "topHatColour" })
        {
            if (reader.String(colour) is string hex && !IsColour(hex))
            {
                reader.Issues.Error(reader.ParamPath(colour), $"'{hex}' is not a colour: use #RRGGBB.");
            }
        }

        IReadOnlyList<string> wires = reader.StringList("wireColours");
        for (int i = 0; i < wires.Count; i++)
        {
            if (!IsColour(wires[i]))
            {
                reader.Issues.Error($"{reader.ParamPath("wireColours")}[{i}]", $"'{wires[i]}' is not a colour: use #RRGGBB.");
            }
        }

        foreach (ParameterSpec spec in Parameters.Where(s => s.Type == ParameterType.Number))
        {
            if (reader.Number(spec.Name) is double v && !(v >= 0 && double.IsFinite(v)))
            {
                reader.Issues.Error(reader.ParamPath(spec.Name), $"{spec.Name} must not be negative.");
            }
        }

        if (reader.Failed)
        {
            return null;
        }

        if (perSide is < 1 or > 32)
        {
            reader.Issues.Error(reader.ParamPath("pinsPerSide"), "pinsPerSide must be from 1 to 32.");
            return null;
        }

        if (omit.Any(o => o < 1 || o > 2 * perSide) || omit.Distinct().Count() >= 2 * perSide)
        {
            reader.Issues.Error(reader.ParamPath("omit"), $"Omitted places must lie between 1 and {2 * perSide}, and leave at least one terminal.");
            return null;
        }

        Dimension pitch = Dimension.Exact(0);
        if (perSide > 1)
        {
            if (reader.OptionalDim("e") is null)
            {
                reader.Issues.Error(reader.DimPath("e"), "The pitch e is needed with more than one terminal a side.");
                return null;
            }

            pitch = reader.Positive("e");
            if (reader.Failed)
            {
                return null;
            }

            if (((perSide - 1) * pitch.Nominal) + b.Nominal > d.Nominal + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("D"), FormattableString.Invariant($"{perSide} terminals {b.Nominal} wide at {pitch.Nominal} pitch don't fit the base's length D {d.Nominal}."));
                return null;
            }
        }
        else if (b.Nominal > d.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("b"), FormattableString.Invariant($"The terminal (b {b.Nominal}) is wider than the base (D {d.Nominal})."));
            return null;
        }

        Dimension? e1 = BaseWidth(reader, style, e);
        if (e1 is null)
        {
            return null;
        }

        if (reader.OptionalDim("A1") is not null && style != "gull-wing")
        {
            reader.Issues.Error(reader.DimPath("A1"), "A1 is a gull-wing base's stand-off: a wrapped or castellated base rests on its terminals.");
            return null;
        }

        // The lands mustn't meet under the base.
        double inner = (e.Nominal / 2) - l.Nominal;
        if (inner <= 0.05)
        {
            reader.Issues.Error(reader.DimPath("L"), FormattableString.Invariant($"The terminals (L {l.Nominal}) reach the middle of the part: at most {(e.Nominal / 2) - 0.1} under each side."));
            return null;
        }

        // Places in the template's order, or for a clockwise part along the top (pin 1 at the
        // left) and back along the bottom: the template's clockwise layout turned a quarter turn.
        IReadOnlyList<LeadPlace> places = clockwise
            ? [.. Along(PackageSide.Top, perSide, pitch.Nominal, ascending: true), .. Along(PackageSide.Bottom, perSide, pitch.Nominal, ascending: false)]
            : LeadLayout.Dual(perSide, pitch.Nominal);
        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet(), byPlace);

        var numbers = rows.Values.SelectMany(r => r).Select(x => x.Designator).ToHashSet(StringComparer.Ordinal);
        for (int i = 0; i < unwired.Count; i++)
        {
            if (!numbers.Contains(unwired[i].Trim()))
            {
                reader.Issues.Error($"{reader.ParamPath("unwired")}[{i}]", $"The part has no terminal '{unwired[i]}': its terminals are {string.Join(", ", numbers.OrderBy(n => int.Parse(n, CultureInfo.InvariantCulture)))}.");
                return null;
            }
        }

        LeadType type = style switch
        {
            "castellated" => LeadType.Castellated,
            "gull-wing" => LeadType.GullWing,
            _ => LeadType.Chip,
        };
        Dimension tip = e.Scale(0.5);
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, type, tip, l, b, r.Value)).ToList();
        Dimension across = e1.Value, along = d;
        return clockwise
            ? new PackageGeometry(Id, along, across, a.Max, leadRows)
            : new PackageGeometry(Id, across, along, a.Max, leadRows);
    }

    /// <summary>The base's width across the rows, by terminal style, or null with an error.</summary>
    private static Dimension? BaseWidth(PackageReader reader, string style, Dimension e)
    {
        Dimension? given = reader.OptionalDim("E1") is not null ? reader.Positive("E1") : null;
        Dimension? c = reader.OptionalDim("c") is not null ? reader.Positive("c") : null;
        if (reader.Failed)
        {
            return null;
        }

        switch (style)
        {
            case "castellated":
                if (given is Dimension g && Math.Abs(g.Nominal - e.Nominal) > 1e-6)
                {
                    reader.Issues.Error(reader.DimPath("E1"), FormattableString.Invariant($"A castellated base is the full width E ({e.Nominal}): its terminals are in its edge. Leave E1 out, or give E1 {e.Nominal}."));
                    return null;
                }

                return e;

            case "gull-wing":
                if (given is not Dimension body)
                {
                    reader.Issues.Error(reader.DimPath("E1"), "A gull-wing base needs its width across the rows, E1: the leads' span E reaches past it.");
                    return null;
                }

                if (body.Nominal >= e.Nominal - 1e-9)
                {
                    reader.Issues.Error(reader.DimPath("E1"), FormattableString.Invariant($"The gull-wing leads' span E ({e.Nominal}) must exceed the base (E1 {body.Nominal})."));
                    return null;
                }

                return body;

            default:
                // A strip folded round the base's edge: E is over the strips, E1 = E − 2c.
                double thickness = c?.Nominal ?? (given is Dimension w ? (e.Nominal - w.Nominal) / 2 : WrappedThickness);
                if (given is Dimension both && c is not null && Math.Abs(both.Nominal + (2 * thickness) - e.Nominal) > 1e-6)
                {
                    reader.Issues.Error(reader.DimPath("E1"), FormattableString.Invariant($"A wrapped strip lies on the base's edge, so E1 + 2c = E: E1 {both.Nominal} and c {thickness} make {both.Nominal + (2 * thickness)}, not E {e.Nominal}. Give one of E1 and c."));
                    return null;
                }

                if (!(thickness > 0))
                {
                    reader.Issues.Error(reader.DimPath("E1"), FormattableString.Invariant($"A wrapped base is narrower than E ({e.Nominal}) by its strips: E1 must be less than E."));
                    return null;
                }

                return given ?? Dimension.Exact(Math.Round(e.Nominal - (2 * thickness), 6));
        }
    }

    /// <summary>Places along the top or bottom, left to right or right to left; the offset is X.</summary>
    private static IEnumerable<LeadPlace> Along(PackageSide side, int count, double pitch, bool ascending)
    {
        for (int j = 0; j < count; j++)
        {
            double x = (j - ((count - 1) / 2.0)) * pitch;
            yield return new LeadPlace(side, Math.Round(ascending ? x : -x, 9));
        }
    }

    private static bool IsColour(string hex) => hex.Length == 7 && hex[0] == '#' && hex.Skip(1).All(Uri.IsHexDigit);

    private static string? Text(PackageDefinition package, string key) =>
        package.Params is not null && package.Params.TryGetValue(key, out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
}
