using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Why the families IPC-7351 does not cover have only the manufacturer's land pattern.</summary>
internal static class Coverage
{
    /// <summary>Through-hole parts.</summary>
    public const string ThroughHole = "IPC-7351 covers surface-mount land patterns only; give the manufacturer's hole and pad sizes";

    /// <summary>Parts described only by their outline and the manufacturer's pads.</summary>
    /// <summary>Through-hole parts with round leads, which fall back on the profile's through-hole rule.</summary>
    public const string RoundLeads = "IPC-7351 covers surface-mount land patterns only; the footprint is the manufacturer's hole pattern, or else the profile's through-hole rule from the lead diameter";

    public const string Custom = "the package has no standard terminal geometry; the manufacturer's land pattern defines the pads";
}

/// <summary>
/// Pin headers, the breakaway kind (Würth WR-PHD, Samtec TSW/TSM/FTSH, Harwin M20, Sullins): one or
/// more rows of square posts through an insulator, through-hole, surface mount or mixed row by row,
/// vertical or right angle, optionally with a pick-and-place cap. In IPC zero orientation the rows run
/// down Y, row 1 on the left, with pin 1 at the top of row 1; the origin is the centre of the pin
/// grid. A right-angle header lies to the right of its rows, its posts pointing right; the row nearest
/// the insulator is the last.
/// </summary>
public sealed class PinHeaderFamily : PackageFamily
{
    /// <summary>The most rows read.</summary>
    public const int MaxRows = 4;

    /// <summary>A right-angle header's defaults, as the STEP library's template takes them (mm).</summary>
    private const double RightAngleDepth = 2.54, RightAngleMating = 6.0, RightAngleTailOffset = 1.5, RightAngleFoot = 1.0;

    /// <summary>Why a through-hole header has no IPC density levels.</summary>
    public const string ThroughHoleReason = "IPC-7351 covers surface-mount land patterns only, and has no rule for pin headers: the footprint is the manufacturer's hole pattern, or else the profile's through-hole rule";

    /// <summary>Why a mixed-mount header has no IPC density levels.</summary>
    private const string InwardReason = "a header with feet turned in under it (params.footDirections) has no IPC-7351 gull-wing land pattern: its footprint is the manufacturer's (landPatterns.manufacturer)";

    private const string MixedReason = "a mixed-mount header's through-hole rows have no IPC-7351 land pattern: its footprint is the manufacturer's, given pad by pad (landPatterns.manufacturer.pads), a drill on each through-hole row's pad";

    private static readonly string[] s_mounts = ["through-hole", "smd"];
    private static readonly string[] s_styles = ["vertical", "right-angle"];

    /// <inheritdoc/>
    public override string Id => "pin-header";

    /// <inheritdoc/>
    public override bool TakesOutline => true;

    /// <inheritdoc/>
    public override string Title => "Pin header";

    /// <inheritdoc/>
    public override string Description =>
        "Breakaway pin headers in one or more rows: through-hole, surface mount (params.mount) or mixed row by row (params.rowMounts), vertical or right angle (params.style), with an optional pick-and-place cap (Dc, Ec, Ac). " +
        "In IPC zero orientation each row runs down Y and row 1 is on the left, with pin 1 at its top; a right-angle header's insulator lies to the right of its rows. " +
        "Through-hole holes and pads are the manufacturer's (landPatterns.manufacturer with padWidth and drill), or else the profile's through-hole rule from the post size b. " +
        "Surface-mount headers get IPC-7351 gull-wing lands from their feet (L/N/M), and the manufacturer's pads when given. A mixed-mount header takes the manufacturer's pattern.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "J";

    /// <inheritdoc/>
    /// <remarks>Through-hole headers only: surface-mount headers get IPC lands, and a mixed-mount header without the manufacturer's pattern is refused when the footprint is made.</remarks>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    /// <remarks>Non-plated holes for the insulator's locating pegs (request 20261222-0230 item 2), each with its peg for the 3D model.</remarks>
    public override bool TakesHoles => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("e", "Pitch along a row"),
        new("eR", "Row pitch, when it differs from e", Required: false),
        new("b", "Post size (square)"),
        new("A", "Vertical: overall height above the seating plane, to the post tops. Right angle: the insulator's top above the board"),
        new("A1", "The insulator's underside above the board (default 0; vertical with any surface-mount row, the post size b, on the feet)", Required: false),
        new("A2", "Vertical: the insulator's top above the seating plane (required for vertical headers)", Required: false),
        new("L", "Through-hole rows: tail length below the seating plane (required where any row is through-hole)", Required: false),
        new("D", "Insulator length along the rows (default pins × e)", Required: false),
        new("E", "Vertical: insulator width across the rows (default rows × eR). Right angle: the insulator's depth along the posts (default 2.54)", Required: false),
        new("E1", "Surface mount, vertical, every row surface mount: the span over the feet's tips across the rows (default the insulator's width plus 2.0; or give L3)", Required: false),
        new("L3", "Surface-mount rows: each foot's length from its post's centre line, outward (right angle default 1.0; vertical default from E1)", Required: false),
        new("L1", "Right angle: the posts' length beyond the insulator's front (default 6.0)", Required: false),
        new("L2", "Right angle: from the centre of the row nearest the insulator to its rear face (default 1.5)", Required: false),
        new("Rf", "Surface-mount rows: the radius where each post (or right-angle leg) turns into its foot, at the lead's centre line, for the 3D model (default a sharp corner; over half the post and under the foot's length)", Required: false),
        new("R", "Right angle: the radius of each pin's bend behind the insulator, at its centre line, for the 3D model (default the post's size, or tighter to land on a foot)", Required: false),
        new("Dc", "Pick-and-place cap: its length along the rows (vertical headers; with Ec and Ac)", Required: false),
        new("Ec", "Pick-and-place cap: its width across the rows", Required: false),
        new("Ac", "Pick-and-place cap: its top above the insulator's top", Required: false),
        new("Tc", "Pick-and-place cap: the plate's thickness (default: down to the post tips, or 1.0 on a stem)", Required: false),
        new("bc", "Pick-and-place cap: the width of a T-section stem from the insulator up to the plate (default none: the plate rests on the posts)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("pins", ParameterType.Integer, "Pins in each row", Required: true),
        new("rows", ParameterType.Integer, "Rows (default 1; surface mount, 1 or 2)"),
        new("numbering", ParameterType.String, "How pins are numbered across rows: zigzag (1 and 2 side by side, the usual for headers), rows (row 1 top to bottom, then row 2) or dip (down row 1, back up the last row)", Allowed: ["zigzag", "rows", "dip"]),
        new("mount", ParameterType.String, "through-hole (default) or smd: each post ends in a foot on the board. Vertical, one row's feet alternate, pin 1's to the right, and two rows' feet run outward; right angle, one row's feet run left, away from the insulator, and two rows' outward", Allowed: s_mounts),
        new("rowMounts", ParameterType.StringList, "Mixed mount (Samtec -MT, -TM): through-hole or smd for each row, row 1 (the left) first, in place of mount. Only the first and last rows may be smd, their feet running outward"),
        new("style", ParameterType.String, "vertical (default) or right-angle: the posts run along the board to the right, the tails or legs bent down behind the insulator", Allowed: s_styles),
        new("footDirections", ParameterType.StringList, "Surface-mount rows: which way each row's feet run, row 1 (the left) first: left, right or alternating (one row only; pin 1's to the right). Default: one vertical row alternates, one right-angle row runs left (away from the insulator), and two rows run outward. Feet turned in under the header (Harwin M22-543's second row) make its footprint the manufacturer's pattern only. Through-hole rows' entries are ignored"),
    ];

    /// <summary>Whether every row of the header is surface mount: params.mount smd, or params.rowMounts all smd.</summary>
    public static bool SurfaceMount(PackageDefinition package) => RowMounts(package) is { } rows ? rows.All(r => r) : Text(package, "mount") == "smd";

    /// <summary>Whether the header is right angle: params.style right-angle.</summary>
    public static bool RightAngle(PackageDefinition package) => Text(package, "style") == "right-angle";

