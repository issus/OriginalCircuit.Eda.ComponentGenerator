using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Chip resistor (or capacitor) arrays: terminations along each long side of a substrate.
/// IPC zero orientation: the rows run along Y, pin 1 at the top of the left side, numbered down
/// the left and up the right.
/// </summary>
public sealed class ChipArrayFamily : PackageFamily
{
    private static readonly string[] s_styles = ["convex", "concave", "flat"];

    /// <inheritdoc/>
    public override string Id => "chip-array";

    /// <inheritdoc/>
    public override string Title => "Chip array (resistor / capacitor network)";

    /// <inheritdoc/>
    public override string Description =>
        "Chip array with terminations along both long sides. Draw it with the rows vertical, pin 1 at the top of the left row. " +
        "E is the width across the rows (X), D the length along them (Y), L how far each termination reaches in from the edge on the underside.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Length along the rows (Y)"),
        new("E", "Width across the rows (X)"),
        new("A", "Height (maximum)"),
        new("e", "Termination pitch"),
        new("b", "Termination width"),
        new("L", "Termination length on the underside, in from the edge"),
        new("b1", "Width of the end terminations, the first and last of each row (default b)", Required: false),
        new("L1", "Termination length along the top, for the 3D body (default L)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("pinsPerSide", ParameterType.Integer, "Terminations on each side", Required: true),
        new("style", ParameterType.String, "convex (default: terminations wrap the straight edge), concave (terminations in half-round notches) or flat (a flat terminal type, sized and drawn as convex)", Allowed: s_styles),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "RN";

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        foreach (string name in new[] { "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        int perSide = QuadReading.Count(reader, "pinsPerSide", 1, 32);
        if (perSide < 0 || reader.Failed)
        {
            return null;
        }

        // The terminations may meet at their tolerance limits (YAGEO YC102: W1 0.15 ±0.10 under W2
        // 0.60 ±0.10 meet at 0.50 = 0.50). Where the stated tolerances stack past each other (CTS
        // 741X083: C 0.25 ±0.20 under E 1.00 ±0.20) the longest L is taken as half the narrowest E
        // (request 20261214-1300); only terminations that meet at nominal are refused.
        if (l.Max * 2 > e.Min + 1e-9)
        {
            if (l.Nominal * 2 >= e.Nominal - 1e-9)
            {
                reader.Issues.Error(reader.DimPath("L"), "The terminations (2 × L) must be shorter than the width E.");
                return null;
            }

            double cap = e.Min / 2;
            reader.Issues.Warning(reader.DimPath("L"), FormattableString.Invariant(
                $"2 × L max ({PackageReader.F(2 * l.Max)}) is more than E min ({PackageReader.F(e.Min)}): the tolerances stack past each other, so L max is taken as {PackageReader.F(cap)}."));
            l = new Dimension(Math.Min(l.Min, cap), Math.Min(l.Nominal, cap), cap);
        }

        // The end terminations, the first and last of each row, may be wider than the inner ones
        // (CTS 741X083: A 0.30 inner, D 0.40 end; request 20261214-1300).
        Dimension? end = reader.OptionalDim("b1");
        if (end is Dimension b1)
        {
            if (!(b1.Min > 0))
            {
                reader.Issues.Error(reader.DimPath("b1"), "The end terminations' width must be positive.");
                return null;
            }

            if (perSide > 1 && !((b.Max + b1.Max) / 2 < pitch.Nominal))
            {
                reader.Issues.Error(reader.DimPath("b1"), FormattableString.Invariant(
                    $"The end and inner terminations ({PackageReader.F(b1.Max)} and {PackageReader.F(b.Max)} wide) overlap at the {PackageReader.F(pitch.Nominal)} pitch."));
                return null;
            }
        }

        if (reader.OptionalDim("L1") is Dimension top && !(top.Min > 0 && top.Max * 2 < e.Nominal))
        {
            reader.Issues.Error(reader.DimPath("L1"), "The top terminations (2 × L1) must be positive and shorter than the width E.");
            return null;
        }

        // IPC-7351 (2005) has no chip array table: convex and flat terminations wrap the edge like
        // a chip's (Table 3-5); concave ones form a castellation (Table 3-9).
        LeadType type = reader.String("style", "convex") == "concave" ? LeadType.Castellated : LeadType.Chip;
        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(LeadLayout.Dual(perSide, pitch.Nominal), []);
        if (end is Dimension endWidth)
        {
            foreach (List<Lead> row in rows.Values)
            {
                double first = row.Min(x => x.Offset), last = row.Max(x => x.Offset);
                for (int i = 0; i < row.Count; i++)
                {
                    if (row[i].Offset == first || row[i].Offset == last)
                    {
                        row[i] = row[i] with { Width = endWidth };
                    }
                }
            }
        }

        return new PackageGeometry(Id, e, d, a.Max, rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, type, e.Scale(0.5), l, b, r.Value)).ToList())
        {
            Standoff = 0,
        };
    }
}

