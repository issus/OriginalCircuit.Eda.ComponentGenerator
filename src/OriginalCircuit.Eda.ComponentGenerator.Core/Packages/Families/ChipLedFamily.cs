using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>How a chip LED sits on the board.</summary>
public enum ChipLedMounting
{
    /// <summary>Flat, the lens up: a top-emitting part.</summary>
    Top,

    /// <summary>Upside down, the lens down through a hole in the board: a reverse-mount part.</summary>
    Reverse,

    /// <summary>Standing on one long edge, the lens facing −Y: a right-angle (side-view) part.</summary>
    RightAngle,
}

/// <summary>
/// Chip LEDs (EIA 0603, 0805, 1206, multi-colour 1010 and their kind): a laminate substrate with a
/// termination at each end, or three or four for a multi-colour part, under a moulded lens, built
/// as the STEP library's ChipLed template builds them. Mounted flat (top-emitting), upside down
/// through a hole in the board (reverse-mount) or standing on an edge (right-angle).
/// </summary>
/// <remarks>
/// The lands:
/// <list type="bullet">
/// <item>Top-emitting: IPC-7351's chip rule (Tables 3-5 and 3-6, split at 1608), or the
/// bottom-only rule (Table 3-8) for pads on the underside only.</item>
/// <item>Reverse-mount: IPC-7351 has no rule for it. The part solders by the terminations on its
/// lens face, which wrap round its ends as a chip's do, so the chip rule is applied to them (T2),
/// and the report says so.</item>
/// <item>Right-angle (side view): IPC-7351 has no rule, and the part solders only by the edges of
/// its terminations, so the only footprint is the manufacturer's.</item>
/// </list>
/// </remarks>
public sealed class ChipLedFamily : PackageFamily
{
    /// <summary>The smallest gap the template leaves between terminations on one end.</summary>
    private const double TerminationGap = 0.05;

    private static readonly string[] s_mountings = ["top", "reverse", "right-angle"];

    private static readonly Regex s_designator = new("^[A-Za-z0-9]{1,6}$", RegexOptions.CultureInvariant);

    /// <inheritdoc/>
    public override string Id => "chip-led";

    /// <inheritdoc/>
    public override string Title => "Chip LED";