    /// <summary>params.rowMounts as surface mount or not, row 1 (the left) first; null when not given.</summary>
    public static IReadOnlyList<bool>? RowMounts(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("rowMounts", out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.Array
            ? [.. v.EnumerateArray().Select(x => x.ValueKind == System.Text.Json.JsonValueKind.String && x.GetString() == "smd")]
            : null;
    }

    /// <summary>Whether the header has a pick-and-place cap: Dc, Ec and Ac.</summary>
    public static bool Capped(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Dims.ContainsKey("Dc") && package.Dims.ContainsKey("Ec") && package.Dims.ContainsKey("Ac");
    }

    /// <summary>
    /// A surface-mount row's foot length from its post's centre line: L3, or from E1 (a vertical
    /// header whose rows are all surface mount), or the template's defaults.
    /// </summary>
    public static double? FootLength(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Dims.TryGetValue("L3", out Dimension l3))
        {
            return l3.Nominal;
        }

        int rows = package.Params is not null && package.Params.TryGetValue("rows", out System.Text.Json.JsonElement r) && r.TryGetInt32(out int n) ? n : 1;
        double rowPitch = package.Dims.TryGetValue("eR", out Dimension er) ? er.Nominal : package.Dims["e"].Nominal;
        return package.Dims.TryGetValue("E1", out Dimension span) ? Math.Round((span.Nominal - ((rows - 1) * rowPitch)) / 2, 6) : null;
    }

    private static string? Text(PackageDefinition package, string name)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue(name, out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() : null;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension e = reader.Positive("e"), b = reader.Positive("b"), a = reader.Positive("A");
        Dimension? er = reader.OptionalDim("eR"), d = reader.OptionalDim("D"), w = reader.OptionalDim("E"), a1 = reader.OptionalDim("A1"), a2 = reader.OptionalDim("A2");
        Dimension? l = reader.OptionalDim("L"), span = reader.OptionalDim("E1"), footDim = reader.OptionalDim("L3"), mating = reader.OptionalDim("L1"), offset = reader.OptionalDim("L2");
        Dimension? capD = reader.OptionalDim("Dc"), capE = reader.OptionalDim("Ec"), capA = reader.OptionalDim("Ac"), capT = reader.OptionalDim("Tc"), capStem = reader.OptionalDim("bc");
        int pins = reader.Int("pins", -1), rows = reader.Int("rows", 1);
        string numbering = reader.String("numbering", "zigzag") ?? "zigzag";
        string? mount = reader.String("mount");
        bool angled = reader.String("style", "vertical") == "right-angle";
        IReadOnlyList<string> rowMountNames = reader.StringList("rowMounts");
        if (reader.OptionalDim("R") is { } bend && (!angled || bend.Min <= b.Nominal / 2))
        {
            // The right-angle bend behind the insulator (request 20261222-0300 item 2); the template
            // has no bend on vertical posts.
            reader.Issues.Error(reader.DimPath("R"), angled ? "The bend radius (R) must be over half the post (b / 2)." : "R is the bend of a right-angle header's pins: a vertical header has none.");
        }

        if (pins < 1 || pins > DefinitionValidator.MaxPins)
        {
            reader.Issues.Error(reader.ParamPath("pins"), $"pins must be between 1 and {DefinitionValidator.MaxPins}.");
        }

        if (rows is < 1 or > MaxRows)
        {
            reader.Issues.Error(reader.ParamPath("rows"), $"rows must be between 1 and {MaxRows}.");
        }

        // Each row's mount: params.rowMounts row by row, or params.mount for all.
        bool[] smdRows = [.. Enumerable.Repeat(mount == "smd", Math.Clamp(rows, 1, MaxRows))];
        if (rowMountNames.Count > 0)
        {
            if (mount is not null)
            {
                reader.Issues.Error(reader.ParamPath("rowMounts"), "Give params.mount or params.rowMounts, not both.");
            }
            else if (rowMountNames.Count != rows || rowMountNames.Any(m => !s_mounts.Contains(m)))
            {
                reader.Issues.Error(reader.ParamPath("rowMounts"), $"rowMounts gives through-hole or smd for each of the {rows} rows.");
            }
            else
            {
                smdRows = [.. rowMountNames.Select(m => m == "smd")];
                if (smdRows.Skip(1).SkipLast(1).Any(x => x))
                {
                    reader.Issues.Error(reader.ParamPath("rowMounts"), "Only the first and last rows may be surface mount: an inner row's feet would run under its neighbours.");
                }
            }
        }

        bool anySmd = smdRows.Any(x => x), allSmd = smdRows.All(x => x), mixed = anySmd && !allSmd;
        bool capped = capD is not null || capE is not null || capA is not null || capT is not null || capStem is not null;
        foreach ((string name, Dimension? dim) in new[] { ("eR", er), ("D", d), ("E", w), ("A2", a2), ("L", l), ("E1", span), ("L3", footDim), ("L1", mating), ("L2", offset), ("Dc", capD), ("Ec", capE), ("Ac", capA), ("Tc", capT), ("bc", capStem) })
        {
            if (dim is { } x && x.Min <= 0)
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero.");
            }
        }