/// <summary>
/// Surface-mount aluminium electrolytic capacitors (V-chip): a can on a square seat plate with a
/// flat terminal running out under each side. IPC zero orientation: the terminals along X, pin 1
/// (positive, at the chamfered corners of the plate) on the left. Names follow the Panasonic
/// drawings.
/// </summary>
public sealed class AluminiumElectrolyticFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "aluminium-electrolytic";

    /// <inheritdoc/>
    public override bool IsPolarisedCapacitor(PackageDefinition package) => true;

    /// <inheritdoc/>
    public override string Title => "Aluminium electrolytic capacitor (V-chip)";

    /// <summary>
    /// "CAP ALSMD 6.6MM H5.4MM": the seat plate's side and the nominal height, as the v2 library
    /// names its V-chip footprints, so every series of one can size shares a footprint. An
    /// anti-vibration can ends " AV"; a plate longer than it is wide gives both sides without the
    /// units ("CAP ALSMD 10.3X10.8 H10.4 AV"), so the name and its -L/-N/-M suffix stay within
    /// the 31 characters Altium keeps.
    /// </summary>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.Dims.TryGetValue("A", out Dimension a) || !package.Dims.TryGetValue("H", out Dimension h))
        {
            return null;
        }

        string av = AntiVibration(package) ? " AV" : "";
        return package.Dims.TryGetValue("B", out Dimension b) && Math.Abs(b.Nominal - a.Nominal) > 1e-9
            ? string.Create(System.Globalization.CultureInfo.InvariantCulture, $"CAP ALSMD {a.Nominal:0.0#}X{b.Nominal:0.0#} H{h.Nominal:0.0#}{av}")
            : string.Create(System.Globalization.CultureInfo.InvariantCulture, $"CAP ALSMD {a.Nominal:0.0#}MM H{h.Nominal:0.0#}MM{av}");
    }

    /// <summary>Whether the package asks for the anti-vibration form (params.antiVibration).</summary>
    public static bool AntiVibration(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("antiVibration", out System.Text.Json.JsonElement e) && e.ValueKind == System.Text.Json.JsonValueKind.True;
    }

    /// <inheritdoc/>
    public override string Description =>
        "Can on a square seat plate with a flat terminal out of each side. Draw it with the terminals at the left and right, pin 1 (positive) on the left. " +
        "D the can diameter, H the height, A the plate side, C the length over the terminals, W the terminal width, P the gap between the terminals' inner ends. " +
        "An anti-vibration can (params.antiVibration) stands on a taller holder with four dummy terminals, one each side of each terminal: J their span, Wd and Ld each one's width and length, Sd the gap between the pairs.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Can diameter"),
        new("H", "Overall height"),
        new("A", "Seat plate width across the terminals (Y); its side when square"),
        new("B", "Seat plate length along the terminals (X), when not square (default A). Anti-vibration plates are often longer: KEMET's H", Required: false),
        new("C", "Overall length over the terminals (X)"),
        new("W", "Terminal width"),
        new("P", "Gap between the terminals' inner ends: the IPC calculation takes the gap between the lands (S) from it"),
        new("Wv", "Width of the vent score's arms, for the 3D body (default 0.03 × D, 0.1 to 0.4)", Required: false),
        new("J", "Anti-vibration: the dummy terminals' span, outer edge to outer edge across the pair beside one terminal (Y) (default W + 0.3 + 2 × Wd)", Required: false),
        new("Wd", "Anti-vibration: each dummy terminal's width (Y) (default from J, 0.15 clear of the terminal)", Required: false),
        new("Ld", "Anti-vibration: each dummy terminal's length along the terminals (X) (default 0.07 × B, at least 0.5)", Required: false),
        new("Sd", "Anti-vibration: the gap between the inner ends of the dummies at the two ends (X) (default 0.8 × B less two dummy lengths)", Required: false),
        new("Hh", "Anti-vibration: the holder's corner posts' height above the board, for the 3D body (default 0.4 × H)", Required: false),
    ];

    private static readonly string[] s_vents = ["none", "cross", "y", "k"];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("vent", ParameterType.String, "The safety vent stamped into the can's top, on the 3D body: none (the default), cross, y or k. Give one only where the datasheet or photos show it", Allowed: s_vents),
        new("topMarkInset", ParameterType.Number, "The 3D body's printed negative segment on the can's top: its chord's distance from the can's axis, in mm (default a tenth of the radius); larger draws a narrower mark"),
        new("antiVibration", ParameterType.Boolean, "The anti-vibration form: a taller holder with corner posts and four dummy terminals, soldered but unconnected, landed as pads MP"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "C";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), h = reader.Positive("H"), a = reader.Positive("A");
        Dimension c = reader.Positive("C"), w = reader.Positive("W"), p = reader.Positive("P");
        Dimension? ventWidth = reader.OptionalDim("Wv");
        reader.String("vent");
        if (reader.Number("topMarkInset") is double inset && (!(inset >= 0) || inset >= d.Nominal / 2))
        {
            reader.Issues.Error(reader.ParamPath("topMarkInset"), "topMarkInset is the top mark's chord's distance from the can's axis: from 0 to less than the radius D/2.");
        }
        Dimension? plate = reader.OptionalDim("B"), span = reader.OptionalDim("J");
        bool antiVibration = reader.Bool("antiVibration");
        LeadedReading.Positive(reader, ("B", plate), ("J", span), ("Wd", reader.OptionalDim("Wd")), ("Ld", reader.OptionalDim("Ld")), ("Sd", reader.OptionalDim("Sd")), ("Hh", reader.OptionalDim("Hh")));
        foreach (string name in new[] { "J", "Wd", "Ld", "Sd", "Hh" }.Where(n => !antiVibration && reader.Package.Dims.ContainsKey(n)))
        {
            reader.Issues.Warning(reader.DimPath(name), $"{name} is for the anti-vibration form, which params.antiVibration does not ask for: it is ignored.");
        }

        if (ventWidth is { Min: <= 0 })
        {
            reader.Issues.Error(reader.DimPath("Wv"), "The vent width Wv must be greater than zero.");
        }

        foreach (string name in new[] { "C", "W", "P" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (p.Max >= c.Min)
        {
            reader.Issues.Error(reader.DimPath("P"), "The terminal gap P must be less than the overall length C.");
            return null;
        }

        Dimension terminal = DimensionMath.Difference(c, p).Scale(0.5);

        // IPC-7351 (2005) has no table for V-chip terminals; they lie flat on the board and stand
        // out from under the plate, so Table 3-12 (flat lug) is used. The terminal length is derived
        // from C and P, so the S stack (L and 2 × T) would count C's tolerance twice; P is the gap
        // between the terminals itself, so S is taken from it (Smin = P min, Smax at most P max).
        IReadOnlyList<LeadRow> rows = [.. TwoTerminal.Rows(LeadType.FlatLug, c.Scale(0.5), terminal, w).Select(r => r with { InnerGap = p })];
        IReadOnlyList<LeadRow> mechanical = [];
        if (antiVibration)
        {
            if (Dummies(reader.Package) is not { } dummy)
            {
                return null;
            }

            // The dummy terminals lie flat under the plate at its ends: landed as flat lugs too (the
            // profile's toe and heel), a pair at each end, the pair's two either side of the terminal.
            double halfX = (plate ?? a).Nominal / 2, halfY = a.Nominal / 2;
            Dimension tip = DimensionMath.Sum(dummy.Gap.Scale(0.5), dummy.Length);
            if (dummy.Span.Nominal / 2 - dummy.Width.Nominal <= w.Nominal / 2 + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("J"), FormattableString.Invariant($"The dummy terminals ({dummy.Width.Nominal:0.###} wide, {dummy.Span.Nominal:0.###} across) must clear the terminal (W {w.Nominal:0.###}) either side of it: check J and Wd."));
                return null;
            }

            if (dummy.Span.Nominal / 2 > halfY + 1e-9 || tip.Nominal > halfX + 1e-9 || dummy.Gap.Nominal < 0)
            {
                reader.Issues.Error(reader.DimPath(tip.Nominal > halfX + 1e-9 ? "Ld" : "J"), FormattableString.Invariant($"The dummy terminals ({dummy.Span.Nominal:0.###} across, out to {2 * tip.Nominal:0.###} along) must lie on the plate ({a.Nominal:0.###} x {2 * halfX:0.###}): check J, Ld and Sd."));
                return null;
            }

            double pitch = dummy.Span.Nominal - dummy.Width.Nominal;
            mechanical =
            [
                new LeadRow(PackageSide.Left, LeadType.FlatLug, tip, dummy.Length, dummy.Width, [new Lead("D1", -pitch / 2), new Lead("D2", pitch / 2)]),
                new LeadRow(PackageSide.Right, LeadType.FlatLug, tip, dummy.Length, dummy.Width, [new Lead("D3", -pitch / 2), new Lead("D4", pitch / 2)]),
            ];
        }

        // The seat plate seen from above, its two positive (pin 1, left) corners chamfered as the 3D
        // body has them (OriginalCircuit.Mech.STEP AluminiumElectrolytic: 12 % of A), and the can on it
        // (request 20261213-2100).
        double sx = (plate ?? a).Nominal / 2, sy = a.Nominal / 2, k = PlateChamferRatio * a.Nominal;
        IReadOnlyList<Vec2> outline = [new(-sx + k, -sy), new(sx, -sy), new(sx, sy), new(-sx + k, sy), new(-sx, sy - k), new(-sx, -sy + k)];
        return new PackageGeometry(Id, plate ?? a, a, h.Max, rows) { Standoff = 0, MechanicalRows = mechanical, Outline = outline, CanDiameter = d.Nominal };
    }

    /// <summary>The chamfers on the seat plate's positive corners, as a fraction of its side A: the 3D template's default (OriginalCircuit.Mech.STEP AluminiumElectrolytic.PlateChamfer).</summary>
    public const double PlateChamferRatio = 0.12;

    /// <summary>An anti-vibration can's dummy terminals: each one's width (Y) and length (X), the span across a pair (Y) and the gap between the pairs' inner ends (X).</summary>
    public sealed record DummyTerminals(Dimension Width, Dimension Length, Dimension Span, Dimension Gap);

    /// <summary>
    /// The anti-vibration dummy terminals from the definition, with the 3D template's defaults
    /// (OriginalCircuit.Mech.STEP AluminiumElectrolytic) where a dim is left out, so the lands and
    /// the body agree: width Wd, else from J 0.15 clear of the terminal, else 0.13 × A; span J, else
    /// W + 0.3 + 2 × the width; length Ld, else 0.07 × B (at least 0.5); gap Sd, else 0.8 × B less
    /// two lengths. Null when the form is not asked for or a dim it needs is missing.
    /// </summary>
    public static DummyTerminals? Dummies(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!AntiVibration(package) || !package.Dims.TryGetValue("A", out Dimension a) || !package.Dims.TryGetValue("W", out Dimension w))
        {
            return null;
        }

        double b = package.Dims.TryGetValue("B", out Dimension plate) ? plate.Nominal : a.Nominal;
        bool spanGiven = package.Dims.TryGetValue("J", out Dimension givenSpan);
        Dimension width = package.Dims.TryGetValue("Wd", out Dimension wd) ? wd
            : Dimension.Exact(spanGiven ? (givenSpan.Nominal - w.Nominal - 0.3) / 2 : 0.13 * a.Nominal);
        Dimension span = spanGiven ? givenSpan : Dimension.Exact(w.Nominal + 0.3 + (2 * width.Nominal));
        Dimension length = package.Dims.TryGetValue("Ld", out Dimension ld) ? ld : Dimension.Exact(Math.Max(0.5, 0.07 * b));
        Dimension gap = package.Dims.TryGetValue("Sd", out Dimension sd) ? sd : Dimension.Exact((0.8 * b) - (2 * length.Nominal));
        return new DummyTerminals(width, length, span, gap);
    }
}