    /// <inheritdoc/>
    public override string Description =>
        "Chip LED: a substrate with terminations at its ends under a moulded lens, mounted top-emitting, reverse-mount (through a hole in the board) or right-angle (side view). " +
        "Drawn as built flat, the terminations at the left and right ends: by default two as wide as the part, pin 1 the cathode on the left (anodeFirst numbers the anode 1). " +
        "A multi-colour part lists its terminations in package.terminals, in pin order, with params.pinFunctions; with three or four, orientation.pin1 is a corner.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Length over the terminations (X)"),
        new("W", "Width (Y)"),
        new("A", "Height built flat: the substrate and the lens"),
        new("T", "Termination length along the underside, from each end"),
        new("T2", "Termination length along the top (the lens face), from each end: a reverse-mount part solders by these (default T)", Required: false),
        new("S", "Substrate thickness (the drawing's PC board; for the 3D body and a reverse-mount part's height; default min(0.5, 0.4 A))", Required: false),
        new("d", "Castellation diameter (for the 3D body; 0 for plain ends)", Required: false),
        new("c", "Plating thickness (for the 3D body)", Required: false),
        new("L1", "Lens length along X where it meets the substrate (for the 3D body)", Required: false),
        new("L2", "Block lens length along X at its top (for the 3D body)", Required: false),
        new("W1", "Lens width along Y (for the 3D body; default W)", Required: false),
        new("R", "Radius rounding a block lens's top edges (for the 3D body; 0 for sharp)", Required: false),
        new("M", "Bottom mark size: the bar's width, the triangle's length or the tab's side (for the 3D body)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("mounting", ParameterType.String, "How it sits on the board: top (top-emitting, the default), reverse (the lens through a hole in the board) or right-angle (standing on an edge, the lens facing -Y)", Allowed: s_mountings),
        new("anodeFirst", ParameterType.Boolean, "Whether pin 1 is the anode (on the left), as some makers number them; default false (pin 1 the cathode). For the default two terminations only"),
        new("pinFunctions", ParameterType.StringList, "What each pin is, in pin order (default K, A; A, K with anodeFirst), such as [\"A\", \"R\", \"G\", \"B\"]: the pads take them as designators when they are distinct, 1 to 6 letters or digits"),
        new("wrapRound", ParameterType.Boolean, "Whether the terminations wrap round the ends (default true); otherwise they are pads on the underside only"),
        new("lens", ParameterType.String, "The lens's shape, for the 3D body: block (the default) or dome", Allowed: ["block", "dome"]),
        new("fill", ParameterType.String, "What the lens is, for the 3D body: clear (the default), diffused or phosphor", Allowed: ["clear", "diffused", "phosphor"]),
        new("bottomMark", ParameterType.String, "The polarity mark on the underside, for the 3D body: bar (the default), triangle, tab or none", Allowed: ["none", "bar", "triangle", "tab"]),
        new("rotation", ParameterType.Integer, "Degrees counter-clockwise (0, 90, 180 or 270) that turn a multi-colour part, as its drawing shows it, into IPC zero orientation with pin 1 at the top left"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "D";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <summary>Two-terminal unless the package lists three or four terminations, whose pin 1 is at a corner.</summary>
    public override bool HasTwoTerminals(PackageDefinition package) => package.Terminals is not { Count: > 2 };

    /// <inheritdoc/>
    public override bool TakesPlacedTerminals => true;

    /// <inheritdoc/>
    public override bool TakesBoardHole => true;

    /// <summary>How the definition mounts the part (top-emitting when it doesn't say).</summary>
    public static ChipLedMounting Mounting(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return Text(package, "mounting") switch
        {
            "reverse" => ChipLedMounting.Reverse,
            "right-angle" => ChipLedMounting.RightAngle,
            _ => ChipLedMounting.Top,
        };
    }

    /// <summary>
    /// The IPC-7351 style name the template gives: LEDC, L and W in tenths of a millimetre, X, A in
    /// hundredths ("LEDC1608X80"), with -{terminations} for other than two, -RV for reverse-mount
    /// and -RA for right-angle parts.
    /// </summary>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.Dims.TryGetValue("L", out Dimension l) || !package.Dims.TryGetValue("W", out Dimension w) || !package.Dims.TryGetValue("A", out Dimension a))
        {
            return null;
        }

        int count = package.Terminals is { Count: > 0 } list ? list.Count : 2;
        string suffix = Mounting(package) switch { ChipLedMounting.Reverse => "-RV", ChipLedMounting.RightAngle => "-RA", _ => "" };
        return string.Create(CultureInfo.InvariantCulture,
            $"LEDC{Math.Round(l.Nominal * 10):00}{Math.Round(w.Nominal * 10):00}X{Math.Round(a.Nominal * 100):0}{(count == 2 ? "" : $"-{count}")}{suffix}");
    }

    /// <summary>
    /// The pads named by what each pin is: K and A (A and K with anodeFirst), or the pin functions
    /// when they make distinct designators; null (numbered pads) otherwise. A right-angle part names
    /// only the terminations that reach the board, as only those have lands.
    /// </summary>
    public override Dictionary<string, string>? DefaultPinout(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        IReadOnlyList<string>? functions = PadNames(package);
        if (functions is null)
        {
            return null;
        }

        var pinout = new Dictionary<string, string>(StringComparer.Ordinal);
        List<TerminalDefinition>? list = package.Terminals is { Count: > 0 } t ? t : null;
        double w = package.Dims.TryGetValue("W", out Dimension width) ? width.Nominal : 0;
        for (int i = 0; i < functions.Count; i++)
        {
            if (Mounting(package) == ChipLedMounting.RightAngle && list is not null && !ReachesFront(list[i], w))
            {
                continue;
            }

            pinout[Position(list, i)] = functions[i];
        }

        return pinout;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        PackageDefinition p = reader.Package;
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), a = reader.Positive("A"), t = reader.Positive("T");
        Dimension? t2 = reader.OptionalDim("T2") is not null ? reader.Positive("T2") : null;
        Dimension? s = reader.OptionalDim("S") is not null ? reader.Positive("S") : null;
        ChipLedMounting mounting = Mounting(p);
        reader.String("mounting");
        bool anodeFirst = reader.Bool("anodeFirst");
        bool wrap = reader.Bool("wrapRound", true);
        IReadOnlyList<string> functions = reader.StringList("pinFunctions");
        int rotation = reader.Int("rotation");
        foreach (string name in new[] { "lens", "fill", "bottomMark" })
        {
            reader.String(name);
        }

        // The IPC lands rest on these tolerances; a right-angle part has only the manufacturer's land.
        string[] toleranced = mounting switch
        {
            ChipLedMounting.Reverse => ["L", "W", t2 is null ? "T" : "T2"],
            ChipLedMounting.RightAngle => [],
            _ => ["L", "W", "T"],
        };
        foreach (string name in toleranced)
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        foreach ((string name, Dimension band) in new[] { ("T", t), ("T2", t2 ?? t) })
        {
            if (band.Max * 2 >= l.Min)
            {
                reader.Issues.Error(reader.DimPath(name), $"The terminations (2 × {name} max = {PackageReader.F(2 * band.Max)}) must be shorter than the length L min ({PackageReader.F(l.Min)}).");
            }
        }

        double substrate = s?.Nominal ?? Math.Min(0.5, 0.4 * a.Nominal);
        if (substrate >= a.Nominal)
        {
            reader.Issues.Error(reader.DimPath("S"), $"The substrate ({PackageReader.F(substrate)}) must be thinner than the part (A = {PackageReader.F(a.Nominal)}).");
        }

        if (rotation is not (0 or 90 or 180 or 270))
        {
            reader.Issues.Error(reader.ParamPath("rotation"), "rotation is 0, 90, 180 or 270.");
        }

        List<TerminalDefinition>? list = p.Terminals is { Count: > 0 } given ? given : null;
        if (list is null && rotation != 0)
        {
            reader.Issues.Error(reader.ParamPath("rotation"), "rotation turns a multi-colour part's terminations as drawn (package.terminals): the default pair is already in IPC zero orientation.");
        }

        if (list is not null && anodeFirst)
        {
            reader.Issues.Error(reader.ParamPath("anodeFirst"), "anodeFirst is for the default two terminations: with package.terminals, list them in pin order and give params.pinFunctions.");
        }

        int count = list?.Count ?? 2;
        if (functions.Count > 0 && functions.Count != count)
        {
            reader.Issues.Error(reader.ParamPath("pinFunctions"), $"Give one pin function for each of the {count} terminations (got {functions.Count}).");
        }

        if (mounting == ChipLedMounting.Reverse && !wrap)
        {
            reader.Issues.Error(reader.ParamPath("wrapRound"), "A reverse-mount part solders by the terminations on its lens face, so they must wrap round its ends.");
        }

        if (mounting == ChipLedMounting.Reverse && p.BoardHole is null)
        {
            reader.Issues.Error($"{reader.Path}.boardHole", "A reverse-mount part's lens shines through a hole in the board: give package.boardHole from the drawing.");
        }
        else if (mounting != ChipLedMounting.Reverse && p.BoardHole is not null)
        {
            reader.Issues.Error($"{reader.Path}.boardHole", "Only a reverse-mount part (params.mounting = reverse) has a hole in the board.");
        }

        List<Termination> terms = list is null
            ? [new Termination("1", true, 0, w, Castellation.Middle), new Termination("2", false, 0, w, Castellation.Middle)]
            : Terminations(reader, list, w);
        List<IReadOnlyList<Vec2>> holes = p.BoardHole is BoardHoleDefinition hole && Hole(reader, hole) is { } outline ? [outline] : [];
        if (reader.Failed)
        {
            return null;
        }

        if (functions.Count == count && PadNames(p) is null)
        {
            reader.Issues.Info(reader.ParamPath("pinFunctions"), "The pin functions aren't distinct designators of 1 to 6 letters or digits, so the pads keep their numbers.");
        }

        // The rows, in the board's top view, before params.rotation.
        LeadType type = !wrap ? LeadType.BottomOnly : l.Nominal >= 1.6 - 1e-9 ? LeadType.Chip : LeadType.ChipSmall;
        PackageGeometry geometry;
        if (mounting == ChipLedMounting.RightAngle)
        {
            // Standing on its −Y edge, the lens facing −Y: the substrate is at the back (+Y) of its
            // L × A plan, and only the terminations along the −Y edge touch the board.
            var points = new List<PointTerminal>();
            double band = Math.Max(t.Nominal, (t2 ?? t).Nominal);
            foreach (Termination term in terms)
            {
                if (term.Y0 <= (-w.Nominal / 2) + 1e-6)
                {
                    double x = (term.Left ? -1 : 1) * ((l.Nominal / 2) - (band / 2));
                    points.Add(new PointTerminal(term.Number, new Vec2(x, (a.Nominal / 2) - (substrate / 2))));
                }
                else
                {
                    reader.Issues.Info($"{reader.Path}.terminals", $"Termination {term.Number} doesn't reach the edge the part stands on, so it has no land.");
                }
            }

            geometry = new PackageGeometry(Id, l, a, w.Max, [])
            {
                Points = points,
                ManufacturerOnly = "IPC-7351 has no land pattern for side-view (right-angle) chip LEDs, which solder by the edges of their terminations",
            };
        }
        else
        {
            bool reverse = mounting == ChipLedMounting.Reverse;
            Dimension band = reverse ? t2 ?? t : t;
            var rows = new List<LeadRow>();
            foreach (IGrouping<bool, Termination> end in terms.GroupBy(x => x.Left))
            {
                // Turned over about X, a reverse-mount part's terminations come to the board mirrored in Y.
                var leads = end.Select(x => new Lead(x.Number, reverse ? -x.Offset : x.Offset, x.Width)).ToList();
                rows.Add(new LeadRow(end.Key ? PackageSide.Left : PackageSide.Right, type, l.Scale(0.5), band, end.First().Width, leads) { Placed = list is not null });
            }

            geometry = new PackageGeometry(Id, l, w, reverse ? s?.Max ?? substrate : a.Max, rows)
            {
                Standoff = reverse ? -(a.Nominal - substrate) : 0,
                Notes = reverse
                    ? [$"reverse-mount: IPC-7351 has no land pattern for reverse-mount parts; the lands apply its chip rule ({(type == LeadType.Chip ? "Table 3-5" : "Table 3-6")}) to the terminations on the lens face (T2), which solder as a chip's do, turned over"]
                    : [],
            };
        }

        geometry = Turned(geometry with { BoardHoles = holes, PolarityDesignator = list is null && anodeFirst ? "2" : null }, rotation);
        (LeadRow Row, Lead Lead)? pin1 = geometry.AllLeads.Where(x => x.Lead.Designator == "1").Select(x => ((LeadRow, Lead)?)x).FirstOrDefault();
        Vec2? at = pin1 is (LeadRow r, Lead ld) ? r.TipCentre(ld, r.TipDistance.Nominal) : geometry.Points.FirstOrDefault(x => x.Designator == "1")?.Centre;
        if (list is not null && at is Vec2 v && (v.X > 1e-6 || v.Y < -1e-6))
        {
            reader.Issues.Warning(reader.Path, "Pin 1 isn't at the top left of IPC zero orientation: turn the part with params.rotation.");
        }

        return geometry;
    }

    /// <summary>A termination as drawn, from above: its end, its strip along Y, and its castellation.</summary>
    private sealed record Termination(string Number, bool Left, double Offset, Dimension Width, Castellation Castellation)
    {
        public double Y0 => Offset - (Width.Nominal / 2);

        public double Y1 => Offset + (Width.Nominal / 2);
    }

    /// <summary>The listed terminations, checked as the template checks them, with path-qualified errors.</summary>
    private static List<Termination> Terminations(PackageReader reader, List<TerminalDefinition> list, Dimension w)
    {
        string root = $"{reader.Path}.terminals";
        var terms = new List<Termination>();
        var numbers = new HashSet<string>(StringComparer.Ordinal);
        if (list.Count > 16)
        {
            reader.Issues.Error(root, "At most 16 terminations are supported.");
            return terms;
        }

        for (int i = 0; i < list.Count; i++)
        {
            TerminalDefinition d = list[i];
            string path = $"{root}[{i}]";
            string number = Position(list, i);
            bool ok = true;
            if (d.Side is not (TerminalSide.Left or TerminalSide.Right))
            {
                reader.Issues.Error($"{path}.side", "A chip LED's terminations are on its left or right end.");
                ok = false;
            }

            if (d.Length.GivenNom is not null || d.Length.GivenMin is not null || d.Length.GivenMax is not null)
            {
                reader.Issues.Error($"{path}.length", "A chip LED's terminations all run T along the underside: leave out length.");
                ok = false;
            }

            if (d.Corners is { Count: > 0 })
            {
                reader.Issues.Error($"{path}.corners", "A chip LED's terminations take no shaped corners.");
                ok = false;
            }

            if (!(d.Width.Min > 0) || d.Width.Max > 1000 || !double.IsFinite(d.Offset)
                || d.Offset - (d.Width.Nominal / 2) < (-w.Nominal / 2) - 1e-9 || d.Offset + (d.Width.Nominal / 2) > (w.Nominal / 2) + 1e-9)
            {
                reader.Issues.Error(path, FormattableString.Invariant($"The termination ({d.Width.Nominal} wide at {d.Offset}) must have a width and lie within the {w.Nominal} width."));
                ok = false;
            }

            if (string.IsNullOrWhiteSpace(number) || !numbers.Add(number))
            {
                reader.Issues.Error($"{path}.number", $"Terminal number '{number}' is empty or already used.");
                ok = false;
            }

            var term = new Termination(number, d.Side == TerminalSide.Left, d.Offset, d.Width, d.Castellation ?? Castellation.Middle);
            if (ok && term.Castellation == Castellation.Corner && !(term.Y0 <= (-w.Nominal / 2) + 1e-9 || term.Y1 >= (w.Nominal / 2) - 1e-9))
            {
                reader.Issues.Error($"{path}.castellation", "A corner castellation is for a termination that reaches a side.");
                ok = false;
            }

            foreach (Termination other in terms.Where(o => ok && o.Left == term.Left && term.Y0 < o.Y1 + TerminationGap && o.Y0 < term.Y1 + TerminationGap))
            {
                reader.Issues.Error(root, FormattableString.Invariant($"Terminations {other.Number} and {number} overlap or leave less than {TerminationGap} between them."));
                ok = false;
            }

            if (ok)
            {
                terms.Add(term);
            }
        }

        return terms;
    }

    /// <summary>The board hole's outline, centred where the drawing puts it, or null (with an error) if it is malformed.</summary>
    private static IReadOnlyList<Vec2>? Hole(PackageReader reader, BoardHoleDefinition hole)
    {
        string path = $"{reader.Path}.boardHole";
        double hw = hole.Width / 2, hh = hole.Height / 2;
        if (!(hole.Width > 0) || !(hole.Height > 0) || hole.Width > 100 || hole.Height > 100)
        {
            reader.Issues.Error(path, "The hole needs a width and height greater than zero (and at most 100).");
            return null;
        }

        if (!double.IsFinite(hole.X) || !double.IsFinite(hole.Y) || Math.Abs(hole.X) > 100 || Math.Abs(hole.Y) > 100)
        {
            reader.Issues.Error(path, "The hole's x and y must be finite offsets from the body centre (at most 100).");
            return null;
        }

        var centre = new Vec2(hole.X, hole.Y);
        IEnumerable<Vec2> points = (hole.Shape ?? BoardHoleShape.Rectangle) switch
        {
            // Altium draws a region as a polygon: 64 sides follow a circle within 0.12 % of its radius.
            BoardHoleShape.Round => Enumerable.Range(0, 64).Select(k => new Vec2(hw * Math.Cos(k * Math.PI / 32), hh * Math.Sin(k * Math.PI / 32))),
            BoardHoleShape.Slot => Slot(hw, hh),
            _ => [new Vec2(-hw, -hh), new Vec2(hw, -hh), new Vec2(hw, hh), new Vec2(-hw, hh)],
        };
        return [.. points.Select(v => new Vec2(Snap.Clean(v.X + centre.X), Snap.Clean(v.Y + centre.Y)))];
    }

    /// <summary>A slot: a rectangle with semicircular ends across its shorter side, counter-clockwise.</summary>
    private static IEnumerable<Vec2> Slot(double hw, double hh)
    {
        double r = Math.Min(hw, hh);
        bool along = hw >= hh;
        double reach = (along ? hw : hh) - r;
        for (int end = 0; end < 2; end++)
        {
            double sign = end == 0 ? 1 : -1;
            for (int k = 0; k <= 16; k++)
            {
                double angle = (along ? -Math.PI / 2 : 0) + (end * Math.PI) + (k * Math.PI / 16);
                yield return along
                    ? new Vec2((sign * reach) + (r * Math.Cos(angle)), r * Math.Sin(angle))
                    : new Vec2(r * Math.Cos(angle), (sign * reach) + (r * Math.Sin(angle)));
            }
        }
    }

    /// <summary>The geometry turned counter-clockwise by whole quarter turns: rows, points, holes and the body's extents.</summary>
    private static PackageGeometry Turned(PackageGeometry g, int degrees)
    {
        if (degrees % 360 == 0)
        {
            return g;
        }

        var turn = Rotation.FromDegrees(degrees);
        var rows = g.Rows.Select(r =>
        {
            PackageSide side = SideOf(turn.Apply(r.Side.Outward()));
            Vec2 along = side.Along();
            var leads = r.Leads.Select(ld =>
            {
                Vec2 v = turn.Apply(r.Side.Along() * ld.Offset);
                return ld with { Offset = Snap.Clean(Vec2.Dot(v, along)) };
            }).ToList();
            return r with { Side = side, Leads = leads };
        }).ToList();
        bool quarter = turn.QuarterTurns % 2 != 0;
        return g with
        {
            BodyLength = quarter ? g.BodyWidth : g.BodyLength,
            BodyWidth = quarter ? g.BodyLength : g.BodyWidth,
            Rows = rows,
            Points = [.. g.Points.Select(x => x with { Centre = turn.Apply(x.Centre) })],
            BoardHoles = [.. g.BoardHoles.Select(h => (IReadOnlyList<Vec2>)[.. h.Select(turn.Apply)])],
        };
    }

    private static PackageSide SideOf(Vec2 outward) =>
        Math.Abs(outward.X) > Math.Abs(outward.Y)
            ? outward.X < 0 ? PackageSide.Left : PackageSide.Right
            : outward.Y > 0 ? PackageSide.Top : PackageSide.Bottom;

    /// <summary>Whether a listed termination reaches the −Y edge, the one a right-angle part stands on.</summary>
    private static bool ReachesFront(TerminalDefinition t, double w) => t.Offset - (t.Width.Nominal / 2) <= (-w / 2) + 1e-6;

    /// <summary>A listed termination's position: its number, or its place in the list from 1.</summary>
    private static string Position(List<TerminalDefinition>? list, int i) =>
        list?[i].Number ?? (i + 1).ToString(CultureInfo.InvariantCulture);

    /// <summary>The pads' designators by what each pin is, or null where they wouldn't make distinct designators.</summary>
    private static IReadOnlyList<string>? PadNames(PackageDefinition package)
    {
        List<string>? functions = package.Params is not null && package.Params.TryGetValue("pinFunctions", out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? [.. e.EnumerateArray().Select(x => x.ValueKind == JsonValueKind.String ? x.GetString()!.Trim() : "")]
            : null;
        int count = package.Terminals is { Count: > 0 } list ? list.Count : 2;
        if (functions is null && package.Terminals is not { Count: > 0 })
        {
            functions = Flag(package, "anodeFirst") ? ["A", "K"] : ["K", "A"];
        }

        return functions is not null && functions.Count == count && functions.All(s_designator.IsMatch)
            && functions.Distinct(StringComparer.OrdinalIgnoreCase).Count() == count
                ? functions
                : null;
    }

    private static string? Text(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static bool Flag(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.True;
}