        if (a1 is { } standoff && standoff.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("A1"), "A1 must be at least zero.");
        }

        // Each dimension belongs to one kind of header: refuse the others' rather than ignore them.
        void Only(string name, Dimension? dim, bool fits, string kind)
        {
            if (dim is not null && !fits)
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} is for {kind} headers only.");
            }
        }

        Only("A2", a2, !angled, "vertical");
        Only("L", l, !allSmd, "through-hole");
        Only("E1", span, allSmd && !angled, "vertical surface-mount");
        Only("L3", footDim, anySmd, "surface-mount");
        Only("L1", mating, angled, "right-angle");
        Only("L2", offset, angled, "right-angle");
        foreach ((string name, Dimension? dim) in new[] { ("Dc", capD), ("Ec", capE), ("Ac", capA), ("Tc", capT), ("bc", capStem) })
        {
            Only(name, dim, !angled, "vertical (capped)");
        }

        if (span is not null && footDim is not null)
        {
            reader.Issues.Error(reader.DimPath("L3"), "Give the feet's span E1 or their length L3, not both.");
        }

        if (capped && !angled && (capD is null || capE is null || capA is null))
        {
            reader.Issues.Error(reader.DimPath(capD is null ? "Dc" : capE is null ? "Ec" : "Ac"), "A pick-and-place cap needs its length Dc, width Ec and height Ac together.");
        }

        if (allSmd && rows > 2)
        {
            reader.Issues.Error(reader.ParamPath("rows"), "A surface-mount header has one or two rows.");
        }

        if (!angled && a2 is null)
        {
            reader.Issues.Error(reader.DimPath("A2"), "A vertical header needs A2, the insulator's top above the seating plane.");
        }

        if (!allSmd && l is null)
        {
            reader.Issues.Error(reader.DimPath("L"), "A header with through-hole rows needs L, its tails' length below the seating plane.");
        }

        if (reader.Failed)
        {
            return null;
        }

        if ((long)pins * rows > DefinitionValidator.MaxPins)
        {
            reader.Issues.Error(reader.ParamPath("pins"), $"{pins * rows} pins: at most {DefinitionValidator.MaxPins} are supported.");
            return null;
        }

        // A vertical header with feet stands on them; a right-angle one lies on the board.
        // A vertical surface-mount header stands on its feet, b up, or above their bends (b / 2 + Rf).
        double lift = a1?.Nominal ?? (anySmd && !angled ? Math.Max(b.Nominal, reader.OptionalDim("Rf") is { } bendUp ? Math.Round((b.Nominal / 2) + bendUp.Nominal, 6) : 0) : 0);
        if (a2 is { } top && (top.Nominal >= a.Nominal || top.Nominal <= lift))
        {
            reader.Issues.Error(reader.DimPath("A2"), "The insulator (A2) must be lower than the post tops (A), and above its underside (A1).");
            return null;
        }

        if (angled && a.Nominal <= lift)
        {
            reader.Issues.Error(reader.DimPath("A"), "A right-angle header's insulator top (A) must be above its underside (A1).");
            return null;
        }

        double pitch = e.Nominal, rowPitch = er?.Nominal ?? pitch;
        if (b.Nominal >= Math.Min(pitch, rows > 1 ? rowPitch : pitch))
        {
            reader.Issues.Error(reader.DimPath("b"), "The posts are as wide as the pitch: check b and e.");
            return null;
        }

        // Pin n's place: row 1 on the left, pin 1 at the top; rows step +X, places step −Y, centred on the grid.
        var places = new List<(string Pin, int Row, Vec2 Centre)>();
        for (int n = 1; n <= pins * rows; n++)
        {
            (int row, int place) = numbering switch
            {
                "rows" => ((n - 1) / pins, (n - 1) % pins),
                "dip" => (n - 1) / pins is int r && r % 2 == 1 ? (r, pins - 1 - ((n - 1) % pins)) : ((n - 1) / pins, (n - 1) % pins),
                _ => ((n - 1) % rows, (n - 1) / rows),
            };

            double x = (row - ((rows - 1) / 2.0)) * rowPitch, y = (((pins - 1) / 2.0) - place) * pitch;
            places.Add((n.ToString(CultureInfo.InvariantCulture), row, new Vec2(Math.Round(x, 6), Math.Round(y, 6))));
        }

        Dimension length = d ?? Math.Round(pins * pitch, 6);
        double gridX = ((rows - 1) * rowPitch) + b.Nominal, gridY = ((pins - 1) * pitch) + b.Nominal;
        double near = (rows - 1) / 2.0 * rowPitch;
        Dimension width = w ?? Math.Round(rows * rowPitch, 6);

        // The feet: from L3, or E1 (vertical, every row surface mount), or the defaults.
        double foot = 0;
        if (anySmd)
        {
            double edge = angled ? 0 : (width.Nominal / 2) - near;
            foot = footDim?.Nominal ?? (span is { } given ? (given.Nominal - ((rows - 1) * rowPitch)) / 2 : angled ? RightAngleFoot : Math.Round(edge + 1.0, 2));
            if (!angled && (!(foot > edge) || !(foot > b.Nominal / 2)))
            {
                reader.Issues.Error(reader.DimPath(footDim is not null ? "L3" : "E1"), "The feet must run out past the insulator's sides.");
                return null;
            }

            if (angled && !(foot > b.Nominal / 2))
            {
                reader.Issues.Error(reader.DimPath("L3"), "The feet (L3) must run out past their posts.");
                return null;
            }
        }

        // The bend from post (or leg) into foot (request 20261222-0300 item 2, STEP 2a69b60).
        if (reader.OptionalDim("Rf") is { } rf && (!anySmd || rf.Min <= b.Nominal / 2 || rf.Max >= foot))
        {
            reader.Issues.Error(reader.DimPath("Rf"), anySmd
                ? FormattableString.Invariant($"The foot bend (Rf) must be over half the post ({b.Nominal / 2}) and under the foot's length from the post ({Math.Round(foot, 3)}).")
                : "Rf is the bend into a surface-mount row's feet: this header has none.");
            return null;
        }

        // Each surface-mount row's feet: vertical, one row's alternate (pin 1's to the right) and the
        // outer rows' run outward; right angle, one row's run left, away from the insulator, and the
        // outer rows' outward (the last row's toward the insulator). params.footDirections turns a
        // row's feet either way (request 20261222-0230 item 3, STEP f740256): Harwin M22-543 runs both
        // rows away from the insulator, Sullins VWTD one row's all to one side.
        IReadOnlyList<string> directions = reader.StringList("footDirections");
        if (directions.Count > 0)
        {
            if (!anySmd || directions.Count != rows || directions.Any(x => x is not ("left" or "right" or "alternating")) || (rows > 1 && directions.Contains("alternating")))
            {
                reader.Issues.Error(reader.ParamPath("footDirections"), "footDirections gives each row's feet, row 1 first, one entry a row: left, right or (one row only) alternating, on a header with surface-mount rows.");
                return null;
            }
        }

        string Direction(int row) => directions.Count > 0 ? directions[row] : rows == 1 ? (angled ? "left" : "alternating") : row == 0 ? "left" : "right";
        bool inward = Enumerable.Range(0, rows).Any(r => smdRows[r] && rows > 1 && Direction(r) != (r == 0 ? "left" : "right"));
        var leftFeet = new List<(string Pin, int Row, Vec2 Centre)>();
        var rightFeet = new List<(string Pin, int Row, Vec2 Centre)>();
        var holes = new List<(string Pin, int Row, Vec2 Centre)>();
        foreach (var p in places)
        {
            if (!smdRows[p.Row])
            {
                holes.Add(p);
            }
            else
            {
                string dir = Direction(p.Row);
                (dir == "left" || (dir == "alternating" && places.IndexOf(p) % 2 == 1) ? leftFeet : rightFeet).Add(p);
            }
        }

        double reach = near + foot;
        // A foot's flat runs from the bend at its post's outer face to its tip, foot - b/2 long: the IPC
        // heel lies at the bend, and the heel goal takes the land in under the post. A foot turned in
        // under the header reaches foot − near from the centre, its row its own.
        Dimension contact = Math.Round(foot - (b.Nominal / 2), 6);
        // The tips' reach keeps the drawing's tolerance (request 20261222-0300 item 4): E1 is the span
        // over them, L3 each foot from its post.
        Dimension outward = footDim is { } l3 ? l3.Shift(near) : span is { } over ? over.Scale(0.5) : Math.Round(reach, 6);
        bool staggered = rows == 1 && leftFeet.Count > 0 && rightFeet.Count > 0;
        LeadRow Row(PackageSide side, IEnumerable<(string Pin, int Row, Vec2 Centre)> leads, Dimension tip) =>
            new(side, LeadType.GullWing, tip, contact, b, [.. leads.Select(p => new Lead(p.Pin, p.Centre.Y))]) { FeetUnderBody = true, Staggered = staggered };
        List<LeadRow> leadRows = [];
        foreach (var group in leftFeet.GroupBy(p => p.Centre.X < 0 || rows == 1).OrderByDescending(g => g.Key))
        {
            leadRows.Add(Row(PackageSide.Left, group.OrderByDescending(p => p.Centre.Y), group.Key ? outward : outward.Shift(-2 * near)));
        }

        foreach (var group in rightFeet.GroupBy(p => p.Centre.X > 0 || rows == 1).OrderByDescending(g => g.Key))
        {
            leadRows.Add(Row(PackageSide.Right, group.OrderBy(p => p.Centre.Y), group.Key ? outward : outward.Shift(-2 * near)));
        }

        IReadOnlyList<PointTerminal> points = [.. holes.Select(p => new PointTerminal(p.Pin, p.Centre))];
        LeadSection? holeLead = allSmd || mixed ? null : new LeadSection(b, b);
        string? reason = mixed ? MixedReason : inward ? InwardReason : allSmd ? null : ThroughHoleReason;
        if (angled)
        {
            return RightAngleGeometry(reader, [.. places.Select(p => p.Centre)], points, leadRows, holeLead, reason, length, a, lift, w, mating, offset, b, rowPitch, rows, gridX, gridY, foot, smdRows[^1]);
        }

        PackageGeometry geometry = new(Id, width, length, a.Max, leadRows)
        {
            Points = points,
            Standoff = lift,
            // The profile's through-hole rule sizes the holes from the square posts' diagonal.
            HoleLead = holeLead,
            ManufacturerOnly = reason,
        };
        return capD is { } cd && capE is { } ce && capA is { } ca ? WithCap(reader, geometry, cd, ce, ca, a, a2!.Value, capT, capStem, width, length) : geometry;
    }

    /// <summary>
    /// A vertical header with a pick-and-place cap (Harwin M20-877…P/R): the cap's top Ac above the
    /// insulator's sets the part's height, and the courtyard takes in its plate, Dc along the rows and
    /// Ec across them, centred on the insulator.
    /// </summary>
    private static PackageGeometry? WithCap(PackageReader reader, PackageGeometry geometry, Dimension capD, Dimension capE, Dimension capA, Dimension a, Dimension a2, Dimension? thickness, Dimension? stem, Dimension width, Dimension length)
    {
        double top = a2.Nominal + capA.Nominal;
        if (!(top > a.Nominal))
        {
            reader.Issues.Error(reader.DimPath("Ac"), "The cap's top (A2 + Ac) must stand above the post tips (A).");
            return null;
        }

        if (stem is { } s && s.Nominal >= Math.Min(capD.Nominal, capE.Nominal))
        {
            reader.Issues.Error(reader.DimPath("bc"), "The cap's stem (bc) must be narrower than its plate.");
            return null;
        }

        if (stem is null && thickness is { } t && top - t.Nominal > a.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("Tc"), "Without a stem the cap's plate rests on the post tips: Tc must reach down to them (A2 + Ac - Tc no higher than A).");
            return null;
        }

        double hx = Math.Max(capE.Nominal, width.Nominal) / 2, hy = Math.Max(capD.Nominal, length.Nominal) / 2;
        var cap = new Rect2(new Vec2(-hx, -hy), new Vec2(hx, hy));
        return geometry with
        {
            Height = Math.Max(geometry.Height, Math.Round(top, 6)),
            Extent = geometry.Extent is { } x ? x.Union(cap) : cap,
            Notes = [.. geometry.Notes, FormattableString.Invariant($"pick-and-place cap {capD.Nominal} x {capE.Nominal}, its top {Math.Round(top, 3)} mm above the board: in the courtyard and the part's height")],
        };
    }

    /// <summary>
    /// A right-angle header: its rows at the grid, the insulator to their right, L2 from the nearest
    /// row to its rear and E deep, the posts L1 beyond its front. Through-hole rows are holes; a
    /// surface-mount row's feet run left (one row, or the first) or right, toward the insulator (the
    /// last row of several), and must stop short of it unless it stands clear of them. The courtyard
    /// takes them all in.
    /// </summary>
    private PackageGeometry? RightAngleGeometry(PackageReader reader, IReadOnlyList<Vec2> posts, IReadOnlyList<PointTerminal> points, List<LeadRow> leadRows, LeadSection? holeLead, string? reason, Dimension length, Dimension a, double lift, Dimension? depth, Dimension? mating, Dimension? offset, Dimension b, double rowPitch, int rows, double gridX, double gridY, double foot, bool lastRowSmd)
    {
        double near = (rows - 1) / 2.0 * rowPitch;
        double rear = near + (offset?.Nominal ?? RightAngleTailOffset), front = rear + (depth?.Nominal ?? RightAngleDepth);
        double tips = front + (mating?.Nominal ?? RightAngleMating);
        if (rear - near < b.Nominal)
        {
            reader.Issues.Error(reader.DimPath("L2"), "The insulator's rear (L2) must stand clear of the nearest row's tails or legs, at least the post size b behind them.");
            return null;
        }

        // As the STEP template checks it: the foot, with its post's half width, must end short of the rear.
        if (rows > 1 && lastRowSmd && lift < b.Nominal - 1e-9 && foot + (b.Nominal / 2) > (rear - near) + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("L3"), "The last row's feet run toward the insulator and must stop short of its rear (L2), unless it stands clear of them (A1 at least b).");
            return null;
        }

        var notes = new List<string>();
        foreach ((string name, Dimension? given, double fallback) in new[] { ("E", depth, RightAngleDepth), ("L1", mating, RightAngleMating), ("L2", offset, RightAngleTailOffset) })
        {
            if (given is null)
            {
                notes.Add(FormattableString.Invariant($"right angle: {name} assumed {fallback} mm (typical)"));
            }
        }

        double half = length.Nominal / 2, halfPins = gridY / 2;
        double left = leadRows.Any(r => r.Side == PackageSide.Left) ? Math.Max(gridX / 2, near + foot) : gridX / 2;
        IReadOnlyList<Vec2> outline = [new(rear, -half), new(front, -half), new(front, half), new(rear, half)];

        // Each place's posts seen from above (request 20261222-0225): the tail from the farthest
        // row's post back to the insulator's rear, and the mating post from its front out to the
        // tip, chamfered as the 3D body's (0.15, under half the post). A two-row header's posts at
        // one place lie over each other: drawn once, as their union.
        double hb = b.Nominal / 2, chamfer = 0.15 < hb ? 0.15 : 0;
        var leadOutlines = new List<IReadOnlyList<Vec2>>();
        foreach (IGrouping<double, Vec2> place in posts.GroupBy(p => Math.Round(p.Y, 6)).OrderByDescending(g => g.Key))
        {
            double y = place.Key, start = place.Min(p => p.X) - hb;
            if (rear > start + 1e-9)
            {
                leadOutlines.Add([R(rear, y + hb), R(start, y + hb), R(start, y - hb), R(rear, y - hb)]);
            }

            leadOutlines.Add(chamfer > 0
                ? [R(front, y + hb), R(tips - chamfer, y + hb), R(tips, y + hb - chamfer), R(tips, y - hb + chamfer), R(tips - chamfer, y - hb), R(front, y - hb)]
                : [R(front, y + hb), R(tips, y + hb), R(tips, y - hb), R(front, y - hb)]);
        }

        static Vec2 R(double x, double y) => new(Math.Round(x, 6), Math.Round(y, 6));
        return new PackageGeometry(Id, Math.Round(gridX, 6), Math.Round(gridY, 6), a.Max, leadRows)
        {
            LeadOutlines = leadOutlines,
            Points = points,
            Standoff = lift,
            HoleLead = holeLead,
            ManufacturerOnly = reason,
            Outline = outline,
            Extent = new Rect2(new Vec2(-Math.Round(left, 6), -Math.Max(half, halfPins)), new Vec2(Math.Round(tips, 6), Math.Max(half, halfPins))),
            Notes = notes,
        };
    }
}