/// <summary>
/// SMD wire-wound power inductors: a terminal under each end. IPC zero orientation: the terminals
/// along X, pin 1 on the left.
/// </summary>
public sealed class WoundInductorFamily : PackageFamily
{
    private static readonly string[] s_styles = ["shielded", "unshielded", "semi-shielded"];
    private static readonly string[] s_terminations = ["wraparound", "bottom-only"];

    /// <inheritdoc/>
    public override string Id => "wound-inductor";

    /// <inheritdoc/>
    public override string Title => "Wire-wound power inductor";

    /// <inheritdoc/>
    public override string Description =>
        "Power inductor with a terminal under each end, shielded (ferrite block), unshielded (drum core) or semi-shielded (a drum with round-cornered square flanges and the winding sealed in resin between them, as Bourns SRN). Draw it with the terminals at the left and right. " +
        "L the length over the terminals, W the width, H the height, b the terminal width, T the terminal length under the body from each end.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Length over the terminals (X)"),
        new("W", "Width (Y)"),
        new("H", "Height (maximum)"),
        new("b", "Terminal width"),
        new("T", "Terminal length under the body, from each end"),
        TwoTerminal.GapSpec("T"),
        new("R", "Semi-shielded: the radius about the centre that rounds the flanges' corners, between half the longer side and half the diagonal (Bourns SRN6045: about 3.4 on a 6.0 square), for the 3D body", Required: false),
        new("H1", "Semi-shielded: the bottom flange's height, for the 3D body (default 0.30 H)", Required: false),
        new("H2", "Semi-shielded: the top flange's height, for the 3D body (default 0.22 H)", Required: false),
        new("S", "Semi-shielded: the width of the wire slot in the middle of each terminal side, for the 3D body (default none)", Required: false),
        new("S1", "Semi-shielded: the wire slot's depth, for the 3D body (default the smaller of 0.3 and 0.2 W; needs S)", Required: false),
        new("N", "Semi-shielded: the width along X of a square notch cut out of each flange corner where the wire leaves, for the 3D body (default none)", Required: false),
        new("N1", "Semi-shielded: the corner notch's depth along Y, for the 3D body (default N; needs N)", Required: false),
        new("L2", "Semi-shielded: the top flange's length (X) where smaller than the bottom one's, for the 3D body (default L)", Required: false),
        new("W2", "Semi-shielded: the top flange's width (Y) where smaller than the bottom one's, for the 3D body (default W)", Required: false),
        new("R2", "Semi-shielded: the top flange's corner radius, for the 3D body (default R scaled to the top flange)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("style", ParameterType.String, "shielded (default), unshielded or semi-shielded", Allowed: s_styles),
        new("notchFlanges", ParameterType.String, "Semi-shielded: which flanges the corner notches (N) cut: both (default), bottom or top", Allowed: ["both", "bottom", "top"]),
        new("terminations", ParameterType.String, "How the terminals sit, for the IPC fillets: wraparound (up the end faces, toe fillets as a chip's; the shielded default) or bottom-only (under the body only, IPC-7351 Table 3-8; the unshielded and semi-shielded default)", Allowed: s_terminations),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "L";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), h = reader.Positive("H"), b = reader.Positive("b"), t = reader.Positive("T");
        foreach (string name in new[] { "L", "b", "T" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (t.Max * 2 >= l.Min)
        {
            reader.Issues.Error(reader.DimPath("T"), "The terminals (2 × T) must be shorter than the length L.");
            return null;
        }

        // A shielded part's terminals run up its end faces and take a toe fillet like a chip's
        // (IPC-7351 (2005) Table 3-5); a drum core's lie under its base plate (Table 3-8, bottom only).
        // terminations sets it apart from the style (Bourns SRN; request 20261212-0030).
        if (!SemiShieldedDims(reader, l, w, h))
        {
            return null;
        }

        string terminations = reader.String("terminations") ?? (reader.String("style", "shielded") == "shielded" ? "wraparound" : "bottom-only");
        LeadType type = terminations == "bottom-only" ? LeadType.BottomOnly : LeadType.Chip;
        Dimension? gap = TwoTerminal.StatedGap(reader, l, t, "T", out bool badGap);
        if (badGap)
        {
            return null;
        }

        IReadOnlyList<LeadRow> rows = TwoTerminal.Rows(type, l.Scale(0.5), t, b);

        // Bottom-only terminals under a power inductor: the IPC heel goals would run the lands inward
        // to the 0.2 mm floor, well inside the part's own terminal gap (Bourns SRN3015: 1.0 REF), a
        // bridge risk; they stop at the smallest terminal gap instead (request 20261214-1810).
        if (type == LeadType.BottomOnly)
        {
            rows = [.. rows.Select(r => r with { HeelStop = HeelStop.Always })];
        }
        if (gap is not null)
        {
            rows = [.. rows.Select(r => r with { InnerGap = gap })];
        }

        return new PackageGeometry(Id, l, w, h.Max, rows) { Polarised = false, Standoff = 0 };
    }

    /// <summary>
    /// Checks the semi-shielded body's optional dims (R, H1, H2, S, S1; request 20261212-0030),
    /// which no other style takes.
    /// </summary>
    private static bool SemiShieldedDims(PackageReader reader, Dimension l, Dimension w, Dimension h)
    {
        string[] names = ["R", "H1", "H2", "S", "S1", "N", "N1", "L2", "W2", "R2"];
        reader.String("notchFlanges");
        if (reader.String("style", "shielded") != "semi-shielded")
        {
            foreach (string name in names.Where(n => reader.OptionalDim(n) is not null))
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} shapes the semi-shielded body: give style semi-shielded, or leave it out.");
            }

            return names.All(n => reader.OptionalDim(n) is null);
        }

        bool ok = true;
        foreach (string name in names)
        {
            if (reader.OptionalDim(name) is { } d && !(d.Min > 0))
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero.");
                ok = false;
            }
        }

        double halfLong = Math.Max(l.Nominal, w.Nominal) / 2, halfDiagonal = Math.Sqrt((l.Nominal * l.Nominal) + (w.Nominal * w.Nominal)) / 2;
        if (ok && reader.OptionalDim("R") is { } r && (r.Nominal <= halfLong + 1e-9 || r.Nominal >= halfDiagonal - 1e-9))
        {
            reader.Issues.Error(reader.DimPath("R"), FormattableString.Invariant($"The flanges' corner radius R must lie between half the longer side ({halfLong}) and half the diagonal ({Math.Round(halfDiagonal, 4)}), or it rounds nothing or everything."));
            ok = false;
        }

        double bottom = reader.OptionalDim("H1")?.Nominal ?? 0.30 * h.Max, top = reader.OptionalDim("H2")?.Nominal ?? 0.22 * h.Max;
        if (ok && bottom + top >= h.Max - 1e-9)
        {
            reader.Issues.Error(reader.DimPath(reader.OptionalDim("H1") is null ? "H2" : "H1"), "The two flanges (H1 + H2) must leave room for the waist between them, under H.");
            ok = false;
        }

        if (ok && reader.OptionalDim("S1") is not null && reader.OptionalDim("S") is null)
        {
            reader.Issues.Error(reader.DimPath("S1"), "S1 is the wire slot's depth: give its width S too.");
            ok = false;
        }

        if (ok && reader.OptionalDim("S") is { } s && s.Nominal >= w.Nominal - 1e-9)
        {
            reader.Issues.Error(reader.DimPath("S"), "The wire slot S must be narrower than the body (W).");
            ok = false;
        }

        // Corner notches and a smaller top flange (ABRACON ASPI-0315FS: a 2.6 top on a 3.0 bottom;
        // request 20261214-1800).
        if (ok && reader.OptionalDim("N1") is not null && reader.OptionalDim("N") is null)
        {
            reader.Issues.Error(reader.DimPath("N1"), "N1 is the corner notch's depth: give its width N too.");
            ok = false;
        }

        double topL = reader.OptionalDim("L2")?.Nominal ?? l.Nominal, topW = reader.OptionalDim("W2")?.Nominal ?? w.Nominal;
        foreach ((string name, double size, double bottomSize) in new[] { ("L2", topL, l.Nominal), ("W2", topW, w.Nominal) })
        {
            if (ok && size > bottomSize + 1e-9)
            {
                reader.Issues.Error(reader.DimPath(name), FormattableString.Invariant($"The top flange ({name} {size}) must be no larger than the bottom one ({bottomSize})."));
                ok = false;
            }
        }

        if (ok && reader.OptionalDim("N") is { } notch)
        {
            double notchDepth = reader.OptionalDim("N1")?.Nominal ?? notch.Nominal;
            string flanges = reader.String("notchFlanges") ?? "both";
            double halfL = (flanges == "bottom" ? l.Nominal : topL) / 2, halfW = (flanges == "bottom" ? w.Nominal : topW) / 2;
            if (notch.Nominal >= halfL - 1e-9 || notchDepth >= halfW - 1e-9)
            {
                reader.Issues.Error(reader.DimPath("N"), "A corner notch (N × N1) must stop short of the middle of each flange side.");
                ok = false;
            }
            else if (flanges != "top" && (w.Nominal / 2) - notchDepth < (reader.Package.Dims["b"].Nominal / 2) - 1e-9)
            {
                reader.Issues.Error(reader.DimPath(reader.OptionalDim("N1") is null ? "N" : "N1"), "A corner notch in the bottom flange reaches the terminals (W/2 − N1 < b/2): notch the top flange only (notchFlanges top), or make it shallower.");
                ok = false;
            }
        }

        if (ok && reader.OptionalDim("S1") is { } depth && depth.Nominal >= l.Nominal / 4)
        {
            reader.Issues.Error(reader.DimPath("S1"), "The wire slot's depth S1 must be less than a quarter of L.");
            ok = false;
        }

        return ok;
    }
}

