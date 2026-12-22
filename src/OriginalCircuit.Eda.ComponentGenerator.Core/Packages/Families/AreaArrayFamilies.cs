using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Ball grid arrays (BGA, FBGA, WLCSP/DSBGA): balls in a full matrix of rows and columns, less
/// any depopulated places. IPC zero orientation and naming follow IPC-7351 (2005) §14.2.5: A1 at
/// the top left seen from above, rows lettered from the top down (skipping I, O, Q, S, X and Z,
/// then AA, AB, …), columns numbered from left to right.
/// </summary>
public sealed class BgaFamily : PackageFamily
{
    /// <summary>The row letters, in order: IPC-7351 (2005) §14.2.5 omits I, O, Q, S, X and Z.</summary>
    public const string RowLetters = "ABCDEFGHJKLMNPRTUVWY";

    /// <summary>The largest number of rows or columns read.</summary>
    public const int MaxSide = 100;

    /// <inheritdoc/>
    public override string Id => "bga";

    /// <inheritdoc/>
    public override string Title => "BGA (ball grid array)";

    /// <inheritdoc/>
    public override string Description =>
        "Ball grid arrays, including fine-pitch BGAs and wafer-level chip-scale packages (WLCSP, DSBGA). Read the drawing from above, with ball A1 at the top left: " +
        "rows are lettered from the top down (A, B, C, … without I, O, Q, S, X and Z; then AA, AB, …) and columns numbered from the left. " +
        "Give the full matrix (rows × columns) and list the empty places in omit.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along Y (the rows' direction, A to the last row)"),
        new("E", "Body width along X (the columns' direction)"),
        new("A", "Seated height (maximum)"),
        new("A1", "Ball height: from the seating plane to the package underside (a pillar's or flat bump's height; required for them)", Required: false),
        new("A2", "Body thickness (substrate and mould; the substrate alone when A4 is given), for the 3D body (ST VFBGA: 0.51-0.62; default A - A1)", Required: false),
        new("b", "Ball diameter, or a pillar's side (terminals: pillar)"),
        new("e", "Ball pitch"),
        new("eD", "Row pitch along Y, when it differs from e", Required: false),
        new("F", "From the body's left edge to column 1's centre, where the grid is off centre (ST WLCSP: F; default centred)", Required: false),
        new("G", "From the body's top edge (row A's side) to row A's centre, where the grid is off centre (ST WLCSP-180: G 0.477; default centred)", Required: false),
        new("R", "A pillar's corner radius, for the 3D model (default 0.15 × b; 0 for square corners)", Required: false),
        new("A3", "A pillar's solder cap height, for the 3D model: the cap between the pillar and the board, within A1 (TI PowerWCSP; default none). On a wafer-level part with balls, the die's backside coating over A2 (Renesas CS16-11A's A3 REF; default none)", Required: false),
        new("b1", "The pillars' solder cap diameter, with A3 (default the pillar's side, b)", Required: false),
        new("A4", "The mould cap's thickness over the substrate, as ST draws it (request 20261222-0230 item 11): with A4, A2 is the substrate alone, and the body A2 + A4. Not on wafer-level parts", Required: false),
        // The top and underside of the 3D body (requests 20261219-2300 item 1, TI ALV0441A and
        // AMC0441A lidded FCBGAs; 20261221-2230, window DDR BGAs; STEP 8137f9c).
        new("Dc", "The cap's, lid's or die's foot along Y, on the substrate, for the 3D body (default: a moulded cap fills the substrate; a lid stops short of its edge; a bare die is about 40 % of it)", Required: false),
        new("Ec", "The cap's, lid's or die's foot along X (default as Dc)", Required: false),
        new("Rc", "The cap's or lid's corner radius in plan, for the 3D body (default 0 for a moulded cap, proportional for a lid)", Required: false),
        new("Tf", "kind lidded: a stepped lid's flange thickness above the substrate; the flange covers Dc x Ec and the lid's raised top Dt x Et stands on it (default a plain plate)", Required: false),
        new("Dt", "kind lidded, with Tf: the lid's raised top along Y (default the lid less max(1.0, 10 % of its smaller side) each side)", Required: false),
        new("Et", "kind lidded, with Tf: the lid's raised top along X (default as Dt)", Required: false),
        new("Ws", "Window BGA: the width of the encapsulant strip down the underside between the ball fields, over the bond wires (Micron FBGA-96: 1.8)", Required: false),
        new("Hs", "Window BGA: how far the strip stands proud of the substrate's underside, less than A1 (Micron: 0.155; default min(0.1, A1 / 3))", Required: false),
        new("Ls", "Window BGA: the strip's length along Y (default the ball field's length less one pitch)", Required: false),
        new("Xs", "Window BGA: the strip's centre in X from the body centre (default 0)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("rows", ParameterType.Integer, "Rows of balls in the full matrix (A, B, C, …)", Required: true),
        new("columns", ParameterType.Integer, "Columns of balls in the full matrix (1, 2, 3, …)", Required: true),
        new("staggered", ParameterType.Boolean, "A staggered (hexagonal) array: give the grid at the stagger's half pitch, and only alternate places hold balls, chequerboard fashion, A1 included (ST WLCSP68 B0JP: 15 rows A-R by 9 columns)"),
        new("staggerStart", ParameterType.String, "With staggered: the corner place that holds row A's first ball, A1 (the default) or A2, where row A sits on the even columns and A1 is empty (ST WLCSP-208 B0KC)", Allowed: ["A1", "A2"]),
        new("omit", ParameterType.StringList, "Empty ball places: names (\"E5\") or rectangles of places from one corner to the other (\"D4:K11\")"),
        new("kind", ParameterType.String, "The construction, for the 3D model: a moulded package on a substrate (moulded, the default), a flip chip under a metal lid (lidded: FCBGA), a flip chip with its die bare on the substrate (bare-die), or a bare die with balls (wafer-level)", Allowed: ["moulded", "lidded", "bare-die", "wafer-level"]),
        new("capDraft", ParameterType.Number, "The cap's side draft in degrees, for the 3D body (default 10 for a moulded cap smaller than the substrate, else none)"),
        new("terminals", ParameterType.String, "The terminals: solder balls (ball, the default), copper pillars (pillar: rounded-square posts, as TI's PowerWCSP) or flat bumps that do not collapse (bump: low round bumps, as on EPC's dies, b wide and A1 high); a pillar or bump part takes the manufacturer's land pattern", Allowed: ["ball", "pillar", "bump"]),
        new("bumpShape", ParameterType.String, "With terminals: bump, the bumps' shape for the 3D model: flat (low round posts, the default) or ball (domes: a solder sphere b across resting on the board, cut off at the body A1 up, as EPC draws its bumps)", Allowed: ["flat", "ball"]),
    ];

    /// <summary>The name of row <paramref name="index"/> (0 → A, 19 → Y, 20 → AA).</summary>
    public static string RowName(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        int n = RowLetters.Length;
        return index < n ? RowLetters[index].ToString() : RowName((index / n) - 1) + RowLetters[index % n];
    }

    /// <summary>The row index of a row name, or -1.</summary>
    public static int RowIndex(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        int index = -1;
        foreach (char c in name)
        {
            int i = RowLetters.IndexOf(char.ToUpperInvariant(c), StringComparison.Ordinal);
            if (i < 0)
            {
                return -1;
            }

            index = ((index + 1) * RowLetters.Length) + i;
        }

        return index;
    }

    /// <summary>A ball name's row and column indexes, or null when it is not one.</summary>
    public static (int Row, int Column)? Parse(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string t = name.Trim();
        int split = 0;
        while (split < t.Length && char.IsLetter(t[split]))
        {
            split++;
        }

        if (split == 0 || split == t.Length || !int.TryParse(t[split..], NumberStyles.None, CultureInfo.InvariantCulture, out int column) || column < 1)
        {
            return null;
        }

        int row = RowIndex(t[..split]);
        return row < 0 ? null : (row, column - 1);
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension b = reader.Positive("b"), pitch = reader.Positive("e");
        Dimension? rowPitch = reader.OptionalDim("eD");
        Dimension? a1 = reader.OptionalDim("A1");
        Dimension? radius = reader.OptionalDim("R");
        string? terminals = reader.String("terminals", "ball");
        bool pillars = terminals == "pillar", bumps = terminals == "bump";
        if ((pillars || bumps) && a1 is null)
        {
            reader.Issues.Error(reader.DimPath("A1"), $"Give A1, the {(pillars ? "pillars'" : "bumps'")} height: {(pillars ? "a pillar" : "a flat bump")} doesn't collapse as a ball does, so there is no typical height to assume.");
        }

        // A domed bump (EPC2040's side view; request 20261215-0100) is a sphere b across cut off at
        // the body: no higher than it is wide.
        string? bumpShape = reader.String("bumpShape");
        if (bumpShape is not null && !bumps)
        {
            reader.Issues.Error(reader.ParamPath("bumpShape"), "bumpShape is the shape of flat bumps: give terminals: bump, or leave bumpShape out.");
        }
        else if (bumpShape == "ball" && a1 is { } dome && dome.Nominal > b.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.ParamPath("bumpShape"), FormattableString.Invariant($"A domed bump is a sphere b across ({b.Nominal}) cut off at the body: it can't stand A1 {dome.Nominal} high."));
        }

        if (radius is { } corner && (!pillars || corner.Min < 0 || corner.Max > (b.Nominal / 2) + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("R"), pillars ? "The pillar's corner radius must lie between 0 and half its side (b)." : "R is a pillar's corner radius: give terminals: pillar, or leave R out.");
        }

        // On a wafer-level part with balls A3 is the die's backside coating, over A2 (Renesas
        // CS16-11A's A3 REF; request 20261221-2300 item 1); on pillars it is their solder cap.
        bool coated = !pillars && reader.String("kind") == "wafer-level";
        Dimension? cap = reader.OptionalDim("A3"), capDiameter = reader.OptionalDim("b1");
        if (coated && cap is { } coat)
        {
            if (coat.Min <= 0 || (reader.OptionalDim("A2") is { } die && die.Nominal + coat.Nominal + (a1?.Nominal ?? 0) > a.Max + 1e-9))
            {
                reader.Issues.Error(reader.DimPath("A3"), "The backside coating A3 must be above zero, and A1 + A2 + A3 no more than the seated height A.");
            }

            cap = null;
        }
        else if (cap is { } capHeight && (!pillars || capHeight.Min <= 0 || (a1 is { } h && capHeight.Nominal >= h.Nominal - 1e-9)))
        {
            reader.Issues.Error(reader.DimPath("A3"), pillars
                ? "A pillar's solder cap height A3 must be above zero and less than A1, the pillar's height with its cap."
                : "A3 is a pillar's solder cap, or a wafer-level die's backside coating: give terminals: pillar or kind: wafer-level, or leave A3 out.");
        }

        if (capDiameter is { } cd && (cap is null || cd.Min <= 0))
        {
            reader.Issues.Error(reader.DimPath("b1"), cap is null ? "b1 is the pillars' solder cap diameter: give it with A3, the cap's height." : "The solder cap's diameter b1 must be above zero.");
        }

        if (reader.OptionalDim("A2") is { } body && (body.Min <= 0 || body.Nominal + (a1?.Nominal ?? 0) > a.Max + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("A2"), "The body's thickness A2 must be above zero, and A1 + A2 no more than the seated height A.");
        }

        if (reader.OptionalDim("A4") is { } mould)
        {
            if (reader.String("kind") == "wafer-level" || reader.OptionalDim("A2") is null)
            {
                reader.Issues.Error(reader.DimPath("A4"), "A4 is the cap, lid or die over a substrate A2: give A2, the substrate, with it (not on a wafer-level part).");
            }
            else if (mould.Min <= 0 || reader.OptionalDim("A2")!.Value.Nominal + mould.Nominal + (a1?.Nominal ?? 0) > a.Max + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("A4"), "The mould cap A4 must be above zero, and A1 + A2 + A4 no more than the seated height A.");
            }
        }

        CheckTop(reader);
        reader.WantTolerance("b");
        int rows = reader.Int("rows", -1), columns = reader.Int("columns", -1);
        if (rows is < 1 or > MaxSide)
        {
            reader.Issues.Error(reader.ParamPath("rows"), $"rows must be between 1 and {MaxSide}.");
        }

        if (columns is < 1 or > MaxSide)
        {
            reader.Issues.Error(reader.ParamPath("columns"), $"columns must be between 1 and {MaxSide}.");
        }

        if (reader.Failed)
        {
            return null;
        }

        double ex = pitch.Nominal, ey = rowPitch?.Nominal ?? pitch.Nominal;
        if (((columns - 1) * ex) + b.Nominal > e.Nominal + 1e-9 || ((rows - 1) * ey) + b.Nominal > d.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.ParamPath("rows"), $"{rows} rows × {columns} columns of {PackageReader.F(b.Nominal)} mm balls at {PackageReader.F(ex)} mm pitch do not fit the {PackageReader.F(e.Nominal)} × {PackageReader.F(d.Nominal)} mm body.");
            return null;
        }

        // A staggered array's nearest balls are a row and a column apart, diagonally, or two rows or
        // two columns apart (request 20261211-2215: ST B0JP's 0.175 rows hold balls 0.35 apart).
        bool staggered = reader.Bool("staggered");
        string start = reader.String("staggerStart") ?? "A1";
        if (reader.String("staggerStart") is not null && !staggered)
        {
            reader.Issues.Error(reader.ParamPath("staggerStart"), "staggerStart is where a staggered array's chequerboard starts: give staggered: true.");
            return null;
        }

        int phase = start == "A2" ? 1 : 0;
        double nearest = staggered ? Math.Min(Math.Min(2 * ex, 2 * ey), Math.Sqrt((ex * ex) + (ey * ey))) : Math.Min(ex, ey);
        if (b.Nominal >= nearest)
        {
            reader.Issues.Error(reader.DimPath("b"), staggered ? "The balls are as wide as the distance to their nearest neighbours: check b, e and eD." : "The balls are as wide as the pitch: check b and e.");
            return null;
        }

        // The grid is centred on the body unless F or G places its first column or row from the
        // body's edge (ST WLCSP-180: G 0.477 against a centred 0.4475; request 20261211-0710).
        Dimension? f = reader.OptionalDim("F"), g = reader.OptionalDim("G");
        double x0 = f is { } fromLeft ? (-e.Nominal / 2) + fromLeft.Nominal : -((columns - 1) / 2.0) * ex;
        double y0 = g is { } fromTop ? (d.Nominal / 2) - fromTop.Nominal : ((rows - 1) / 2.0) * ey;
        if (f is not null && (x0 - (b.Nominal / 2) < (-e.Nominal / 2) - 1e-9 || x0 + ((columns - 1) * ex) + (b.Nominal / 2) > (e.Nominal / 2) + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("F"), "F puts balls outside the body: the grid, F from its left edge, must fit within E.");
            return null;
        }

        if (g is not null && (y0 + (b.Nominal / 2) > (d.Nominal / 2) + 1e-9 || y0 - ((rows - 1) * ey) - (b.Nominal / 2) < (-d.Nominal / 2) - 1e-9))
        {
            reader.Issues.Error(reader.DimPath("G"), "G puts balls outside the body: the grid, G from its top edge, must fit within D.");
            return null;
        }

        HashSet<(int, int)>? omitted = Omitted(reader, rows, columns);
        if (omitted is null)
        {
            return null;
        }

        var balls = new List<PointTerminal>();
        for (int r = 0; r < rows; r++)
        {
            for (int c = 0; c < columns; c++)
            {
                if (omitted.Contains((r, c)) || (staggered && (r + c) % 2 != phase))
                {
                    continue;
                }

                // A1 at the top left: rows run down (−Y), columns right (+X).
                var centre = f is null && g is null
                    ? new Vec2((c - ((columns - 1) / 2.0)) * ex, (((rows - 1) / 2.0) - r) * ey)
                    : new Vec2(x0 + (c * ex), y0 - (r * ey));
                balls.Add(new PointTerminal(RowName(r) + (c + 1).ToString(CultureInfo.InvariantCulture), new Vec2(Math.Round(centre.X, 6), Math.Round(centre.Y, 6))));
            }
        }

        if (balls.Count > Validation.DefinitionValidator.MaxPins)
        {
            reader.Issues.Error(reader.ParamPath("rows"), $"{balls.Count} balls: at most {Validation.DefinitionValidator.MaxPins} are supported.");
            return null;
        }

        if (balls.Count == 0)
        {
            reader.Issues.Error(reader.ParamPath("omit"), "Every ball place is omitted.");
            return null;
        }

        if (!balls.Any(x => x.Designator == "A1") && phase == 0)
        {
            reader.Issues.Warning(reader.ParamPath("omit"), "Ball A1 is omitted: the pin-1 mark is placed at the A1 corner.");
        }

        // The ball height, if the drawing gives it; otherwise a typical collapsed ball (recorded).
        double ballHeight = a1?.Nominal ?? Math.Round(b.Nominal * 0.6, 3);
        if (a1 is null)
        {
            reader.Issues.Info(reader.DimPath("A1"), $"No A1: the 3D model assumes balls {PackageReader.F(ballHeight)} mm high (0.6 × b).");
        }

        return new PackageGeometry(Id, e, d, a.Max, [])
        {
            Grid = new BallGrid(b, ex, ballHeight) { RowPitch = ey },
            Points = balls,
            Standoff = ballHeight,
            ManufacturerOnly = pillars ? "IPC-7351's ball lands (Tables 14-3 and 14-5) are for collapsing solder balls, not copper pillars; give the manufacturer's land pattern"
                : bumps ? "IPC-7351 (2005) sizes ball lands for collapsing solder balls only (14.4, Tables 14-3 and 14-5); it notes terminations that do not collapse (14.1.1) but gives them no land goals, so flat bumps take the manufacturer's land pattern"
                : null,
        };
    }

    /// <summary>
    /// The 3D body's cap, lid and window strip dimensions: each above zero, given where it belongs
    /// (a flange only on a lid, its top only with a flange, a cap only on a substrate). The STEP
    /// template checks they fit the body.
    /// </summary>
    private static void CheckTop(PackageReader reader)
    {
        string kind = reader.String("kind") ?? "moulded";
        foreach (string name in new[] { "Dc", "Ec", "Rc", "Tf", "Dt", "Et", "Ws", "Hs", "Ls" })
        {
            if (reader.OptionalDim(name) is { } given && !(given.Min > 0) && !(name == "Rc" && given.Min == 0))
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero.");
            }
        }

        if (kind == "wafer-level" && new[] { "Dc", "Ec", "Rc", "Ws" }.FirstOrDefault(n => reader.OptionalDim(n) is not null) is string onDie)
        {
            reader.Issues.Error(reader.DimPath(onDie), $"{onDie} sizes a part on a substrate: a wafer-level die has no cap or underside strip.");
        }

        if (kind != "lidded" && reader.OptionalDim("Tf") is not null)
        {
            reader.Issues.Error(reader.DimPath("Tf"), "Tf is a lid's flange: give params.kind lidded with it.");
        }

        if (reader.OptionalDim("Tf") is null && new[] { "Dt", "Et" }.FirstOrDefault(n => reader.OptionalDim(n) is not null) is string top)
        {
            reader.Issues.Error(reader.DimPath(top), $"{top} is a flanged lid's raised top: give the flange thickness Tf with it.");
        }

        if (reader.OptionalDim("Ws") is null && new[] { "Hs", "Ls", "Xs" }.FirstOrDefault(n => reader.OptionalDim(n) is not null) is string strip)
        {
            reader.Issues.Error(reader.DimPath(strip), $"{strip} places a window BGA's underside strip: give its width Ws with it.");
        }

        if (kind == "wafer-level" && reader.Package.Params?.ContainsKey("capDraft") == true)
        {
            reader.Issues.Error(reader.ParamPath("capDraft"), "capDraft is a cap's draft: a wafer-level die has none.");
        }
    }

    private static HashSet<(int, int)>? Omitted(PackageReader reader, int rows, int columns)
    {
        var omitted = new HashSet<(int, int)>();
        IReadOnlyList<string> list = reader.StringList("omit");
        for (int i = 0; i < list.Count; i++)
        {
            string item = list[i];
            string[] ends = item.Split(':', 2, StringSplitOptions.TrimEntries);
            var a = Parse(ends[0]);
            var b = ends.Length == 2 ? Parse(ends[1]) : a;
            if (a is not (int r0, int c0) || b is not (int r1, int c1))
            {
                reader.Issues.Error($"{reader.ParamPath("omit")}[{i}]", $"'{item}' is not a ball name (\"E5\") or a rectangle of places (\"D4:K11\").");
                return null;
            }

            if (Math.Max(r0, r1) >= rows || Math.Max(c0, c1) >= columns)
            {
                reader.Issues.Error($"{reader.ParamPath("omit")}[{i}]", $"'{item}' is outside the {rows} × {columns} matrix (last ball {RowName(rows - 1)}{columns}).");
                return null;
            }

            for (int r = Math.Min(r0, r1); r <= Math.Max(r0, r1); r++)
            {
                for (int c = Math.Min(c0, c1); c <= Math.Max(c0, c1); c++)
                {
                    omitted.Add((r, c));
                }
            }
        }

        return omitted;
    }
}