/// <summary>
/// Any part described by its body outline and the manufacturer's land pattern: connectors,
/// modules, switches and other parts without a standard terminal geometry.
/// </summary>
public sealed class CustomFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "custom";

    /// <inheritdoc/>
    public override string Title => "Custom outline (manufacturer land pattern)";

    /// <inheritdoc/>
    public override string Description =>
        "Connectors, modules and other parts without a standard terminal geometry: the body outline from the drawing, and the pads from landPatterns.manufacturer (explicit pads, with drill for through-hole pins). " +
        "The origin is the body centre; use offsetX and offsetY when the drawing dimensions the pads from pin 1 or another datum. The 3D model is the body box with a pin or terminal at each pad.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "J";

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.Custom;

    /// <inheritdoc/>
    public override bool TakesBoardHole => true;

    /// <inheritdoc/>
    public override bool TakesHoles => true;

    /// <inheritdoc/>
    public override bool TakesOutline => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along Y"),
        new("E", "Body width along X"),
        new("A", "Height above the seating plane"),
        new("A1", "Standoff: from the seating plane to the body's underside (default 0)", Required: false),
        new("L", "Through-hole pin length below the seating plane, for the 3D model", Required: false),
        new("b", "Through-hole pin size, its largest across (a round pin's diameter, a flat one's diagonal), for the 3D model (default 0.7 × the drill) and the profile's through-hole levels: with it, every plated round hole gets least, nominal and most land patterns beside the maker's (a pad's lead overrides it)", Required: false),
    ];

    private static readonly string[] s_marks = ["dot", "bar"];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("polarised", ParameterType.Boolean, "Whether pin 1 is marked (default true): false for a part with no polarity, such as a bidirectional TVS, leaves off the silkscreen mark and the assembly chamfer"),
        new("polarityMark", ParameterType.String, "The silkscreen's pin-1 mark: dot (default), or bar, a diode's cathode bar across the body's end at pad 1", Allowed: s_marks),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension? a1 = reader.OptionalDim("A1"), l = reader.OptionalDim("L"), b = reader.OptionalDim("b");
        if (a1 is { } s && (s.Min < 0 || s.Nominal >= a.Nominal))
        {
            reader.Issues.Error(reader.DimPath("A1"), "The standoff (A1) must be at least zero and below the height (A).");
        }

        foreach ((string name, Dimension? dim) in new[] { ("L", l), ("b", b) })
        {
            if (dim is { } x && x.Min <= 0)
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero.");
            }
        }

        // A hole through the board under the part, as for a reverse-mount PLCC LED shining down through
        // it (SunLED XZMDKCBDDG45S-9; request 20261214-0300).
        List<IReadOnlyList<Vec2>> holes = reader.Package.BoardHole is BoardHoleDefinition hole && BoardHoleReading.Outline(reader, hole) is { } outline ? [outline] : [];
        // A part with no polarity (a bidirectional TVS), or a diode marked with a cathode bar
        // (request 20261214-2140).
        bool polarised = reader.Bool("polarised", fallback: true);
        if (!polarised && reader.String("polarityMark") is not null)
        {
            reader.Issues.Error(reader.ParamPath("polarityMark"), "polarityMark says how pin 1 is marked: leave it out when polarised is false.");
        }

        return reader.Failed ? null : new PackageGeometry(Id, e, d, a.Max, []) { Standoff = a1?.Nominal ?? 0, BoardHoles = holes, Polarised = polarised, PolarityBar = reader.String("polarityMark") == "bar", PinSize = b };
    }
}

/// <summary>Shared reading of the two-lead through-hole families.</summary>
internal static class LeadedReading
{
    public static ParameterSpec Polarised { get; } = new("polarised", ParameterType.Boolean, "Whether pin 1 is marked (electrolytic capacitors: pin 1 is the positive lead; diodes: pin 1 is the cathode); default false");

    /// <summary>Whether a boolean parameter is true (read after validation).</summary>
    public static bool Flag(PackageDefinition package, string name) =>
        package.Params is not null && package.Params.TryGetValue(name, out System.Text.Json.JsonElement e) && e.ValueKind == System.Text.Json.JsonValueKind.True;

    /// <summary>Pin 1 on the left and pin 2 on the right, <paramref name="spacing"/> apart.</summary>
    public static IReadOnlyList<PointTerminal> Pair(double spacing) =>
    [
        new("1", new Vec2(Math.Round(-spacing / 2, 6), 0)),
        new("2", new Vec2(Math.Round(spacing / 2, 6), 0)),
    ];

    /// <summary>Errors for optional dimensions that are not positive.</summary>
    public static void Positive(PackageReader reader, params (string Name, Dimension? Dim)[] dims)
    {
        foreach ((string name, Dimension? dim) in dims)
        {
            if (dim is { } x && x.Min <= 0)
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero.");
            }
        }
    }
}

