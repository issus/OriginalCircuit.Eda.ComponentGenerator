using System.Globalization;
using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Shared reading of quad and no-lead lead counts and exposed pads.</summary>
internal static class QuadReading
{
    public static ParameterSpec Nd { get; } = new("nd", ParameterType.Integer, "Leads on each of the left and right sides (JEDEC ND)", Required: true);

    public static ParameterSpec Ne { get; } = new("ne", ParameterType.Integer, "Leads on each of the top and bottom sides (JEDEC NE)", Required: true);

    public static ParameterSpec Omit { get; } = new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the top of the left side, down the left, along the bottom, up the right, along the top)");

    public static ParameterSpec ExposedPadNumber { get; } = new("exposedPadNumber", ParameterType.String, "The exposed pad's pin number (default: one more than the last lead)");

    public static ParameterSpec ExposedPadChamfer { get; } = new("exposedPadChamfer", ParameterType.Number, "A 45\u00B0 chamfer on the D2 \u00D7 E2 exposed pad's pin-1 corner, in mm, for the 3D body (a pad in exposedPads gives its own chamfer); the land stays rectangular");

    /// <summary>Which corner of the D2 × E2 pad exposedPadChamfer cuts.</summary>
    /// <summary>How a pulled-back terminal's IPC lands are sized (request 20261222-0100 item 2).</summary>
    public static ParameterSpec PullBackLands { get; } = new("pullBackLands", ParameterType.String, "With L1, how the IPC lands of the pulled-back terminals are sized: ipc (the default: the no-lead goals from the terminals' outer ends) or pad (each land the terminal at its nominal size at every density level, as Bourns advises for its TBU packages: no larger than the pad). IPC-7351 (2005) gives no goals for pulled-back terminals.", Allowed: ["ipc", "pad"]);

    /// <summary>Whether pullBackLands asks for lands at the terminals' size; an error where there is no pull-back.</summary>
    public static bool PadLands(PackageReader reader, Dimension? pullBack)
    {
        if (reader.String(PullBackLands.Name) != "pad")
        {
            return false;
        }

        if (pullBack is null)
        {
            reader.Issues.Error(reader.ParamPath(PullBackLands.Name), "pullBackLands is for pulled-back terminals: give the pull-back L1 too.");
            return false;
        }

        reader.Issues.Info(reader.ParamPath(PullBackLands.Name), "The IPC lands are the pulled-back terminals at their nominal size, no larger than the pads, at every density level (pullBackLands: pad); the levels differ only in their courtyards.");
        return true;
    }

    public static ParameterSpec ExposedPadChamferCorner { get; } = new("exposedPadChamferCorner", ParameterType.String, "The corner of the D2 \u00D7 E2 pad that exposedPadChamfer cuts, in top view: top-left (pin 1's, the default), top-right, bottom-left or bottom-right, or all four (all: NXP QFN48 98ASA00616D)", Allowed: ["top-left", "top-right", "bottom-left", "bottom-right", "all"]);

    public static ParameterSpec CornerPadSize { get; } = new("cornerPadSize", ParameterType.Number, "Square mechanical pads in the body's four corners (TI RGE0024P A1-A4): each pad's side, in mm. They are soldered and connected to nothing: pads MP in every land pattern, and terminals on the 3D body. Give cornerPadInset with it");

    public static ParameterSpec CornerPadInset { get; } = new("cornerPadInset", ParameterType.Number, "How far each corner pad's centre is in from the body's sides, both ways, in mm (TI RGE0024P: 0.25), with cornerPadSize");

    /// <summary>
    /// The four corner pads that params.cornerPadSize and cornerPadInset give, numbered MP, at the
    /// nominal body size (E along X, D along Y): top left, top right, bottom right, bottom left.
    /// Empty without both. Not checked: <see cref="WithCornerPads"/> checks them.
    /// </summary>
    public static List<ExposedPadDefinition> CornerPads(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        static double? Param(PackageDefinition p, string name) =>
            p.Params is not null && p.Params.TryGetValue(name, out JsonElement v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
        if (Param(package, CornerPadSize.Name) is not double size || Param(package, CornerPadInset.Name) is not double inset
            || package.Dims is null || !package.Dims.TryGetValue("E", out Dimension e) || !package.Dims.TryGetValue("D", out Dimension d))
        {
            return [];
        }

        double x = (e.Nominal / 2) - inset, y = (d.Nominal / 2) - inset;
        return [.. new[] { (-x, y), (x, y), (x, -y), (-x, -y) }.Select(c => new ExposedPadDefinition
        {
            Number = PackageGeometry.MechanicalDesignator, X = c.Item1, Y = c.Item2, Width = Dimension.Exact(size), Height = Dimension.Exact(size),
        })];
    }

    /// <summary>The exposed pads with the corner pads after them, checked; the pads alone, with errors, when the corner pads are wrong.</summary>
    public static IReadOnlyList<ExposedPad> WithCornerPads(PackageReader reader, IReadOnlyList<ExposedPad> pads, double bodyX, double bodyY)
    {
        ArgumentNullException.ThrowIfNull(reader);
        ArgumentNullException.ThrowIfNull(pads);
        bool size = reader.Package.Params?.ContainsKey(CornerPadSize.Name) == true, inset = reader.Package.Params?.ContainsKey(CornerPadInset.Name) == true;
        if (!size && !inset)
        {
            return pads;
        }

        if (!size || !inset)
        {
            reader.Issues.Error(reader.ParamPath(size ? CornerPadInset.Name : CornerPadSize.Name), "Corner pads need both cornerPadSize and cornerPadInset.");
            return pads;
        }

        double side = reader.Number(CornerPadSize.Name) ?? double.NaN, centre = reader.Number(CornerPadInset.Name) ?? double.NaN;
        if (!(side > 0) || side > Math.Min(bodyX, bodyY) / 4)
        {
            reader.Issues.Error(reader.ParamPath(CornerPadSize.Name), FormattableString.Invariant($"The corner pads' side must be over 0 and at most a quarter of the body ({Math.Min(bodyX, bodyY) / 4})."));
            return pads;
        }

        if (!(centre >= side / 2) || centre > Math.Min(bodyX, bodyY) / 4)
        {
            reader.Issues.Error(reader.ParamPath(CornerPadInset.Name), FormattableString.Invariant($"The corner pads' centres must be at least half a pad ({side / 2}) in from the body's sides, so the pads lie within it, and at most a quarter of the body ({Math.Min(bodyX, bodyY) / 4})."));
            return pads;
        }

        return [.. pads, .. CornerPads(reader.Package).Select(c => new ExposedPad(c.Number!, new Vec2(c.X, c.Y), c.Width, c.Height))];
    }

    public static int Count(PackageReader reader, string name, int min, int max)
    {
        int n = reader.Int(name, -1);
        if (n < min || n > max)
        {
            reader.Issues.Error(reader.ParamPath(name), $"{name} must be between {min} and {max}.");
            return -1;
        }

        return n;
    }

    public static IReadOnlyList<int>? Omitted(PackageReader reader, int places)
    {
        IReadOnlyList<int> omit = reader.IntList("omit");
        if (omit.Any(o => o < 1 || o > places))
        {
            reader.Issues.Error(reader.ParamPath("omit"), $"Omitted places must lie between 1 and {places}.");
            return null;
        }

        return omit;
    }

    /// <summary>The most exposed pads a package may list.</summary>
    public const int MaxExposedPads = 64;

    /// <summary>
    /// The exposed pads: the <c>exposedPads</c> list if the package gives one, or the centred pad
    /// D2 × E2 (an error if only one of them is given), numbered after the leads.
    /// </summary>
    public static IReadOnlyList<ExposedPad> ExposedPads(PackageReader reader, IReadOnlyList<LeadRow> rows, double bodyX, double bodyY, (double X, double Y)? reach = null)
    {
        Dimension? d2 = reader.OptionalDim("D2"), e2 = reader.OptionalDim("E2");
        double? chamfer = reader.Package.Params?.ContainsKey(ExposedPadChamfer.Name) == true ? reader.Number(ExposedPadChamfer.Name) : null;
        if (reader.String(ExposedPadChamferCorner.Name) is not null && chamfer is null)
        {
            reader.Issues.Error(reader.ParamPath(ExposedPadChamferCorner.Name), "exposedPadChamferCorner says where exposedPadChamfer cuts: give the chamfer too.");
            return [];
        }

        var leads = rows.SelectMany(r => r.Leads.Select(l => l.Designator)).ToList();
        // After the highest lead number: past the empty places when the leads keep their place numbers.
        int after = Math.Max(leads.Count, leads.Select(n => int.TryParse(n, NumberStyles.None, CultureInfo.InvariantCulture, out int v) ? v : 0).DefaultIfEmpty(0).Max());
        if (reader.Package.ExposedPads is { Count: > 0 } list)
        {
            if (chamfer is not null)
            {
                reader.Issues.Error(reader.ParamPath(ExposedPadChamfer.Name), "exposedPadChamfer chamfers the D2 \u00D7 E2 pad: give each listed pad its own chamfer in exposedPads.");
                return [];
            }

            if (d2 is not null || e2 is not null)
            {
                reader.Issues.Error(reader.DimPath(d2 is not null ? "D2" : "E2"), "Give the exposed pads either as D2 and E2 or as exposedPads, not both.");
                return [];
            }

            if (reader.String("exposedPadNumber") is not null)
            {
                reader.Issues.Error(reader.ParamPath("exposedPadNumber"), "exposedPadNumber numbers the D2 × E2 pad: give each pad's number in exposedPads.");
                return [];
            }

            return Listed(reader, list, leads, after, reach?.X ?? bodyX, reach?.Y ?? bodyY, reach is not null);
        }

        if (d2 is null && e2 is null)
        {
            if (chamfer is not null)
            {
                reader.Issues.Error(reader.ParamPath(ExposedPadChamfer.Name), "exposedPadChamfer needs an exposed pad: give D2 and E2.");
            }

            return [];
        }

        if (d2 is null || e2 is null)
        {
            reader.Issues.Error(reader.DimPath(d2 is null ? "D2" : "E2"), "Give both D2 and E2 for an exposed pad.");
            return [];
        }

        if (e2.Value.Max >= bodyX || d2.Value.Max >= bodyY)
        {
            reader.Issues.Error(reader.DimPath("E2"), "The exposed pad must be smaller than the body.");
            return [];
        }

        if (chamfer is double c && !(c > 0 && c < Math.Min(d2.Value.Nominal, e2.Value.Nominal)))
        {
            reader.Issues.Error(reader.ParamPath(ExposedPadChamfer.Name), "The exposed pad's chamfer must be over 0 and less than its shorter side.");
            return [];
        }

        string number = reader.String("exposedPadNumber") ?? (after + 1).ToString(CultureInfo.InvariantCulture);
        return [new ExposedPad(number, Vec2.Zero, e2.Value, d2.Value) { Chamfer = chamfer ?? 0, ChamferCorner = PadCorner.TopLeft }];
    }

    /// <summary>The pads of an <c>exposedPads</c> list, each checked to lie within the body.</summary>
    private static List<ExposedPad> Listed(PackageReader reader, List<ExposedPadDefinition> list, List<string> leads, int after, double bodyX, double bodyY, bool frame = false)
    {
        var pads = new List<ExposedPad>();
        string root = $"{reader.Path}.exposedPads";
        if (list.Count > MaxExposedPads)
        {
            reader.Issues.Error(root, $"At most {MaxExposedPads} exposed pads are supported.");
            return pads;
        }

        var taken = leads.ToHashSet(StringComparer.Ordinal);
        for (int i = 0; i < list.Count; i++)
        {
            ExposedPadDefinition p = list[i];
            string path = $"{root}[{i}]";
            string number = p.Number ?? (after + 1 + i).ToString(CultureInfo.InvariantCulture);
            bool ok = true;
            foreach ((string name, Dimension size) in new[] { ("width", p.Width), ("height", p.Height) })
            {
                if (!(size.Min > 0) || size.Min > size.Nominal + 1e-9 || size.Nominal > size.Max + 1e-9 || size.Max > 1000)
                {
                    reader.Issues.Error($"{path}.{name}", $"The pad's {name} must be greater than zero, with min ≤ nom ≤ max (got {size}).");
                    ok = false;
                }
            }

            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y) || Math.Abs(p.X) > 1000 || Math.Abs(p.Y) > 1000)
            {
                reader.Issues.Error(path, "The pad's centre (x, y) must be a finite offset from the body centre.");
                ok = false;
            }
            else if (p.Rotation is double turn && (!double.IsFinite(turn) || Math.Abs(turn) > 360))
            {
                reader.Issues.Error($"{path}.rotation", "The rotation must be a finite angle in degrees, between -360 and 360.");
                ok = false;
            }
            else if (ok && (Math.Abs(p.X) + HalfExtent(p, true) > (bodyX / 2) + 1e-9 || Math.Abs(p.Y) + HalfExtent(p, false) > (bodyY / 2) + 1e-9))
            {
                reader.Issues.Error(path, FormattableString.Invariant($"The pad ({p.Width.Max} x {p.Height.Max} at {p.X}, {p.Y}) must lie within the {bodyX} x {bodyY} {(frame ? "lead frame (the lead tips, and as far out of the sides as the leads stand out of the ends)" : "body")}."));
                ok = false;
            }

            // Exposed pads may share a number, one pin in several pieces (TO-277A's heat sink and its
            // tie bar; request 20261214-2110): their lands then need no spacing between them.
            if (string.IsNullOrWhiteSpace(number) || (!taken.Add(number) && number != PackageGeometry.MechanicalDesignator && !pads.Any(x => x.Designator == number)))
            {
                reader.Issues.Error($"{path}.number", $"Pad number '{number}' is empty or already used by a lead (exposed pads may repeat each other's number, as one pin in pieces, and {PackageGeometry.MechanicalDesignator}, a mechanical pad, may repeat).");
                ok = false;
            }

            if (p.Chamfer is double c && (!double.IsFinite(c) || c <= 0 || (ok && c >= Math.Min(p.Width.Min, p.Height.Min) / 2)))
            {
                reader.Issues.Error($"{path}.chamfer", "The chamfer must be greater than zero and less than half the pad's smaller side.");
                ok = false;
            }

            ok &= Corners(reader, path, p.Corners, p.SquareSize().X.Nominal, p.SquareSize().Y.Nominal, p.Chamfer is null ? null : p.ChamferCorner ?? PadCorner.TopLeft);

            // A shaped land is a plain pad's (request 20261222-0000): a turned pad's or one with
            // tabs is already a polygon of its own.
            if (p.Corners?.Any(c => c.Land == true) == true && (p.IsTurned() || p.Tabs is { Count: > 0 }))
            {
                reader.Issues.Error($"{path}.corners", "Corners shape the land (land: true) only of a pad square to the body with no tabs.");
                ok = false;
            }

            if (p.IsTurned() && p.Joins is { Count: > 0 })
            {
                reader.Issues.Error($"{path}.joins", "A turned pad can't join leads: their lands keep clear of it.");
                ok = false;
            }

            var joins = p.Joins ?? [];
            for (int j = 0; j < joins.Count; j++)
            {
                if (!leads.Contains(joins[j], StringComparer.Ordinal))
                {
                    reader.Issues.Error($"{path}.joins[{j}]", $"The package has no lead '{joins[j]}' for the pad to join.");
                    ok = false;
                }
            }

            IReadOnlyList<Rect2> tabs = [];
            if (ok && p.Tabs is { Count: > 0 })
            {
                if (Tabs(reader, path, p, bodyX, bodyY, frame) is { } read)
                {
                    tabs = read;
                }
                else
                {
                    ok = false;
                }
            }

            if (ok)
            {
                (Dimension sizeX, Dimension sizeY) = p.SquareSize();
                pads.Add(new ExposedPad(number, new Vec2(p.X, p.Y), sizeX, sizeY)
                {
                    Tabs = tabs,
                    TerminalTabs = [.. (p.Tabs ?? []).Select((t, i) => t.Terminal == true ? i : -1).Where(i => i >= 0)],
                    Joins = [.. joins.Distinct(StringComparer.Ordinal)],
                    Chamfer = p.Chamfer ?? 0,
                    ChamferCorner = p.ChamferCorner ?? PadCorner.TopLeft,
                    Rotation = p.IsTurned() ? p.Rotation!.Value : 0,
                    LandCorners = [.. (p.Corners ?? []).Where(c => c.Land == true)],
                });
            }
        }

        return pads;
    }

    /// <summary>The most tabs one exposed pad may have.</summary>
    public const int MaxTabs = 16;

    /// <summary>
    /// A listed pad's tabs (tie-bar tabs out to the body edge, the prongs either side of a notch;
    /// 3PEAK QFN3.5X3.5-14-A, request 20261211-0250) at their nominal size, or null when one is
    /// wrong. Each lies within the body and shares an edge with the pad or an earlier tab, so the
    /// pad and its tabs are one piece of copper.
    /// </summary>
    private static List<Rect2>? Tabs(PackageReader reader, string path, ExposedPadDefinition p, double bodyX, double bodyY, bool frame = false)
    {
        List<PadTabDefinition> list = p.Tabs!;
        if (list.Count > MaxTabs)
        {
            reader.Issues.Error($"{path}.tabs", $"At most {MaxTabs} tabs are supported on one pad.");
            return null;
        }

        // A turned pad's tabs stay square to the body (Toshiba DFN5B's stem; request
        // 20261212-0030): one meets the pad where it overlaps the turned outline.
        (Dimension sizeX, Dimension sizeY) = p.SquareSize();
        bool turned = p.IsTurned();
        double turn = (p.Rotation ?? 0) * Math.PI / 180;
        IReadOnlyList<Vec2> outline = [.. Rect2.Centred(Vec2.Zero, p.Width.Nominal, p.Height.Nominal).Corners
            .Select(c => new Vec2(p.X + (c.X * Math.Cos(turn)) - (c.Y * Math.Sin(turn)), p.Y + (c.X * Math.Sin(turn)) + (c.Y * Math.Cos(turn))))];
        var pieces = new List<Rect2>();
        if (!turned)
        {
            pieces.Add(Rect2.Centred(new Vec2(p.X, p.Y), sizeX.Nominal, sizeY.Nominal));
        }

        bool ok = true;
        for (int k = 0; k < list.Count; k++)
        {
            PadTabDefinition t = list[k];
            string at = $"{path}.tabs[{k}]";
            bool good = true;
            foreach ((string name, Dimension size) in new[] { ("width", t.Width), ("height", t.Height) })
            {
                if (!(size.Min > 0) || size.Min > size.Nominal + 1e-9 || size.Nominal > size.Max + 1e-9 || size.Max > 1000)
                {
                    reader.Issues.Error($"{at}.{name}", $"The tab's {name} must be greater than zero, with min ≤ nom ≤ max (got {size}).");
                    good = false;
                }
            }

            if (!double.IsFinite(t.X) || !double.IsFinite(t.Y) || Math.Abs(t.X) > 1000 || Math.Abs(t.Y) > 1000)
            {
                reader.Issues.Error(at, "The tab's centre (x, y) must be a finite offset from the body centre.");
                good = false;
            }
            else if (good && (Math.Abs(t.X) + (t.Width.Max / 2) > (bodyX / 2) + 1e-9 || Math.Abs(t.Y) + (t.Height.Max / 2) > (bodyY / 2) + 1e-9))
            {
                reader.Issues.Error(at, FormattableString.Invariant($"The tab ({t.Width.Max} x {t.Height.Max} at {t.X}, {t.Y}) must lie within the {bodyX} x {bodyY} {(frame ? "lead frame (the lead tips, and as far out of the sides as the leads stand out of the ends)" : "body")}."));
                good = false;
            }

            if (!good)
            {
                ok = false;
                continue;
            }

            Rect2 r = Rect2.Centred(new Vec2(t.X, t.Y), t.Width.Nominal, t.Height.Nominal);
            if (t.Terminal == true && !(Math.Abs(r.Max.X - (bodyX / 2)) < 1e-6 || Math.Abs(r.Min.X + (bodyX / 2)) < 1e-6 || Math.Abs(r.Max.Y - (bodyY / 2)) < 1e-6 || Math.Abs(r.Min.Y + (bodyY / 2)) < 1e-6))
            {
                reader.Issues.Error($"{at}.terminal", FormattableString.Invariant($"A terminal tab must reach the body edge (the {bodyX} x {bodyY} body's, at its nominal size)."));
                ok = false;
                continue;
            }

            if (!pieces.Any(q => Meets(q, r)) && !(turned && Polygon2.Overlaps(outline, r.Corners)))
            {
                reader.Issues.Error(at, turned
                    ? "The tab must overlap the turned pad or share an edge with one of its earlier tabs: they are one piece of copper."
                    : "The tab must share an edge with the pad or one of its earlier tabs: they are one piece of copper.");
                ok = false;
                continue;
            }

            pieces.Add(r);
        }

        return ok ? pieces[(turned ? 0 : 1)..] : null;
    }

    /// <summary>Whether two rectangles overlap or share a length of edge (meeting only at a corner is not enough).</summary>
    private static bool Meets(Rect2 a, Rect2 b)
    {
        double x = Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X), y = Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y);
        return x >= -1e-9 && y >= -1e-9 && Math.Max(x, y) > 1e-9;
    }

    /// <summary>Half the pad's extent along X (or Y) at its largest size, allowing for its turn.</summary>
    private static double HalfExtent(ExposedPadDefinition p, bool alongX)
    {
        double a = (p.Rotation ?? 0) * Math.PI / 180, cos = Math.Abs(Math.Cos(a)), sin = Math.Abs(Math.Sin(a));
        double w = p.Width.Max / 2, h = p.Height.Max / 2;
        return alongX ? (w * cos) + (h * sin) : (w * sin) + (h * cos);
    }

    /// <summary>
    /// Checks a terminal's or pad's shaped corners (body only), against its nominal top-view size
    /// <paramref name="width"/> (X) by <paramref name="height"/> (Y), as the STEP no-lead template draws and
    /// checks them: each corner once; a round corner's radius under half the smaller side, a chamfer
    /// or notch under the smaller side (TI X2SON's 0.18 bevels on 0.2 terminals); and two shaped
    /// corners on one edge together shorter than it. <paramref name="chamfered"/> is the corner a
    /// pad's chamfer already shapes (its size is not known here).
    /// </summary>
    public static bool Corners(PackageReader reader, string path, List<CornerDefinition>? corners, double width, double height, PadCorner? chamfered = null)
    {
        bool ok = true;
        var seen = new HashSet<PadCorner>();
        if (chamfered is PadCorner taken)
        {
            seen.Add(taken);
        }

        for (int i = 0; i < (corners?.Count ?? 0); i++)
        {
            CornerDefinition c = corners![i];
            double limit = c.Shape == CornerShape.Round ? Math.Min(width, height) / 2 : Math.Min(width, height);
            if (!double.IsFinite(c.Size) || c.Size <= 0 || c.Size >= limit - 1e-9)
            {
                reader.Issues.Error($"{path}.corners[{i}].size", c.Shape == CornerShape.Round
                    ? "A round corner's radius must be greater than zero and less than half the smaller side."
                    : "The corner's size must be greater than zero and less than the smaller side.");
                ok = false;
            }

            if (c.SizeY is double legY && (c.Shape != CornerShape.Chamfer || !double.IsFinite(legY) || legY <= 0 || legY >= height - 1e-9 || c.Size >= width - 1e-9))
            {
                reader.Issues.Error($"{path}.corners[{i}].sizeY", c.Shape != CornerShape.Chamfer
                    ? "sizeY is a chamfer's leg along Y: a round corner or a notch has one size."
                    : "A chamfer's legs must be greater than zero and less than the sides they run along: size along X, sizeY along Y.");
                ok = false;
            }

            if (!seen.Add(c.Corner))
            {
                reader.Issues.Error($"{path}.corners[{i}].corner", "That corner is already shaped (by chamfer or an earlier entry).");
                ok = false;
            }
        }

        // Two shaped corners on one edge must leave some of it straight.
        // Edges along X take the chamfers' X legs (size), edges along Y their Y legs (sizeY, else size).
        var sizes = (corners ?? []).GroupBy(c => c.Corner).ToDictionary(g => g.Key, g => g.First().Size);
        var legsY = (corners ?? []).GroupBy(c => c.Corner).ToDictionary(g => g.Key, g => g.First().SizeY ?? g.First().Size);
        foreach ((PadCorner a, PadCorner b, double edge, Dictionary<PadCorner, double> legs) in new[]
        {
            (PadCorner.TopLeft, PadCorner.TopRight, width, sizes), (PadCorner.BottomLeft, PadCorner.BottomRight, width, sizes),
            (PadCorner.TopLeft, PadCorner.BottomLeft, height, legsY), (PadCorner.TopRight, PadCorner.BottomRight, height, legsY),
        })
        {
            if (ok && legs.TryGetValue(a, out double sa) && legs.TryGetValue(b, out double sb) && sa + sb >= edge - 1e-9)
            {
                reader.Issues.Error($"{path}.corners", FormattableString.Invariant($"The shaped corners {a} and {b} ({sa} + {sb}) meet along their {edge} edge: they must leave some of it straight."));
                ok = false;
            }
        }

        return ok;
    }
}