/// <summary>
/// Land grid arrays with perimeter lands (sensor and module packages): lands on the underside a
/// little in from the body's edges, with an optional central pad. IPC zero orientation: pin 1 at
/// the top of the left side, numbered counter-clockwise. Grid LGAs come with the BGA families.
/// </summary>
public sealed class LgaFamily : PackageFamily
{
    /// <inheritdoc/>
    public override bool TakesExposedPads => true;

    /// <inheritdoc/>
    public override string Id => "lga";

    /// <inheritdoc/>
    public override string Title => "LGA (perimeter lands)";

    /// <inheritdoc/>
    public override string Description =>
        "Lands on the underside along the edges, stopping short of them. Draw it with pin 1 at the top of the left side, numbered counter-clockwise; nd lands on each of the left and right sides, ne on the top and bottom (0 for two rows). " +
        "L1 is how far the lands stop short of the edge. At the corners the rows may interleave, the side lands reaching past the end lands' inner ends, as long as they are apart across (the 14-land 2.5 × 3 mm IMUs).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along Y"),
        new("E", "Body width along X"),
        new("A", "Height (maximum)"),
        new("e", "Land pitch"),
        new("b", "Land width"),
        new("L", "Land length"),
        new("L1", "How far the lands stop short of the body edge", Required: false),
        new("D2", "Central pad length along Y", Required: false),
        new("E2", "Central pad width along X", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("nd", ParameterType.Integer, "Lands on each of the left and right sides", Required: true),
        new("ne", ParameterType.Integer, "Lands on each of the top and bottom sides (0 for none)"),
        QuadReading.Omit,
        QuadReading.ExposedPadNumber,
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension inset = reader.OptionalDim("L1") ?? Dimension.Exact(0.1);
        foreach (string name in new[] { "D", "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        int nd = QuadReading.Count(reader, "nd", 1, 256);
        int ne = reader.Int("ne", 0);
        if (ne is < 0 or > 256)
        {
            reader.Issues.Error(reader.ParamPath("ne"), "ne must be between 0 and 256.");
            return null;
        }

        if (nd < 0 || reader.Failed)
        {
            return null;
        }

        // Each row must lie within its edge, and the corner lands of neighbouring rows must not
        // overlap. Two lands are apart when they are clear of each other on either axis: the side
        // rows may stop short of the top and bottom rows in Y, or the rows may interleave at the
        // corners, kept apart in X (the 14-land 2.5 × 3 mm IMUs: ST LGA-14L, DS12140 Rev 3 p.142,
        // whose side lands reach |y| = 0.875 past the top lands' inner ends at 0.675 but start at
        // |x| = 0.925, outside the top row's 0.625).
        double reach = inset.Nominal + l.Nominal;
        double sideSpan = ((nd - 1) * pitch.Nominal / 2) + (b.Nominal / 2);
        double topSpan = ne == 0 ? 0 : ((ne - 1) * pitch.Nominal / 2) + (b.Nominal / 2);
        bool sideInside = sideSpan < (d.Nominal / 2) - inset.Nominal;
        bool topInside = ne == 0 || topSpan < (e.Nominal / 2) - inset.Nominal;
        bool clearInY = sideSpan < (d.Nominal / 2) - reach;
        bool clearInX = topSpan < (e.Nominal / 2) - reach;
        if (!sideInside || !topInside || (ne > 0 && !clearInY && !clearInX))
        {
            reader.Issues.Error(reader.ParamPath(!sideInside || topInside ? "nd" : "ne"), $"{nd} x {ne} lands at {PackageReader.F(pitch.Nominal)} pitch do not fit the body: the corner lands of neighbouring rows overlap, or a row runs past its edge.");
            return null;
        }

        IReadOnlyList<LeadPlace> places = ne > 0 ? LeadLayout.Quad(nd, ne, pitch.Nominal) : LeadLayout.Dual(nd, pitch.Nominal);
        if (QuadReading.Omitted(reader, places.Count) is not { } omit)
        {
            return null;
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet());

        // IPC-7351 (2005) has no LGA table; lands wholly under the body are Table 3-8 (bottom only).
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, LeadType.BottomOnly,
            DimensionMath.Difference((r.Key is PackageSide.Left or PackageSide.Right ? e : d).Scale(0.5), inset), l, b, r.Value)).ToList();
        return new PackageGeometry(Id, e, d, a.Max, leadRows)
        {
            Standoff = 0,
            ExposedPads = QuadReading.ExposedPads(reader, leadRows, e.Nominal, d.Nominal),
        };
    }
}