/// <summary>
/// Radial leaded parts standing on the board: aluminium electrolytic, film and disc capacitors,
/// and similar cylinders with two leads out of the bottom. IPC-7351 has no zero orientation for
/// through-hole parts; as for its two-terminal SMD parts, the leads lie along X with pin 1 (the
/// positive lead of a polarised capacitor) on the left.
/// </summary>
public sealed class RadialFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "radial";

    /// <summary>A through-hole LED drawn as a radial part takes its emitters' colours for its body.</summary>
    public override bool TakesEmitters => true;

    /// <summary>A polarised radial part is an electrolytic capacitor, pin 1 its positive lead.</summary>
    public override bool IsPolarisedCapacitor(PackageDefinition package) => LeadedReading.Flag(package, "polarised");

    /// <inheritdoc/>
    public override string Title => "Radial leaded (through-hole)";

    /// <inheritdoc/>
    public override string Description =>
        "Cylindrical parts standing on the board with two leads out of the bottom: aluminium electrolytic, film and disc capacitors. " +
        "The leads lie along X, pin 1 on the left (the positive lead when polarised). " +
        "The footprint is the manufacturer's (landPatterns.manufacturer with padWidth, padLength and drill), or else the profile's through-hole rule from the lead diameter b.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "C";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.RoundLeads;

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body diameter"),
        new("A", "Height above the seating plane (body top, including any sleeve)"),
        new("A1", "Standoff: from the seating plane to the body's underside (default 0)", Required: false),
        new("e", "Lead spacing at the holes (F or P on most datasheets; with formed leads, the formed pitch)"),
        new("e1", "Formed leads: the lead spacing where the leads leave the can (the bulk pitch, before forming). Needs A1, the can's height above the board; the electrolytic model draws the kink", Required: false),
        new("H0", "Formed leads: the height above the board where the kink ends and the leads run straight down (the clinch height). Left out, the kink sits just under the can, the can resting on it", Required: false),
        new("b", "Lead diameter (d on most datasheets)"),
        new("L", "Lead length below the seating plane, for the 3D model", Required: false),
        new("Hs", "Electrolytic style: how far the rubber seal sits up inside the sleeve's bottom lip, for the 3D model (default min(0.3, 0.04 × the body length)), or inside a bare can's rolled end (default 6 % of D)", Required: false),
    ];

    private static readonly string[] s_styles = ["plain", "electrolytic"];
    private static readonly string[] s_vents = ["none", "cross", "y", "k"];
    private static readonly string[] s_stripes = ["none", "negative", "both", "top"];
    private static readonly string[] s_cans = ["sleeved", "bare"];
    private static readonly string[] s_bareSizes = ["crimpDepth", "crimpHeight", "rimWidth"];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        LeadedReading.Polarised,
        new("style", ParameterType.String, "The 3D model: electrolytic (an aluminium can: printed sleeve, a stripe over the negative lead, a rolled groove, a rubber seal and a vented top; the default when polarised) or plain (a cylinder; the default otherwise, and for a through-hole LED that lists package.emitters, whose body takes their colour)", Allowed: s_styles),
        new("vent", ParameterType.String, "Electrolytic style: the vent stamped into the top, none (the default), cross, y or k. Give one only where the datasheet or photos show it", Allowed: s_vents),
        new("stripe", ParameterType.String, "Electrolytic style: the polarity mark, none, negative (a stripe down the sleeve over pin 2), both (a stripe over each lead, as some bipolar cans are marked) or top (a printed segment of the can's top on pin 2's side and no stripe, as laminated-case cans are marked). Default negative when polarised, none when not (a bipolar can)", Allowed: s_stripes),
        new("topMarkInset", ParameterType.Number, "Electrolytic style with stripe top, or a bare can: the top mark's chord's distance from the can's axis, in mm (default a tenth of the radius); larger draws a narrower mark"),
        new("can", ParameterType.String, "Electrolytic style: the can, sleeved (the default) or bare, as through-hole polymer capacitors are: satin aluminium, a flat top out to a rounded edge (body.topRound, default 6 % of D), the polarity printed on the top (stripe top, its default when polarised; none leaves it off), and a crimped neck above a rolled end with the seal set back inside. body.colour paints the can and body.markColour the mark", Allowed: s_cans),
        new("crimpDepth", ParameterType.Number, "Bare can: how deep the crimped neck near the base is, in mm (default 6 % of D)"),
        new("crimpHeight", ParameterType.Number, "Bare can: the height of the neck's narrowest part above the can's base, in mm (default just over the rolled end)"),
        new("rimWidth", ParameterType.Number, "Bare can: how wide the can's rolled end is round the seal, seen from below, in mm (default 9 % of D)"),
        new("joggleAngle", ParameterType.Number, "Formed leads: the kink's lean from vertical, in degrees (over 0, at most 85). Left out, 45 where that fits between H0 (or the board) and the can, else the least that fits"),
    ];

    /// <summary>Whether the 3D model is an electrolytic can: params.style, or else polarised.</summary>
    public static bool Electrolytic(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("style", out System.Text.Json.JsonElement s) && s.ValueKind == System.Text.Json.JsonValueKind.String
            ? s.GetString() == "electrolytic"
            : package.Emitters is null && (LeadedReading.Flag(package, "polarised") || BareCan(package));
    }

    /// <summary>Whether the 3D model is a bare aluminium can, with no sleeve: params.can bare (request 20261224-0745).</summary>
    public static bool BareCan(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("can", out System.Text.Json.JsonElement c) && c.ValueKind == System.Text.Json.JsonValueKind.String && c.GetString() == "bare";
    }

    /// <summary>
    /// Checks a bare can's settings: it has no sleeve to print a stripe on, so its polarity is on its
    /// top, and only it has a crimp and a rolled end to size.
    /// </summary>
    private static void CheckCan(PackageReader reader, bool bare)
    {
        foreach (string size in s_bareSizes)
        {
            if (reader.Number(size) is not double v)
            {
                continue;
            }

            if (!bare)
            {
                reader.Issues.Error(reader.ParamPath(size), $"{size} sizes a bare can: give can bare with it.");
            }
            else if (!(v > 0))
            {
                reader.Issues.Error(reader.ParamPath(size), $"{size} must be greater than zero.");
            }
        }

        if (!bare)
        {
            return;
        }

        if (!Electrolytic(reader.Package))
        {
            reader.Issues.Error(reader.ParamPath("can"), "A bare can is an electrolytic style: leave out style plain and package.emitters.");
        }

        if (reader.String("stripe") is "negative" or "both")
        {
            reader.Issues.Error(reader.ParamPath("stripe"), "A bare can has no sleeve to print a stripe on: its polarity is on its top (stripe top, the default when polarised, or none).");
        }

        if (reader.Package.Body?.TopRound is double round && !(round > 0))
        {
            reader.Issues.Error($"{reader.Path}.body.topRound", "The top round is a radius greater than zero.");
        }

        if (reader.Package.Body?.StripeColour is not null)
        {
            reader.Issues.Warning($"{reader.Path}.body.stripeColour", "A bare can has no stripe to colour: body.markColour paints the mark on its top.");
        }
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), a = reader.Positive("A"), e = reader.Positive("e"), b = reader.Positive("b");
        Dimension? a1 = reader.OptionalDim("A1"), l = reader.OptionalDim("L"), seal = reader.OptionalDim("Hs"), bulk = reader.OptionalDim("e1"), kink = reader.OptionalDim("H0");
        bool polarised = reader.Bool("polarised");
        reader.String("style");
        if (reader.Package.Emitters is not null && reader.String("style") == "electrolytic")
        {
            reader.Issues.Error($"{reader.Path}.emitters", "An electrolytic can has no lens: give style plain for a through-hole LED.");
        }

        reader.String("vent");
        reader.String("can");
        bool bare = BareCan(reader.Package);
        CheckCan(reader, bare);
        bool topMark = reader.String("stripe") is string stripe ? stripe == "top" : bare && polarised;
        if (!topMark && reader.Number("topMarkInset") is not null)
        {
            reader.Issues.Error(reader.ParamPath("topMarkInset"), "topMarkInset places the can top's polarity mark: give stripe top with it.");
        }
        else if (reader.Number("topMarkInset") is double inset && (!(inset >= 0) || inset >= d.Nominal / 2))
        {
            reader.Issues.Error(reader.ParamPath("topMarkInset"), "topMarkInset is the top mark's chord's distance from the can's axis: from 0 to less than the radius D/2.");
        }
        if (reader.Number("joggleAngle") is double lean)
        {
            if (bulk is null)
            {
                reader.Issues.Error(reader.ParamPath("joggleAngle"), "The joggle angle is for formed leads: give e1 too.");
            }
            else if (!(lean > 0) || lean > 85)
            {
                reader.Issues.Error(reader.ParamPath("joggleAngle"), "The joggle angle must be over 0 and at most 85 degrees from vertical.");
            }
        }
        LeadedReading.Positive(reader, ("L", l), ("Hs", seal), ("e1", bulk));
        if (bulk is not null && a1 is null)
        {
            reader.Issues.Error(reader.DimPath("A1"), "Formed leads (e1) lift the can off the board: give A1, the height of the can's base above the board.");
        }

        if (kink is { } k)
        {
            if (bulk is null)
            {
                reader.Issues.Error(reader.DimPath("H0"), "The kink height (H0) is for formed leads: give e1 too.");
            }
            else if (k.Min < 0 || (a1 is { } can && k.Nominal >= can.Nominal))
            {
                reader.Issues.Error(reader.DimPath("H0"), "The kink height (H0) must be at least zero and below the can (A1).");
            }
        }

        if (a1 is { } s && (s.Min < 0 || s.Nominal >= a.Nominal))
        {
            reader.Issues.Error(reader.DimPath("A1"), "The standoff (A1) must be at least zero and below the height (A).");
        }

        if (reader.Failed)
        {
            return null;
        }

        if (b.Nominal >= e.Nominal)
        {
            reader.Issues.Error(reader.DimPath("b"), "The leads are as thick as their spacing: check b and e.");
            return null;
        }

        if (bulk is { } formed && b.Nominal >= formed.Nominal)
        {
            reader.Issues.Error(reader.DimPath("e1"), "The leads are as thick as their spacing at the can: check b and e1.");
            return null;
        }

        if (bulk is not null && !Electrolytic(reader.Package))
        {
            reader.Issues.Info(reader.DimPath("e1"), "The plain 3D model draws the leads straight at the holes; the electrolytic style draws the kink.");
        }

        if ((bulk ?? e).Nominal + b.Nominal > d.Nominal)
        {
            reader.Issues.Warning(reader.DimPath("e"), "The leads leave the body outside its diameter: check e against D.");
        }

        return new PackageGeometry(Id, d, d, a.Max, [])
        {
            Points = LeadedReading.Pair(e.Nominal),
            HoleLead = new LeadSection(b, b, Round: true),
            Standoff = a1?.Nominal ?? 0,
            Polarised = polarised,
            Round = true,
            // The negative lead, which the sleeve's stripe sits over, is pin 2.
            PolarityDesignator = polarised ? "2" : null,
        };
    }
}