/// <summary>
/// Quad flat packs (QFP, LQFP, TQFP): gull-wing leads on all four sides. IPC zero orientation:
/// pin 1 at the top of the left side, numbered counter-clockwise (down the left, along the
/// bottom, up the right, along the top).
/// </summary>
public sealed class QfpFamily : PackageFamily
{
    /// <inheritdoc/>
    public override bool TakesExposedPads => true;

    private static readonly string[] s_kinds = ["QFP", "LQFP", "TQFP", "MQFP", "VQFP", "HTQFP"];

    /// <inheritdoc/>
    public override string Id => "qfp";

    /// <inheritdoc/>
    public override string Title => "QFP / LQFP / TQFP";

    /// <inheritdoc/>
    public override string Description =>
        "Gull-wing leads on four sides. Draw it with pin 1 at the top of the left side, numbered counter-clockwise. " +
        "D and E are the spans over the leads, D1 and E1 the body. Give D2 and E2 for an exposed pad.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Overall length over the leads, along Y (the left and right rows)"),
        new("D1", "Body length along Y"),
        new("E", "Overall width over the leads, along X (the top and bottom rows)"),
        new("E1", "Body width along X"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff", Required: false),
        new("e", "Lead pitch"),
        new("b", "Lead width"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Foot length (JEDEC L)"),
        new("D2", "Exposed pad length along Y", Required: false),
        new("E2", "Exposed pad width along X", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        QuadReading.Nd, QuadReading.Ne, QuadReading.Omit, QuadReading.ExposedPadNumber,
        new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_kinds),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), d1 = reader.Positive("D1"), e = reader.Positive("E"), e1 = reader.Positive("E1"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0.1);
        foreach (string name in new[] { "D", "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        int nd = QuadReading.Count(reader, "nd", 1, 256), ne = QuadReading.Count(reader, "ne", 1, 256);
        if (nd < 0 || ne < 0 || QuadReading.Omitted(reader, 2 * (nd + ne)) is not { } omit)
        {
            return null;
        }

        if (d.Nominal <= d1.Nominal || e.Nominal <= e1.Nominal)
        {
            reader.Issues.Error(reader.DimPath(d.Nominal <= d1.Nominal ? "D" : "E"), "The span over the leads must exceed the body.");
            return null;
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(LeadLayout.Quad(nd, ne, pitch.Nominal), omit.ToHashSet());
        var leadRows = rows.OrderBy(r => r.Key).Select(r => r.Key is PackageSide.Left or PackageSide.Right
            ? new LeadRow(r.Key, LeadType.GullWing, e.Scale(0.5), l, b, r.Value)
            : new LeadRow(r.Key, LeadType.GullWing, d.Scale(0.5), l, b, r.Value)).ToList();
        return new PackageGeometry(Id, e1, d1, a.Max, leadRows)
        {
            Standoff = a1.Nominal,
            ExposedPads = QuadReading.ExposedPads(reader, leadRows, e1.Nominal, d1.Nominal),
        };
    }
}

/// <summary>Which no-lead package a <see cref="NoLeadFamily"/> describes.</summary>
public enum NoLeadKind
{
    /// <summary>Quad flat no-lead: terminals on four sides.</summary>
    Qfn,

    /// <summary>Dual flat no-lead / small outline no-lead: terminals on the left and right.</summary>
    Dfn,
}

/// <summary>
/// Flat no-lead packages (QFN, DFN, SON): terminals flush with the body's underside at its edges,
/// usually with an exposed pad. IPC zero orientation: pin 1 at the top of the left side,
/// numbered counter-clockwise.
/// </summary>
public sealed class NoLeadFamily : PackageFamily
{
    /// <summary>
    /// The four mechanical corner pads (MP) that a qfn or dfn package's params.cornerPadSize and
    /// cornerPadInset give, for the 3D body; empty without them.
    /// </summary>
    public static IReadOnlyList<ExposedPadDefinition> CornerPads(PackageDefinition package) => QuadReading.CornerPads(package);

    /// <inheritdoc/>
    public override bool TakesExposedPads => true;

    /// <inheritdoc/>
    public override bool TakesPlacedTerminals => true;

    // The vendors' own family names are allowed beside JEDEC's: kind only names the 3D model's
    // family. Two-sided parts sold under a quad name (ADI LFCSP, a 2-row "QFN") are dfns (request
    // 20261215-0200: Infineon TDSON and TSDSON, ST PowerFLAT, Vishay MicroSMP, EPC PQFN).
    private static readonly string[] s_qfnKinds = ["QFN", "VQFN", "WQFN", "UQFN", "TQFN", "XQFN", "VFQFPN", "MLF", "LFCSP", "PQFN", "PowerFLAT", "LCC"];
    private static readonly string[] s_dfnKinds = ["DFN", "SON", "VSON", "WSON", "USON", "TDFN", "UDFN", "WDFN", "XDFN", "VDFN", "WQFN", "TQFN", "XSON", "X2SON", "TDSON", "TSDSON", "QFN", "LFCSP", "PQFN", "PowerFLAT", "MicroSMP"];

    /// <summary>Creates the family.</summary>
    public NoLeadFamily(NoLeadKind kind) => Kind = kind;

    /// <summary>The kind of package.</summary>
    public NoLeadKind Kind { get; }

    /// <inheritdoc/>
    public override string Id => Kind == NoLeadKind.Qfn ? "qfn" : "dfn";

    /// <inheritdoc/>
    public override string Title => Kind == NoLeadKind.Qfn ? "QFN" : "DFN / SON";

    /// <inheritdoc/>
    public override string Description => Kind == NoLeadKind.Qfn
        ? "Terminals on four sides of a no-lead body. Draw it with pin 1 at the top of the left side, numbered counter-clockwise. E is the body along X, D along Y; D2 and E2 the exposed pad."
        : "Terminals on the left and right of a no-lead body. Draw it with the rows vertical, pin 1 at the top of the left row, numbered down the left and up the right. E is the body across the rows (X), D along them (Y); D2 and E2 the exposed pad.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions => Kind == NoLeadKind.Dfn ? s_dfnDimensions : s_dimensions;

    private static readonly DimensionSpec[] s_qfnDimensions =
    [
        new("D", "Body length along Y"),
        new("E", "Body width along X"),
        new("A", "Height (maximum)"),
        new("A1", "Terminal standoff", Required: false),
        new("A3", "Lead frame thickness (for the 3D body)", Required: false),
        new("e", "Terminal pitch"),
        new("b", "Terminal width"),
        new("L", "Terminal length, from its outer end in"),
        new("L1", "Terminal pull-back: how far the terminals' outer ends sit in from the body edge (TQFN, pull-back QFN; default 0)", Required: false),
        new("L3", "How far each terminal's plating climbs the end face it exits by, from the underside, for the 3D body (Comchip CDBU0240's L-shaped terminals; default none). Over A3 and under A. With L1, a strip b3 wide joins the pulled-back terminal to the end face", Required: false),
        new("b3", "The width of the strip a terminal climbs the end face by (L3), centred on the terminal, for the 3D body (Nexperia SOD1608's narrower side pads; default the terminal's width)", Required: false),
        new("D2", "Exposed pad length along Y", Required: false),
        new("E2", "Exposed pad width along X", Required: false),
        new("Ab", "Lidded body: the base's top above the seating plane. The base is the full D × E; a lid drafted by params.lidDraft stands on it up to A, Dl × El at its top (MACOM AQFN). For the 3D body; give Ab, Dl and El together", Required: false),
        new("Dl", "Lidded body: the lid's top length along Y", Required: false),
        new("El", "Lidded body: the lid's top width along X", Required: false),
    ];

    // A dfn's e, b and L (and pinsPerSide) are required unless package.terminals places the terminals one by one.
    private static ParameterSpec Unless(ParameterSpec spec) => spec with { Description = spec.Description + " (required unless package.terminals is given)", Required = false };

    // Either kind's terminals may be placed one by one (package.terminals; a qfn too since request
    // 20261211-0250), so e, b and L are needed only for uniform rows.
    private static readonly DimensionSpec[] s_dimensions =
    [
        .. s_qfnDimensions.Select(d => d.Name is "e" or "b" or "L" ? d with { Description = d.Description + " (required unless package.terminals is given)", Required = false } : d),
    ];

    private static readonly DimensionSpec[] s_dfnDimensions =
    [
        .. s_dimensions,
        new("G", "The gap between the two rows' terminals under the body, when the drawing states it: the IPC lands' inner ends stop at the terminals', this far apart, rather than run in by the tolerances of E and the lengths. For two opposite rows with no exposed pad (TTM C6N50Z4)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind == NoLeadKind.Qfn
        ? [Unless(QuadReading.Nd), Unless(QuadReading.Ne), QuadReading.Omit, QuadReading.ExposedPadNumber, QuadReading.ExposedPadChamfer, QuadReading.ExposedPadChamferCorner, QuadReading.CornerPadSize, QuadReading.CornerPadInset, QuadReading.PullBackLands, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_qfnKinds), s_lidDraft]
        : [new("pinsPerSide", ParameterType.Integer, "Terminal places on each side, including empty places (required unless package.terminals is given)"), QuadReading.Omit, QuadReading.ExposedPadNumber, QuadReading.ExposedPadChamfer, QuadReading.ExposedPadChamferCorner, QuadReading.CornerPadSize, QuadReading.CornerPadInset, QuadReading.PullBackLands,
           new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_dfnKinds), s_polarised, s_lidDraft];

    private static readonly ParameterSpec s_lidDraft = new("lidDraft", ParameterType.Number, "A lidded body's lid side draft, in degrees, from its top outward down to the base (default 10; with Ab, Dl and El)");

    private static readonly ParameterSpec s_polarised = new("polarised", ParameterType.Boolean,
        "Whether pin 1 is marked (default true). false for a two-terminal part with no polarity, such as a bidirectional ESD diode: no pin-1 mark on the silkscreen, no chamfer on the assembly outline, and no dot or band on the body unless package.body asks for one");

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        PackageGeometry? geometry = BuildMarked(reader);
        if (Kind != NoLeadKind.Dfn || reader.Bool("polarised", fallback: true))
        {
            return geometry;
        }

        // An unpolarised two-terminal part (a bidirectional ESD diode; request 20261217-0200) has
        // no pin-1 mark on the silkscreen, the assembly drawing or the body.
        if (geometry is not null && geometry.Rows.Sum(r => r.Leads.Count) + geometry.Points.Count + geometry.ExposedPads.Count(p => !p.Widening) != 2)
        {
            reader.Issues.Error(reader.ParamPath("polarised"), "polarised false is for a two-terminal part: a dfn with more terminals keeps its pin-1 mark.");
            return null;
        }

        return geometry is null ? null : geometry with { Polarised = false };
    }

    /// <summary>How far the stated gap may lie outside what E and the terminals' lengths can leave before it is questioned: a drawing's rounding.</summary>
    private const double GapRounding = 0.05;

    /// <summary>
    /// The two rows with the drawing's gap between them, G (request 20261224-0710; TTM C6N50Z4, whose
    /// 0.43 and 1.02 long terminals are dimensioned 0.58 apart), or null with an error. IPC-7351 takes
    /// the inner ends from E and the lengths with all their tolerances, though Table 3-14's heel goal is
    /// zero: with G the lands' heels stop at the terminals' own inner ends, G apart, centred in the
    /// terminals' nominal gap (the same place, where the drawing's sizes add up).
    /// </summary>
    private static List<LeadRow>? StatedGap(PackageReader reader, List<LeadRow> rows, Dimension? pullBack)
    {
        if (!reader.Package.Dims.ContainsKey("G") || reader.OptionalDim("G") is not Dimension g)
        {
            return rows;
        }

        string path = reader.DimPath("G");
        if (rows.Count != 2 || rows[0].Side.Opposite() != rows[1].Side)
        {
            reader.Issues.Error(path, "G is the gap between two opposite rows of terminals, those of a row all one length: leave it out for this part.");
            return null;
        }

        if (reader.Package.ExposedPads is { Count: > 0 } || reader.Package.Dims.ContainsKey("D2") || reader.Package.Dims.ContainsKey("E2"))
        {
            reader.Issues.Error(path, "G is the gap between two rows of terminals with nothing between them: leave it out for a part with an exposed pad.");
            return null;
        }

        LeadRow a = rows[0], b = rows[1];
        Dimension ta = a.TerminalLength, tb = b.TerminalLength;
        double nominal = a.TipDistance.Nominal + b.TipDistance.Nominal - ta.Nominal - tb.Nominal;
        double least = a.TipDistance.Min + b.TipDistance.Min - ta.Max - tb.Max, most = a.TipDistance.Max + b.TipDistance.Max - ta.Min - tb.Min;
        if (!(g.Min > 0) || g.Nominal >= a.TipDistance.Nominal + b.TipDistance.Nominal)
        {
            reader.Issues.Error(path, "The gap between the terminals G must be greater than zero and shorter than the body.");
            return null;
        }

        if (g.Nominal < least - GapRounding || g.Nominal > most + GapRounding)
        {
            reader.Issues.Warning(path, FormattableString.Invariant($"G {g.Nominal} doesn't fit the other sizes: the body and the terminals' lengths leave {Math.Round(nominal, 3)} between the terminals ({Math.Round(least, 3)} to {Math.Round(most, 3)} with their tolerances). Check the drawing."));
        }

        if (pullBack is not null && reader.String(QuadReading.PullBackLands.Name) == "pad")
        {
            reader.Issues.Info(path, "G changes nothing here: with pullBackLands: pad the lands are the terminals at their nominal size.");
            return rows;
        }

        reader.Issues.Info(path, FormattableString.Invariant($"The IPC lands' inner ends stop at the terminals', {g.Nominal} mm apart as the drawing gives them (G), rather than run in by the tolerances of the body and the terminals' lengths."));

        // Each row's own S is twice its inner end's distance from the centre (negative past it).
        LeadRow Placed(LeadRow row)
        {
            double s = (2 * (row.TipDistance.Nominal - row.TerminalLength.Nominal)) + (g.Nominal - nominal);
            return row with { HeelStop = HeelStop.AtStatedGap, InnerGap = new Dimension(Math.Round(s - (g.Nominal - g.Min), 6), Math.Round(s, 6), Math.Round(s + (g.Max - g.Nominal), 6)) };
        }

        return [Placed(a), Placed(b)];
    }

    private PackageGeometry? BuildMarked(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");

        // The 3D model's family name is read only by the body: checked here against the list, so
        // a placed-terminal part's kind is refused as a uniform one's is.
        reader.String("kind");
        if (!RiseFits(reader, a) || !LidFits(reader, d, e, a))
        {
            return null;
        }

        // An empty list is a part with no edge terminals, every pin an exposed pad (EPC's PQFN bars
        // running edge to edge, their necks as tabs; request 20261215-0100).
        if (reader.Package.Terminals is { } placed)
        {
            return Placed(reader, placed, d, e, a);
        }

        foreach (string name in new[] { "e", "b", "L" }.Where(n => !reader.Package.Dims.ContainsKey(n)))
        {
            reader.Issues.Error(reader.DimPath(name), $"Missing required dimension {name}: {Dimensions.First(s => s.Name == name).Description}.");
        }

        if (Kind == NoLeadKind.Dfn)
        {
            if (reader.Package.Params is null || !reader.Package.Params.ContainsKey("pinsPerSide"))
            {
                reader.Issues.Error(reader.ParamPath("pinsPerSide"), "Missing required parameter pinsPerSide: terminal places on each side (or give package.terminals).");
                return null;
            }
        }

        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        foreach (string name in new[] { "D", "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        IReadOnlyList<LeadPlace> places;
        if (Kind == NoLeadKind.Qfn)
        {
            int nd = QuadReading.Count(reader, "nd", 1, 256), ne = QuadReading.Count(reader, "ne", 1, 256);
            if (nd < 0 || ne < 0)
            {
                return null;
            }

            places = LeadLayout.Quad(nd, ne, pitch.Nominal);
        }
        else
        {
            int perSide = QuadReading.Count(reader, "pinsPerSide", 1, 256);
            if (perSide < 0)
            {
                return null;
            }

            places = LeadLayout.Dual(perSide, pitch.Nominal);
        }

        if (QuadReading.Omitted(reader, places.Count) is not { } omit)
        {
            return null;
        }

        // A dfn's rows run across E only, so its terminals need only clear E: a two-terminal DFN may
        // be longer than it is wide (Comchip CDBU00340: E 1.60-1.80, D 0.80-1.00, L to 0.45; request
        // 20261214-1500). A qfn's run across both.
        double across = Kind == NoLeadKind.Dfn ? e.Min : Math.Min(e.Min, d.Min);
        if (l.Max * 2 >= across)
        {
            reader.Issues.Error(reader.DimPath("L"), "The terminals (2 × L) must be shorter than the body.");
            return null;
        }

        Dimension? pullBack = PullBack(reader, l.Max, across);
        if (reader.Failed)
        {
            return null;
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet());
        LeadType type = Kind == NoLeadKind.Qfn ? LeadType.FlatNoLead : LeadType.SmallOutlineNoLead;
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, type,
            Tip((r.Key is PackageSide.Left or PackageSide.Right ? e : d).Scale(0.5), pullBack), l, b, r.Value)).ToList();
        if (StatedGap(reader, leadRows, pullBack) is not { } spaced)
        {
            return null;
        }

        leadRows = spaced;
        return new PackageGeometry(Id, e, d, a.Max, leadRows)
        {
            ExposedPads = QuadReading.WithCornerPads(reader, QuadReading.ExposedPads(reader, leadRows, e.Nominal, d.Nominal), e.Nominal, d.Nominal),
            LandsAtTerminals = QuadReading.PadLands(reader, pullBack),
        };
    }


    /// <summary>
    /// Checks a lidded body (MACOM AQFN-12; request 20261217-0400): Ab, the full-size base's top,
    /// over the lead frame and under A; Dl × El, the lid's top, standing within the base's edges
    /// once drafted out (params.lidDraft, default 10°) down to it. The three are given together.
    /// </summary>
    private static bool LidFits(PackageReader reader, Dimension d, Dimension e, Dimension a)
    {
        Dimension? top = reader.OptionalDim("Ab"), ld = reader.OptionalDim("Dl"), le = reader.OptionalDim("El");
        bool drafted = reader.Package.Params?.ContainsKey("lidDraft") == true;
        if (top is null && ld is null && le is null)
        {
            if (drafted)
            {
                reader.Issues.Error(reader.ParamPath("lidDraft"), "lidDraft is the lid's draft: give the lidded body's Ab, Dl and El with it.");
                return false;
            }

            return true;
        }

        if (top is not Dimension baseTop || ld is not Dimension lidD || le is not Dimension lidE)
        {
            string missing = top is null ? "Ab" : ld is null ? "Dl" : "El";
            reader.Issues.Error(reader.DimPath(missing), "A lidded body needs the base's top Ab and the lid's top size Dl and El together.");
            return false;
        }

        double draft = reader.Number("lidDraft") ?? 10;
        if (!(draft >= 0) || !(draft < 45))
        {
            reader.Issues.Error(reader.ParamPath("lidDraft"), "lidDraft is the lid's side draft in degrees, from 0 up to (not including) 45.");
            return false;
        }

        double frame = reader.OptionalDim("A3")?.Nominal ?? Math.Min(0.20, 0.4 * a.Nominal);
        // The base may stand flush with the lead frame (Ab = A3: TI RTK; request 20261219-2230 item
        // 2), the terminals' tops showing round the lid.
        if (!(baseTop.Nominal > frame - 1e-9) || !(baseTop.Nominal < a.Nominal - 1e-9))
        {
            reader.Issues.Error(reader.DimPath("Ab"), FormattableString.Invariant($"The base's top (Ab {baseTop.Nominal}) must be at or over the lead frame (A3 {frame}) and under the height (A {a.Nominal})."));
            return false;
        }

        double grow = (a.Nominal - baseTop.Nominal) * Math.Tan(draft * Math.PI / 180);
        foreach ((string name, Dimension lid, Dimension body) in new[] { ("Dl", lidD, d), ("El", lidE, e) })
        {
            if (!(lid.Nominal > 0) || lid.Nominal + (2 * grow) > body.Nominal + 1e-9)
            {
                reader.Issues.Error(reader.DimPath(name), FormattableString.Invariant($"The lid ({name} {lid.Nominal} at the top, {draft}° draft) must stand on the base within its edges: at most {Math.Round(body.Nominal - (2 * grow), 3)}."));
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks L3, the terminals' rise up the end faces (request 20261214-1900): over the lead frame
    /// (A3, the plating under the body) and under the height; and b3, the strip it climbs by, no
    /// wider than the terminals.
    /// </summary>
    private static bool RiseFits(PackageReader reader, Dimension a)
    {
        if (reader.OptionalDim("L3") is not Dimension rise)
        {
            if (reader.OptionalDim("b3") is not null)
            {
                reader.Issues.Error(reader.DimPath("b3"), "b3 is the width of the strip a terminal climbs the end face by: give L3 with it.");
                return false;
            }

            return true;
        }

        double frame = reader.OptionalDim("A3")?.Nominal ?? Math.Min(0.20, 0.4 * a.Nominal);
        if (!(rise.Nominal > frame + 1e-9) || rise.Nominal >= a.Min - 1e-9)
        {
            reader.Issues.Error(reader.DimPath("L3"), FormattableString.Invariant($"The terminals' rise up the end faces (L3 {rise.Nominal}) must be over the lead frame (A3 {frame}) and under the height (A {a.Min})."));
            return false;
        }

        // A narrower strip up the end face (Nexperia SOD1608's side pads; request 20261214-2220),
        // which also joins a pulled-back terminal (L1) to the end face.
        if (reader.OptionalDim("b3") is Dimension strip)
        {
            IEnumerable<double> widths = reader.Package.Terminals is { Count: > 0 } placed
                ? placed.Select(t => t.Width.Min)
                : reader.OptionalDim("b") is Dimension b ? [b.Min] : [];
            double narrowest = widths.DefaultIfEmpty(double.MaxValue).Min();
            if (!(strip.Min > 0) || strip.Nominal > narrowest + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("b3"), FormattableString.Invariant($"The end-face strip b3 ({strip.Nominal}) must be wider than zero and no wider than the narrowest terminal ({narrowest})."));
                return false;
            }
        }


        return true;
    }
    /// <summary>
    /// The terminals' pull-back (L1, as JEDEC MO-220's pull-back variants and TI's TQFN drawings
    /// give it), or null for none: how far their outer ends sit in from the body edge. IPC-7351
    /// (February 2005) has no goals for pulled-back terminals; the no-lead goals (Tables 3-13 and
    /// 3-14) are applied from the terminals' real outer ends, so the toe is measured from there.
    /// </summary>
    private static Dimension? PullBack(PackageReader reader, double longest, double body)
    {
        if (reader.OptionalDim("L1") is not Dimension l1)
        {
            return null;
        }

        if (l1.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("L1"), "The terminal pull-back can't be negative.");
            return null;
        }

        if (2 * (l1.Max + longest) >= body)
        {
            reader.Issues.Error(reader.DimPath("L1"), "The pulled-back terminals (2 × (L1 + L)) must be shorter than the body.");
            return null;
        }

        return Pulled(reader, l1);
    }

    /// <summary>The pull-back for terminals placed one by one: each (its length, the body across it) must stop short of the opposite edge.</summary>
    private static Dimension? PullBack(PackageReader reader, IEnumerable<(double Length, double Across)> terminals)
    {
        if (reader.OptionalDim("L1") is not Dimension l1)
        {
            return null;
        }

        if (l1.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("L1"), "The terminal pull-back can't be negative.");
            return null;
        }

        foreach ((double length, double across) in terminals.Where(t => l1.Max + t.Length >= t.Across - 1e-9).Take(1))
        {
            reader.Issues.Error(reader.DimPath("L1"), FormattableString.Invariant($"A pulled-back terminal (L1 + its length = {l1.Max + length}) reaches the opposite edge of the {across} body."));
            return null;
        }

        return Pulled(reader, l1);
    }

    private static Dimension? Pulled(PackageReader reader, Dimension l1)
    {
        if (l1.Max <= 0)
        {
            return null;
        }

        if (reader.String(QuadReading.PullBackLands.Name) != "pad")
        {
            reader.Issues.Info(reader.DimPath("L1"), FormattableString.Invariant($"The terminals are pulled back {l1.Nominal} mm from the body edge: IPC-7351 (2005) has no goals for pulled-back terminals, so the no-lead goals are applied from the terminals' outer ends."));
        }

        return l1;
    }

    /// <summary>A row's tip: half the body, less the pull-back.</summary>
    private static Dimension Tip(Dimension half, Dimension? pullBack) => pullBack is Dimension p ? DimensionMath.Difference(half, p) : half;

    /// <summary>The most terminals a qfn or dfn may place one by one.</summary>
    public const int MaxPlacedTerminals = 256;

    /// <summary>
    /// A qfn or dfn whose terminals are placed one by one (package.terminals): pin 1 on any side, the
    /// sides at their own pitches (3PEAK QFN3.5X3.5-14-A, pins 1 and 14 on a short top edge at 0.75,
    /// five a side at 0.5; request 20261211-0250). Each runs in from the body
    /// edge of its side, so its tip is at half the body (E across the left and right edges, D across
    /// the top and bottom) with the body's tolerance, as a uniform row's are. Terminals of one side
    /// and length share a row; each keeps its own width. The rows are marked placed, so the IPC lands
    /// keep apart from their neighbours along the side by the gap between the terminals, not a pitch.
    /// </summary>
    private PackageGeometry? Placed(PackageReader reader, List<TerminalDefinition> list, Dimension d, Dimension e, Dimension a)
    {
        string root = $"{reader.Path}.terminals";
        foreach (string name in new[] { "e", "b", "L" }.Where(reader.Package.Dims.ContainsKey))
        {
            reader.Issues.Error(reader.DimPath(name), $"package.terminals places the terminals: leave out {name} (give each terminal's width and length).");
        }

        foreach (string name in new[] { "pinsPerSide", "nd", "ne", "omit" }.Where(n => reader.Package.Params?.ContainsKey(n) == true))
        {
            reader.Issues.Error(reader.ParamPath(name), $"package.terminals places the terminals: leave out {name}.");
        }

        if (list.Count == 0 && reader.Package.ExposedPads is not { Count: > 0 })
        {
            reader.Issues.Error(root, "Give the terminals, or with an empty list the exposed pads that are every pin.");
            return null;
        }

        if (list.Count > MaxPlacedTerminals)
        {
            reader.Issues.Error(root, $"At most {MaxPlacedTerminals} terminals are supported.");
            return null;
        }

        foreach (string name in new[] { "D", "E" })
        {
            reader.WantTolerance(name);
        }

        var numbers = new HashSet<string>(StringComparer.Ordinal);
        var good = new List<(TerminalDefinition T, string Number, PackageSide Side)>();
        var shared = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        for (int i = 0; i < list.Count; i++)
        {
            TerminalDefinition t = list[i];
            string path = $"{root}[{i}]";
            string number = t.Number ?? (i + 1).ToString(CultureInfo.InvariantCulture);
            PackageSide side = t.Side switch
            {
                TerminalSide.Left => PackageSide.Left,
                TerminalSide.Right => PackageSide.Right,
                TerminalSide.Top => PackageSide.Top,
                _ => PackageSide.Bottom,
            };
            bool ok = true;
            foreach ((string name, Dimension size) in new[] { ("width", t.Width), ("length", t.Length) })
            {
                if (!(size.Min > 0) || size.Min > size.Nominal + 1e-9 || size.Nominal > size.Max + 1e-9 || size.Max > 1000)
                {
                    reader.Issues.Error($"{path}.{name}", $"The terminal's {name} must be greater than zero, with min ≤ nom ≤ max (got {size}).");
                    ok = false;
                }

                if (size.GivenMin is null && size.GivenMax is null && !size.Basic)
                {
                    reader.Issues.Warning($"{path}.{name}", $"The terminal's {name} has no tolerance; the IPC calculation treats it as exact. Give min and max from the drawing where it shows them.");
                }
            }

            double along = side is PackageSide.Left or PackageSide.Right ? d.Nominal : e.Nominal;
            double across = side is PackageSide.Left or PackageSide.Right ? e.Nominal : d.Nominal;
            if (!double.IsFinite(t.Offset) || Math.Abs(t.Offset) > 1000)
            {
                reader.Issues.Error($"{path}.offset", "The terminal's offset must be a finite distance from the body centre.");
                ok = false;
            }
            // Judged at nominal sizes (request 20261217-0400 item 11): an end cap the full width of
            // its edge (Sunlord SLFL's 0.80 on a 0.80 body) is the edge, whatever the tolerances.
            else if (ok && Math.Abs(t.Offset) + (t.Width.Nominal / 2) > (along / 2) + 1e-9)
            {
                reader.Issues.Error(path, FormattableString.Invariant($"The terminal ({t.Width.Nominal} wide at {t.Offset}) runs past the end of the {side.ToString().ToLowerInvariant()} edge ({along} long)."));
                ok = false;
            }

            // In top view a left or right terminal is its length along X and its width along Y.
            bool sideways = side is PackageSide.Left or PackageSide.Right;
            ok &= QuadReading.Corners(reader, path, t.Corners, sideways ? t.Length.Nominal : t.Width.Nominal, sideways ? t.Width.Nominal : t.Length.Nominal);
            if (t.Castellation is not null)
            {
                reader.Issues.Error($"{path}.castellation", $"Castellations are for chip LED terminations: a {Id} terminal takes none.");
                ok = false;
            }

            // A strip 0.70 ± 0.10 long on a 0.80 body stops short of the far edge at nominal (#2055).
            if (ok && t.Length.Nominal >= across - 1e-9)
            {
                reader.Issues.Error($"{path}.length", FormattableString.Invariant($"The terminal ({t.Length.Nominal} long) reaches the opposite edge of the {across} body."));
                ok = false;
            }

            if (t.Numbers is { } fused)
            {
                // A fused lead: one terminal for several pins (request 20261214-1120).
                if (t.Number is not null)
                {
                    reader.Issues.Error($"{path}.numbers", "Give number or numbers, not both.");
                    ok = false;
                }
                else if (fused.Count < 2)
                {
                    reader.Issues.Error($"{path}.numbers", "A fused lead has two or more numbers: give one in number otherwise.");
                    ok = false;
                }
                else
                {
                    number = fused[0];
                    foreach (string more in fused.Skip(1))
                    {
                        if (string.IsNullOrWhiteSpace(more) || !numbers.Add(more))
                        {
                            reader.Issues.Error($"{path}.numbers", $"Terminal number '{more}' is empty or already used.");
                            ok = false;
                        }
                    }

                    shared[number] = [.. fused.Skip(1)];
                }
            }

            if (string.IsNullOrWhiteSpace(number) || !numbers.Add(number))
            {
                reader.Issues.Error($"{path}.number", $"Terminal number '{number}' is empty or already used.");
                ok = false;
            }

            if (ok)
            {
                good.Add((t, number, side));
            }
        }

        // Terminals on one edge may not overlap along it.
        foreach (var edge in good.GroupBy(g => g.Side))
        {
            var sorted = edge.OrderBy(g => g.T.Offset).ToList();
            for (int i = 1; i < sorted.Count; i++)
            {
                if (sorted[i].T.Offset - (sorted[i].T.Width.Nominal / 2) < sorted[i - 1].T.Offset + (sorted[i - 1].T.Width.Nominal / 2) - 1e-9)
                {
                    reader.Issues.Error(root, $"Terminals {sorted[i - 1].Number} and {sorted[i].Number} overlap along the {edge.Key.ToString().ToLowerInvariant()} edge.");
                }
            }
        }

        if (reader.Failed)
        {
            return null;
        }

        // Each placed terminal is pulled back from its own edge and checked against the body across
        // it, as its length is above (MCC DFN1006-3, terminals on the short ends; requests
        // 20261214-1020 and 1040).
        Dimension? pullBack = PullBack(reader, good.Select(g => (g.T.Length.Max, (g.Side is PackageSide.Left or PackageSide.Right ? e : d).Min)));
        if (reader.Failed)
        {
            return null;
        }

        var rows = good.GroupBy(g => (g.Side, g.T.Length))
            .Select(g => new LeadRow(g.Key.Side, Kind == NoLeadKind.Qfn ? LeadType.FlatNoLead : LeadType.SmallOutlineNoLead, Tip((g.Key.Side is PackageSide.Left or PackageSide.Right ? e : d).Scale(0.5), pullBack), g.Key.Length,
                g.First().T.Width, [.. g.Select(x => new Lead(x.Number, x.T.Offset, x.T.Width) { LandCorners = [.. (x.T.Corners ?? []).Where(c => c.Land == true)] })]) { Placed = true })
            .ToList();
        if (StatedGap(reader, rows, pullBack) is not { } spaced)
        {
            return null;
        }

        rows = spaced;
        return new PackageGeometry(Id, e, d, a.Max, rows)
        {
            ExposedPads = QuadReading.WithCornerPads(reader, QuadReading.ExposedPads(reader, rows, e.Nominal, d.Nominal), e.Nominal, d.Nominal),
            SharedNumbers = shared,
            LandsAtTerminals = QuadReading.PadLands(reader, pullBack),
        };
    }
}