/// <summary>
/// Axial leaded parts lying on the board: resistors, diodes (DO-35, DO-41, DO-201) and other
/// cylinders with a lead out of each end, bent down into holes <c>e</c> apart. The body lies
/// along X, pin 1 on the left (a diode's cathode, the banded end).
/// </summary>
public sealed class AxialFamily : PackageFamily
{
    /// <inheritdoc/>
    private static readonly string[] s_polarities = ["cathode-first", "positive-first"];

    public override string Id => "axial";

    /// <summary>An axial part is a polarised capacitor when its polarity says pin 1 is the positive lead.</summary>
    public override bool IsPolarisedCapacitor(PackageDefinition package) => PositiveFirst(package);

    /// <summary>Whether pin 1 is the positive lead of a polarised capacitor (polarity positive-first), its band at pin 2.</summary>
    public static bool PositiveFirst(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("polarity", out System.Text.Json.JsonElement e) && e.ValueKind == System.Text.Json.JsonValueKind.String && e.GetString() == "positive-first";
    }

    /// <inheritdoc/>
    public override string Title => "Axial leaded (through-hole)";

    /// <inheritdoc/>
    public override string Description =>
        "Cylindrical parts lying on the board with a lead out of each end, bent down into the holes: resistors and DO-35/DO-41 diodes. " +
        "The body lies along X, pin 1 on the left (the cathode when polarised). e is the hole spacing the leads are formed to. " +
        "The footprint is the manufacturer's (landPatterns.manufacturer with padWidth and drill), or else the profile's through-hole rule from the lead diameter b.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "R";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.RoundLeads;

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Body length"),
        new("D", "Body diameter"),
        new("A1", "Gap from the seating plane to the body's underside (default 0)", Required: false),
        new("e", "Hole spacing the leads are bent to"),
        new("b", "Lead diameter (d on most datasheets)"),
        new("L1", "Lead length below the seating plane, for the 3D model", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        LeadedReading.Polarised,
        new("polarity", ParameterType.String, "What pin 1 is on a polarised part: cathode-first (the default: a diode, pin 1 its banded cathode) or positive-first (a polarised capacitor, pin 1 its positive lead, the band at the negative end; implies polarised)", Allowed: s_polarities),
        new("material", ParameterType.String, "What the body is, for the 3D model: moulded (the default, opaque) or glass (translucent amber, a black band: DO-35, glass DO-41); body.colour and body.stripeColour override either", Allowed: ["moulded", "glass"]),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), d = reader.Positive("D"), e = reader.Positive("e"), b = reader.Positive("b");
        Dimension? a1 = reader.OptionalDim("A1"), l1 = reader.OptionalDim("L1");
        bool polarised = reader.Bool("polarised") || reader.String("polarity", "cathode-first") == "positive-first";
        reader.String("material");
        LeadedReading.Positive(reader, ("L1", l1));
        if (a1 is { } s && s.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("A1"), "The gap under the body (A1) must be at least zero.");
        }

        if (reader.Failed)
        {
            return null;
        }

        // Each lead leaves the body on its axis and turns down with a bend radius of about its own
        // diameter, so the holes must clear the body by at least one lead diameter each side.
        if (e.Nominal < l.Max + (2 * b.Nominal))
        {
            reader.Issues.Error(reader.DimPath("e"), $"The leads cannot be bent down {e.Nominal} mm apart round a body {l.Max} mm long: e must be at least L + 2b ({Math.Round(l.Max + (2 * b.Nominal), 3)}).");
            return null;
        }

        if (b.Nominal >= d.Nominal)
        {
            reader.Issues.Error(reader.DimPath("b"), "The leads are as thick as the body: check b and D.");
            return null;
        }

        double gap = a1?.Nominal ?? 0;
        return new PackageGeometry(Id, l, d, gap + d.Max, [])
        {
            Points = LeadedReading.Pair(e.Nominal),
            HoleLead = new LeadSection(b, b, Round: true),
            Standoff = gap,
            Polarised = polarised,
        };
    }
}

/// <summary>
/// TO-220 style power packages mounted vertically: a moulded body on a metal tab with a mounting
/// hole, and a single row of leads out of the bottom. Dimensions use the letters of ST's TO-220
/// drawings (e.g. DS0422 Table 19). Zero orientation follows IPC-7351's TO outlines (DPAK: pin 1
/// at the upper left, the tab on the right): seen from above, the leads run down Y with pin 1 at
/// the top, the tab's back toward +X. The origin is the body's centre.
/// </summary>
public sealed class To220Family : PackageFamily
{
    /// <summary>The most lead places read.</summary>
    public const int MaxPlaces = 15;

    /// <inheritdoc/>
    public override string Id => "to-220";

    /// <inheritdoc/>
    public override string Title => "TO-220 / TO-247 (vertical through-hole)";

    /// <inheritdoc/>
    public override string Description =>
        "Power packages standing on the board: a moulded body on a metal tab with a mounting hole, and a row of leads out of the bottom. " +
        "Seen from above the leads run down Y with pin 1 at the top and the tab's back toward +X. J1 is the distance from the tab's back to the leads. " +
        "The footprint is the manufacturer's (landPatterns.manufacturer with padWidth, padLength and drill), or else the profile's through-hole rule from the lead section b × c.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "Q";

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.ThroughHole;

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("A", "Overall thickness, from the tab's back to the body's front"),
        new("D", "Height from the body's underside to the tab's top"),
        new("E", "Width"),
        new("F", "Tab thickness"),
        new("H1", "Height of the bare tab above the moulding"),
        new("J1", "From the tab's back to the leads' back faces"),
        new("Q", "From the tab's top to the mounting hole's centre", Required: false),
        new("P", "Mounting hole diameter (ØP)", Required: false),
        new("e", "Lead pitch"),
        new("b", "Lead width (the part through the board)"),
        new("b1", "Lead width at the shoulder, under the body", Required: false),
        new("c", "Lead thickness"),
        new("L", "Lead length from the body's underside to the lead end; lying (params.mount horizontal), the leads' length below the board"),
        new("L1", "Shoulder length below the body: the body sits this high when the shoulders rest on the board (jogged leads without shoulders: the jogs' end, Lj + Hj). Standing parts only", Required: false),
        // Staggered and formed leads (request 20261222-0230 item 1; STEP To220, 5a08af0).
        new("R1", "Vertical, staggered rows: row 1's hole line from the tab's back. A row off the leads' own line (J1 + c/2) has its leads jogged to it (TI NDH0005D: 8.24 to 8.70 and 4.24 to 4.70); default the leads' own line", Required: false),
        new("R2", "Vertical: row 2's hole line from the tab's back", Required: false),
        new("R3", "Vertical: row 3's hole line from the tab's back", Required: false),
        new("R4", "Vertical: row 4's hole line from the tab's back", Required: false),
        new("Lj", "Vertical, jogged rows: the straight run below the body before the jog, for the 3D body (default 3.5)", Required: false),
        new("Hj", "Vertical, jogged rows: the jog's drop, for the 3D body (default 2.0)", Required: false),
        new("B1", "Horizontal (params.mount horizontal): row 1's bend distance, from the body's lead end to the leads' run down through the board (TI NEB0005E: 2.36 and 6.48; default 3.0)", Required: false),
        new("B2", "Horizontal: row 2's bend distance from the body's lead end", Required: false),
        new("B3", "Horizontal: row 3's bend distance from the body's lead end", Required: false),
        new("B4", "Horizontal: row 4's bend distance from the body's lead end", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("pins", ParameterType.Integer, "Lead places, including empty ones (default 3)"),
        new("omit", ParameterType.IntegerList, "Empty lead places, numbered from the top as if every place were filled (TO-220AC: [2])"),
        new("mount", ParameterType.String, "vertical (the default: standing on the board, tab upright) or horizontal (lying tab-down, the leads bent down through the board B1 to B4 from the body)", Allowed: ["vertical", "horizontal"]),
        new("placeRows", ParameterType.IntegerList, "Each lead place's row (1 to 4), omitted places included, where the leads are staggered over several hole rows (default: one row; with two rows, odd places in row 1 and even ones in row 2)"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension a = reader.Positive("A"), d = reader.Positive("D"), e = reader.Positive("E"), f = reader.Positive("F"), h1 = reader.Positive("H1"), j1 = reader.Positive("J1");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), c = reader.Positive("c"), l = reader.Positive("L");
        Dimension l1 = Horizontal(reader.Package) ? reader.OptionalDim("L1") ?? Dimension.Exact(0) : reader.Positive("L1");
        Dimension? q = reader.OptionalDim("Q"), p = reader.OptionalDim("P"), b1 = reader.OptionalDim("b1");
        LeadedReading.Positive(reader, ("Q", q), ("P", p), ("b1", b1));
        int places = reader.Int("pins", 3);
        if (places is < 2 or > MaxPlaces)
        {
            reader.Issues.Error(reader.ParamPath("pins"), $"pins must be between 2 and {MaxPlaces}.");
            places = -1;
        }

        if (reader.Failed || places < 0 || QuadReading.Omitted(reader, places) is not { } omit)
        {
            return null;
        }

        if (omit.Distinct().Count() >= places)
        {
            reader.Issues.Error(reader.ParamPath("omit"), "At least one lead must remain.");
            return null;
        }

        (string Name, bool Bad, string Message)[] checks =
        [
            ("F", f.Nominal >= a.Nominal, "The tab (F) must be thinner than the package (A)."),
            ("J1", j1.Nominal + c.Nominal > a.Nominal, "The leads (J1 + c) must lie within the package's thickness (A)."),
            ("H1", h1.Nominal >= d.Nominal, "The bare tab (H1) must be lower than the package (D)."),
            ("L1", l1.Nominal >= l.Nominal, "The shoulders (L1) must be shorter than the leads (L)."),
            ("b", b.Nominal >= pitch.Nominal, "The leads are as wide as the pitch: check b and e."),
            ("e", (places - 1) * pitch.Nominal + b.Nominal > e.Max + 1e-9, "The leads reach beyond the package's width: check e, pins and E."),
            ("Q", q is { } qq && qq.Nominal >= h1.Nominal, "The mounting hole (Q) must lie in the bare tab (H1)."),
            ("P", p is { } pp && pp.Nominal >= Math.Min(e.Nominal, 2 * (q?.Nominal ?? h1.Nominal / 2)), "The mounting hole (P) does not fit the tab."),
        ];

        foreach ((string name, bool bad, string message) in checks.Where(x => x.Bad))
        {
            reader.Issues.Error(reader.DimPath(name), message);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (RowLines(reader, a, d, j1, c) is not { } rowX || PlaceRows(reader, places, rowX.Count) is not { } placeRows)
        {
            return null;
        }

        // Each place's hole: its row's line, pin 1 at the top. Standing up, a row's line is J1 (to the
        // leads' back faces, as ST draws it) plus half their thickness in from the tab's back at +A/2,
        // or the row's R; lying down, B in front of the body's lead end at −D/2.
        var points = new List<PointTerminal>();
        int pin = 0;
        for (int place = 0; place < places; place++)
        {
            if (omit.Contains(place + 1))
            {
                continue;
            }

            double y = (((places - 1) / 2.0) - place) * pitch.Nominal;
            points.Add(new PointTerminal((++pin).ToString(CultureInfo.InvariantCulture), new Vec2(rowX[placeRows[place]], Math.Round(y, 6))));
        }

        // Without the manufacturer's land pattern the house through-hole rule sizes the holes from the
        // lead section, as for DIP (request 20261211-0650: ST gives no hole pattern for its TO-220s).
        return Horizontal(reader.Package)
            ? new PackageGeometry(Id, d, e, a.Max, []) { Points = points, Standoff = 0, HoleLead = new LeadSection(b, c), Extent = HorizontalReach(points, d, e, b) }
            : new PackageGeometry(Id, a, e, l1.Nominal + d.Max, []) { Points = points, Standoff = l1.Nominal, HoleLead = new LeadSection(b, c) };
    }

    /// <summary>Whether the part lies tab-down on the board (params.mount horizontal).</summary>
    public static bool Horizontal(PackageDefinition package) =>
        package.Params is not null && package.Params.TryGetValue("mount", out System.Text.Json.JsonElement m) && m.ValueKind == System.Text.Json.JsonValueKind.String && m.GetString() == "horizontal";

    /// <summary>The default bend distance of a lying part's leads from the body (the STEP template's typical value).</summary>
    public const double HorizontalBend = 3.0;

    /// <summary>The rows of a part, standing (R1 to R4, from the tab's back) or lying (B1 to B4, from the body's lead end).</summary>
    public static IReadOnlyList<Dimension> Rows(PackageDefinition package, string letter) =>
        [.. Enumerable.Range(1, 4).Select(n => package.Dims.TryGetValue(letter + n.ToString(CultureInfo.InvariantCulture), out Dimension r) ? (Dimension?)r : null).TakeWhile(r => r is not null).Select(r => r!.Value)];

    /// <summary>
    /// Each row's hole line along X in the footprint frame, or null after an error: standing, A/2 − R
    /// (one row on the leads' own line by default); lying, −D/2 − B (one row 3.0 out by default).
    /// </summary>
    private static List<double>? RowLines(PackageReader reader, Dimension a, Dimension d, Dimension j1, Dimension c)
    {
        bool lying = Horizontal(reader.Package);
        string mine = lying ? "B" : "R", other = lying ? "R" : "B";
        foreach (string name in Enumerable.Range(1, 4).Select(n => other + n.ToString(CultureInfo.InvariantCulture)).Append(lying ? "Lj" : "").Append(lying ? "Hj" : ""))
        {
            if (name.Length > 0 && reader.OptionalDim(name) is not null)
            {
                reader.Issues.Error(reader.DimPath(name), lying
                    ? $"{name} places a standing part's rows or jogs: a horizontal part's rows are B1 to B4."
                    : $"{name} is a horizontal part's bend distance (params.mount horizontal): a standing part's rows are R1 to R4.");
                return null;
            }
        }

        IReadOnlyList<Dimension> rows = Rows(reader.Package, mine);
        if (Enumerable.Range(rows.Count + 1, 4 - rows.Count).FirstOrDefault(n => reader.OptionalDim(mine + n.ToString(CultureInfo.InvariantCulture)) is not null) is int gap and > 0)
        {
            reader.Issues.Error(reader.DimPath(mine + gap.ToString(CultureInfo.InvariantCulture)), $"Rows are numbered from 1 without gaps: {mine}{gap} needs {mine}{rows.Count + 1}.");
            return null;
        }

        for (int i = 0; i < rows.Count; i++)
        {
            if (!(rows[i].Min > 0))
            {
                reader.Issues.Error(reader.DimPath(mine + (i + 1).ToString(CultureInfo.InvariantCulture)), lying
                    ? "A bend distance must be greater than zero."
                    : "A row's hole line must lie in front of the tab's back (over zero).");
                return null;
            }
        }

        double own = j1.Nominal + (c.Nominal / 2);
        return lying
            ? [.. (rows.Count > 0 ? rows.Select(r => r.Nominal) : [HorizontalBend]).Select(bend => Math.Round(-(d.Nominal / 2) - bend, 6))]
            : [.. (rows.Count > 0 ? rows.Select(r => r.Nominal) : [own]).Select(line => Math.Round((a.Nominal / 2) - line, 6))];
    }

    /// <summary>Each place's row (0-based), from params.placeRows or the default, or null after an error.</summary>
    private static int[]? PlaceRows(PackageReader reader, int places, int rows)
    {
        IReadOnlyList<int> given = reader.IntList("placeRows");
        if (given.Count == 0)
        {
            return [.. Enumerable.Range(0, places).Select(p => rows == 2 ? p % 2 : 0)];
        }

        if (given.Count != places || given.Any(r => r < 1 || r > rows))
        {
            reader.Issues.Error(reader.ParamPath("placeRows"), $"placeRows gives each of the {places} lead places its row, 1 to {rows}, omitted places included.");
            return null;
        }

        return [.. given.Select(r => r - 1)];
    }

    /// <summary>A lying part's reach over the board: the body and the leads out to their holes.</summary>
    private static Rect2 HorizontalReach(IReadOnlyList<PointTerminal> points, Dimension d, Dimension e, Dimension b)
    {
        double left = Math.Min(-d.Nominal / 2, points.Min(p => p.Centre.X) - (b.Nominal / 2)), half = Math.Max(e.Nominal / 2, points.Max(p => Math.Abs(p.Centre.Y)) + (b.Nominal / 2));
        return new Rect2(new Vec2(Math.Round(left, 6), -half), new Vec2(Math.Round(d.Nominal / 2, 6), half));
    }
}

/// <summary>
/// Dual in-line packages (PDIP, JEDEC MS-001 and MS-011): a moulded body with two rows of leads
/// that leave its sides and bend straight down through the board. In IPC zero orientation the rows
/// run down Y, pin 1 at the top of the left row, numbered down the left and up the right.
/// </summary>
public sealed class DipFamily : PackageFamily
{
    /// <summary>The most lead places on a side.</summary>
    public const int MaxPerSide = 64;

    /// <inheritdoc/>
    public override string Id => "dip";

    /// <inheritdoc/>
    public override string Title => "DIP / PDIP (dual in-line, through-hole)";

    /// <inheritdoc/>
    public override string Description =>
        "Dual in-line through-hole packages. Draw it with the rows vertical, pin 1 at the top of the left row, numbered down the left and up the right; " +
        "an empty place (omit) keeps its number, so a DIP-8 without pin 6 has pins 1 to 5, 7 and 8, as the drawings number them. " +
        "The footprint is the manufacturer's when landPatterns.manufacturer gives padWidth and drill; otherwise the profile's through-hole rule sizes " +
        "each hole from the lead's tail (b × c) and the pad from the hole (not IPC-7351, which covers surface mount only).";

    /// <inheritdoc/>
    public override string? ManufacturerOnly => "IPC-7351 covers surface-mount land patterns only; the footprint is the manufacturer's hole pattern, or else the profile's through-hole rule";

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along the rows (Y)"),
        new("E1", "Body width across the rows (X)"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff: from the seating plane to the body's underside (default 0.51 for the 3D body)", Required: false),
        new("A2", "Body thickness"),
        new("e", "Lead pitch along a row"),
        new("eA", "Row spacing at the board, lead centre to lead centre through the holes (7.62 or 15.24 with the leads straight)"),
        // Toshiba's wide lead form (11-5B202S): the leads leave the body 7.62 apart and are formed
        // out to 10.16 at the board (request 20261219-2030 item 2; STEP e6cd573).
        new("eF", "Row spacing at the body, where the leads are formed out to a wider eA at the board (Toshiba 11-5B202S: eF 7.62, eA 10.16), for the 3D body; the holes stay at eA (default eA: straight leads)", Required: false),
        new("b", "Lead width below the shoulder, through the board"),
        new("b1", "Shoulder width, from the body down to the seating plane (b2 on some drawings)"),
        new("b3", "The end leads' shoulder width (pins 1, N, N+1 and 2N), where it differs from b1: TI NFG0016E's narrower end leads; for the 3D body (default b1)", Required: false),
        new("c", "Lead thickness (default JEDEC MS-001's 0.20-0.36, 0.25 nominal, with a warning, where the drawing gives none: Winbond PDIP-8 DA)", Required: false),
        new("L", "Lead length below the seating plane"),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("pinsPerSide", ParameterType.Integer, "Lead places on each side, including empty places", Required: true),
        new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right); the other pins keep their place numbers"),
        new("kind", ParameterType.String, "The package name for the 3D model (default PDIP)"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), a = reader.Positive("A"), a2 = reader.Positive("A2");
        Dimension pitch = reader.Positive("e"), ea = reader.Positive("eA"), b = reader.Positive("b"), b1 = reader.Positive("b1"), c = DipLeadThickness(reader), l = reader.Positive("L");
        Dimension? a1 = reader.OptionalDim("A1"), formed = reader.OptionalDim("eF");
        LeadedReading.Positive(reader, ("A1", a1), ("eF", formed));
        int perSide = reader.Int("pinsPerSide", -1);
        if (perSide is < 1 or > MaxPerSide)
        {
            reader.Issues.Error(reader.ParamPath("pinsPerSide"), $"pinsPerSide must be between 1 and {MaxPerSide}.");
            perSide = -1;
        }

        if (reader.Failed || perSide < 0 || QuadReading.Omitted(reader, 2 * perSide) is not { } omit)
        {
            return null;
        }

        if (omit.Distinct().Count() >= 2 * perSide)
        {
            reader.Issues.Error(reader.ParamPath("omit"), "At least one lead must remain.");
            return null;
        }

        (string Name, bool Bad, string Message)[] checks =
        [
            ("eA", formed is null && ea.Nominal <= e1.Nominal, "The rows (eA) must be wider apart than the body (E1): the leads leave its sides."),
            ("eF", formed is { } f && f.Nominal <= e1.Nominal, "The rows at the body (eF) must be wider apart than the body (E1): the leads leave its sides."),
            ("eF", formed is { } g && g.Nominal >= ea.Nominal - 1e-9, "The leads are formed out from eF at the body to eA at the board: eF must be under eA (leave eF out for straight leads)."),
            ("b1", b1.Nominal < b.Nominal, "The shoulder (b1) must be at least as wide as the lead below it (b)."),
            ("b1", b1.Nominal >= pitch.Nominal, "The shoulders are as wide as the pitch: check b1 and e."),
            ("e", (perSide - 1) * pitch.Nominal + b1.Nominal > d.Max + 1e-9, "The leads reach beyond the body's length: check e, pinsPerSide and D."),
            ("A2", (a1?.Nominal ?? 0) + a2.Nominal > a.Max + 1e-9, "The body (A1 + A2) is taller than the seated height (A)."),
        ];

        foreach ((string name, bool bad, string message) in checks.Where(x => x.Bad))
        {
            reader.Issues.Error(reader.DimPath(name), message);
        }

        if (reader.Failed)
        {
            return null;
        }

        // The tails stand at ±eA/2, pin 1 at the top of the left row; each filled place keeps its number.
        var points = new List<PointTerminal>();
        IReadOnlyList<LeadPlace> places = LeadLayout.Dual(perSide, pitch.Nominal);
        for (int i = 0; i < places.Count; i++)
        {
            if (omit.Contains(i + 1))
            {
                continue;
            }

            double x = (places[i].Side == PackageSide.Left ? -1 : 1) * ea.Nominal / 2;
            points.Add(new PointTerminal((i + 1).ToString(CultureInfo.InvariantCulture), new Vec2(Math.Round(x, 6), places[i].Offset)));
        }

        return new PackageGeometry(Id, e1, d, a.Max, [])
        {
            Points = points,
            Standoff = a1?.Nominal ?? 0,
            HoleLead = new LeadSection(b, c),
        };
    }

    /// <summary>
    /// JEDEC MS-001's lead thickness C, 0.008-0.014 in (0.20-0.36 mm), 0.010 nominal, as drawings
    /// that comply with it give it (Renesas E8.3, MS-001-BA; ADI N-8): taken with a warning where
    /// a drawing omits it (Winbond PDIP-8 "DA"; request 20261221-2359 item 1). It sizes the holes.
    /// </summary>
    public static readonly Dimension Ms001LeadThickness = new(0.20, 0.254, 0.36);

    private static Dimension DipLeadThickness(PackageReader reader)
    {
        if (reader.OptionalDim("c") is not null)
        {
            return reader.Positive("c");
        }

        reader.Issues.Warning(reader.DimPath("c"), "No lead thickness c: JEDEC MS-001's 0.20-0.36 (0.25 nominal) is taken, and it sizes the holes. Check it against the drawing.");
        return Ms001LeadThickness;
    }
}
