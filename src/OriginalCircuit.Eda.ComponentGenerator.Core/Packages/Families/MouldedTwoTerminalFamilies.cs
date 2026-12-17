using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Helpers for two-terminal families.</summary>
internal static class TwoTerminal
{
    /// <summary>The two rows of a two-terminal part: pin 1 on the left, pin 2 on the right.</summary>
    public static IReadOnlyList<LeadRow> Rows(LeadType type, Dimension tip, Dimension terminal, Dimension width) =>
    [
        new LeadRow(PackageSide.Left, type, tip, terminal, width, [new Lead("1", 0)]),
        new LeadRow(PackageSide.Right, type, tip, terminal, width, [new Lead("2", 0)]),
    ];

    /// <summary>
    /// The optional G dimension: the space between the terminations when the drawing states it.
    /// It replaces the L − 2 × T tolerance stack in the IPC calculation where larger (see
    /// <see cref="LeadRow.InnerGap"/>); a value with no tolerance (REF, TYP) is taken as exact.
    /// <paramref name="failed"/> is set when G is out of range.
    /// </summary>
    public static Dimension? StatedGap(PackageReader reader, Dimension l, Dimension t, string terminal, out bool failed)
    {
        failed = false;
        Dimension? gap = reader.OptionalDim("G");
        if (gap is { } g && (g.Min <= 0 || g.Max >= l.Min))
        {
            reader.Issues.Error(reader.DimPath("G"), "The space between the terminations G must be greater than zero and shorter than the length L.");
            failed = true;
            return null;
        }

        if (gap is { } stated && stated.Min < l.Min - (2 * t.Max) - 1e-9)
        {
            reader.Issues.Info(reader.DimPath("G"), FormattableString.Invariant($"G min {stated.Min} is no more than L min − 2 × {terminal} max ({Math.Round(l.Min - (2 * t.Max), 3)}): the lands are calculated from L and {terminal} as usual."));
        }

        return gap;
    }

    /// <summary>The G dimension's spec for a family whose terminal length is <paramref name="terminal"/>.</summary>
    public static DimensionSpec GapSpec(string terminal) =>
        new("G", $"The space between the two terminations under the body, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × {terminal} tolerance stack in the IPC calculation where larger", Required: false);
}

/// <summary>Which moulded diode body a <see cref="MouldedDiodeFamily"/> describes.</summary>
public enum MouldedDiodeKind
{
    /// <summary>SOD-123/323/523 and similar: gull-wing or flat leads.</summary>
    Sod,

    /// <summary>DO-214 (SMA, SMB, SMC) and similar: J-bend leads folded under the body.</summary>
    Do214,
}

/// <summary>
/// Moulded two-terminal diode packages. IPC zero orientation: the terminals along X, pin 1 (the
/// cathode) on the left. Dimensions follow the dual-row convention: E1 and E across the leads (X),
/// D the body width (Y).
/// </summary>
public sealed class MouldedDiodeFamily : PackageFamily
{
    private static readonly string[] s_forms = ["gull-wing", "flat"];

    /// <summary>Creates the family.</summary>
    public MouldedDiodeFamily(MouldedDiodeKind kind) => Kind = kind;

    /// <summary>The kind of package.</summary>
    public MouldedDiodeKind Kind { get; }

    /// <inheritdoc/>
    public override string Id => Kind == MouldedDiodeKind.Sod ? "sod" : "do-214";

    /// <inheritdoc/>
    public override string Title => Kind == MouldedDiodeKind.Sod ? "SOD-123 / SOD-323 / SOD-523" : "DO-214 (SMA / SMB / SMC)";

    /// <inheritdoc/>
    public override string Description => Kind == MouldedDiodeKind.Sod
        ? "Moulded diode with a lead at each end, gull-wing (SOD-123) or flat (SOD-123F, SOD-323F). Draw it with the leads at the left and right, pin 1 (cathode) on the left."
        : "Moulded diode with J-bend leads folded under the body (SMA, SMB, SMC). Draw it with the leads at the left and right, pin 1 (cathode) on the left. L is the lead's contact length under the body, from its outer end.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("E1", "Body length between its ends (X)"),
        new("D", "Body width (Y)"),
        new("E", "Overall length from lead end to lead end (X)"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff", Required: false),
        new("b", "Lead width"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Lead contact length on the board, from its outer end"),
        new("G", "The space between the two leads' contacts under the body, when the drawing states it (REF or TYP taken as exact): it replaces the E − 2 × L tolerance stack in the IPC calculation where larger", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind == MouldedDiodeKind.Sod
        ?
        [
            new("form", ParameterType.String, "Lead form: gull-wing (default) or flat", Allowed: s_forms),
            new("kind", ParameterType.String, "The package name for the 3D model (\"SOD-123\")"),
            s_polarised,
        ]
        : [new("kind", ParameterType.String, "The package name for the 3D model (\"SMA\")"), s_polarised];

    private static readonly ParameterSpec s_polarised = new("polarised", ParameterType.Boolean,
        "Whether the part has a cathode: default true. false for a bidirectional TVS or other unpolarised part: the footprints then carry no polarity mark, and the body no band unless package.body.pin1Band asks for one (a bidirectional part printed with a band)");

    /// <inheritdoc/>
    public override string DesignatorPrefix => "D";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension e1 = reader.Positive("E1"), d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension b = reader.Positive("b"), l = reader.Positive("L");
        foreach (string name in new[] { "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (e.Max < e1.Min)
        {
            reader.Issues.Error(reader.DimPath("E"), "The overall length E must not be less than the body length E1.");
            return null;
        }

        if (l.Max * 2 >= e.Min)
        {
            reader.Issues.Error(reader.DimPath("L"), "The two contacts (2 × L) must be shorter than the overall length E.");
            return null;
        }

        // IPC-7351 (2005): gull-wing leads use Table 3-2; flat leads lying on the board Table 3-12
        // (flat lug); leads folded under the body Table 3-11 (inward flat ribbon L).
        LeadType type = Kind == MouldedDiodeKind.Do214 ? LeadType.InwardL
            : reader.String("form", "gull-wing") == "flat" ? LeadType.FlatLug : LeadType.GullWing;
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(type == LeadType.GullWing ? 0.05 : 0);
        Dimension? gap = TwoTerminal.StatedGap(reader, e, l, "L", out bool badGap);
        if (badGap)
        {
            return null;
        }

        IReadOnlyList<LeadRow> rows = TwoTerminal.Rows(type, e.Scale(0.5), l, b);
        if (gap is not null)
        {
            rows = [.. rows.Select(r => r with { InnerGap = gap })];
        }

        // Flat leads lying almost wholly under a micro body (SOD-923's 0.19 leads, or a stand-out
        // taken as L where the drawing gives no contact length): Table 3-12's heel goals would run
        // the lands in to the 0.2 mm floor, far inside the leads' own gap (onsemi NSR0340P2T5G: pads
        // 0.48 apart). Where they would, the heels stop at the leads' smallest gap instead; a
        // SOD-123F, whose lands stay well apart, keeps its heels (request 20261214-2000).
        if (type == LeadType.FlatLug)
        {
            rows = [.. rows.Select(r => r with { HeelStop = HeelStop.WhenClosed })];
        }

        return new PackageGeometry(Id, e1, d, a.Max, rows) { Standoff = a1.Nominal, Polarised = reader.Bool("polarised", fallback: true) };
    }
}

/// <summary>
/// Moulded-body capacitors (tantalum, polymer, niobium; EIA 3216 to 7343 cases). IPC zero
/// orientation: the terminations along X, pin 1 (the anode, +) on the left. Dimensions follow the
/// KEMET drawings.
/// </summary>
public sealed class MouldedCapacitorFamily : PackageFamily
{
    private static readonly string[] s_dielectrics = ["tantalum", "polymer", "niobium"];
    private static readonly string[] s_terminations = ["wraparound", "bottom-only", "plated-cap", "l-shape"];
    private static readonly string[] s_chips = ["plated-cap", "plain"];

    /// <inheritdoc/>
    public override string Id => "moulded-capacitor";

    /// <inheritdoc/>
    public override bool IsPolarisedCapacitor(PackageDefinition package) => true;

    /// <inheritdoc/>
    public override string Title => "Moulded capacitor (tantalum / polymer)";

    /// <inheritdoc/>
    public override string Description =>
        "Moulded-body capacitor with terminations folded under each end. Draw it with the terminations at the left and right, pin 1 (anode, +) on the left. " +
        "L, W, H the body, F the termination width, S its contact length under the body from the end.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Overall length over the terminations (X)"),
        new("W", "Body width (Y)"),
        new("H", "Height (maximum)"),
        new("F", "Termination width"),
        new("S", "Termination contact length under the body, from the end"),
        new("c", "Termination thickness, for the 3D body (default 0.10; undertab plates are often thinner; plated caps 0.05; a stack's frame 0.15)", Required: false),
        new("B", "terminations l-shape: the width (Y) of the notch at the outer edge of each plate under the body, for the 3D body; give D too", Required: false),
        new("D", "terminations l-shape: the notch's depth inward from the end, for the 3D body; give B too", Required: false),
        new("G", "The space between the two terminations under the body, when the drawing states it (AVX's \"S min\"): it replaces the L − 2 × S tolerance stack in the IPC calculation", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("dielectric", ParameterType.String, "Sets the 3D body's colours: tantalum (default), polymer or niobium", Allowed: s_dielectrics),
        new("caseCode", ParameterType.String, "The EIA case code (\"3528-21\")"),
        new("terminations", ParameterType.String, "wraparound (default): terminations run down the ends and fold under the body (IPC-7351 Table 3-11). bottom-only: undertab plates under the body only, flush with its ends (KYOCERA AVX TCT, KEMET T597, Vishay MicroTan; Table 3-8). " +
            "plated-cap: a leadframeless square-edged block with plated caps S long over each end, as an MLCC's (Vishay T54/T59 EE). l-shape: a leadframeless block with an L-shaped plate F wide up each end face and S under it (Vishay EL, M1). " +
            "Both leadframeless forms keep the Table 3-11 lands", Allowed: s_terminations),
        new("rows", ParameterType.Integer, "A stack of chips held in an end frame at each end (Vishay T54 M2, E2…6E): how many chips high (default 1). The frame is F wide, folded S under the bottom and over the top"),
        new("columns", ParameterType.Integer, "A stack: how many chips across W (default 1)"),
        new("chips", ParameterType.String, "A stack's chips: plated-cap (default; EE chips with their own plated caps) or plain (M1 chips, their plates under the frame)", Allowed: s_chips),
    ];

    /// <inheritdoc/>
    /// <summary>
    /// A centre terminal under the body (Panasonic SP-Cap GX-L's second cathode) is given as an
    /// exposed pad: its land is the pad at nominal size, kept clear of the end lands.
    /// </summary>
    public override bool TakesExposedPads => true;

    public override string DesignatorPrefix => "C";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && package.Params.TryGetValue("caseCode", out System.Text.Json.JsonElement c) && c.ValueKind == System.Text.Json.JsonValueKind.String
            ? $"CAPMP {c.GetString()}"
            : null;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), h = reader.Positive("H"), f = reader.Positive("F"), s = reader.Positive("S");
        foreach (string name in new[] { "L", "F", "S" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (s.Max * 2 >= l.Min)
        {
            reader.Issues.Error(reader.DimPath("S"), "The two contacts (2 × S) must be shorter than the length L.");
            return null;
        }

        if (f.Max > w.Max)
        {
            reader.Issues.Error(reader.DimPath("F"), "The termination width F must not exceed the body width W.");
            return null;
        }

        Dimension? gap = reader.OptionalDim("G");
        if (gap is { } g && (g.Min <= 0 || g.Max >= l.Min))
        {
            reader.Issues.Error(reader.DimPath("G"), "The space between the terminations G must be greater than zero and shorter than the length L.");
            return null;
        }

        if (gap is { } stated && stated.Min < l.Min - (2 * s.Max) - 1e-9)
        {
            reader.Issues.Info(reader.DimPath("G"), FormattableString.Invariant($"G min {stated.Min} is no more than L min − 2 × S max ({Math.Round(l.Min - (2 * s.Max), 3)}): the lands are calculated from L and S as usual."));
        }

        // IPC-7351 (2005) Table 3-11 for wraparound terminations (inward flat ribbon L); Table 3-8 for
        // undertab plates, which leave no fillet up the ends.
        // The leadframeless forms (plated caps, L-shaped plates) and stacks keep Table 3-11's lands: the
        // metal still runs up the end face (request 20261216-2310).
        string terminations = reader.String("terminations", "wraparound") ?? "wraparound";
        LeadType type = terminations == "bottom-only" ? LeadType.BottomOnly : LeadType.InwardL;
        if (reader.OptionalDim("c") is { } plate && plate.Max >= h.Max / 2)
        {
            reader.Issues.Error(reader.DimPath("c"), "The termination thickness c must be under half the height H.");
            return null;
        }

        if (!ReadLeadframeless(reader, terminations, s, f, w))
        {
            return null;
        }

        IReadOnlyList<LeadRow> rows = TwoTerminal.Rows(type, l.Scale(0.5), s, f);
        if (gap is not null)
        {
            rows = [.. rows.Select(r => r with { InnerGap = gap })];
        }

        IReadOnlyList<ExposedPad> centre = QuadReading.ExposedPads(reader, rows, l.Nominal, w.Nominal);
        if (reader.Package.ExposedPads is { Count: > 0 } list && list is not [{ Y: 0 }])
        {
            reader.Issues.Info($"{reader.Path}.exposedPads", "The 3D model shows a centre terminal only for one exposed pad on the X axis (y 0): it shows none.");
        }

        if (centre.Count > 0 && (terminations is "plated-cap" or "l-shape" || Stacked(reader.Package)))
        {
            reader.Issues.Error($"{reader.Path}.exposedPads", "A leadframeless part or a stack has no centre terminal: give the exposed pad only with wraparound or bottom-only terminations.");
            return null;
        }

        return new PackageGeometry(Id, l, w, h.Max, rows) { Standoff = 0, ExposedPads = centre };
    }

    /// <summary>Whether the part is a stack of chips in an end frame: params.rows or params.columns is given.</summary>
    public static bool Stacked(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Params is not null && (package.Params.ContainsKey("rows") || package.Params.ContainsKey("columns"));
    }

    /// <summary>
    /// Checks the leadframeless and stack inputs (request 20261216-2310): the notch (B, D) only on
    /// L-shaped plates and inside them, the stack's counts at least 1, and its chip form only on a
    /// stack, which takes its own end frames rather than another termination form. False on an error.
    /// </summary>
    private static bool ReadLeadframeless(PackageReader reader, string terminations, Dimension s, Dimension f, Dimension w)
    {
        bool ok = true;
        Dimension? notchWidth = reader.OptionalDim("B"), notchDepth = reader.OptionalDim("D");
        if (notchWidth is not null || notchDepth is not null)
        {
            if (terminations != "l-shape")
            {
                reader.Issues.Error(reader.DimPath(notchWidth is not null ? "B" : "D"), "The notch (B, D) is in the L-shaped plates: give it with terminations l-shape.");
                ok = false;
            }
            else if (notchWidth is null || notchDepth is null)
            {
                reader.Issues.Error(reader.DimPath(notchWidth is null ? "B" : "D"), "Give the notch's width B and depth D together.");
                ok = false;
            }
            else if (notchWidth.Value.Nominal <= 0 || notchWidth.Value.Nominal >= f.Nominal || notchDepth.Value.Nominal <= 0 || notchDepth.Value.Nominal >= s.Nominal)
            {
                reader.Issues.Error(reader.DimPath("B"), "The notch must lie inside the plate under the body: B over 0 and under F, D over 0 and under S.");
                ok = false;
            }
        }

        if (terminations is "plated-cap" or "l-shape" && reader.OptionalDim("c") is { } t && t.Nominal >= s.Nominal)
        {
            reader.Issues.Error(reader.DimPath("c"), "A leadframeless termination's thickness c must be under its length S.");
            ok = false;
        }

        if (terminations == "plated-cap" && Math.Abs(f.Nominal - w.Nominal) > 1e-9)
        {
            reader.Issues.Info(reader.DimPath("F"), "Plated caps run the full width: the 3D body draws them W wide; F sizes only the lands.");
        }

        bool stacked = Stacked(reader.Package);
        foreach (string name in new[] { "rows", "columns" })
        {
            if (reader.Int(name, 1) < 1)
            {
                reader.Issues.Error(reader.ParamPath(name), $"A stack has at least one chip in {name}.");
                ok = false;
            }
        }

        if (reader.String("chips") is not null && !stacked)
        {
            reader.Issues.Error(reader.ParamPath("chips"), "chips sets a stack's chip form: give rows or columns with it.");
            ok = false;
        }

        if (stacked && terminations != "wraparound")
        {
            reader.Issues.Error(reader.ParamPath("terminations"), "A stack's end frames are its terminations: leave terminations out (or wraparound) with rows or columns.");
            ok = false;
        }

        return ok;
    }
}

/// <summary>
/// MELF and MiniMELF cylindrical parts (resistors and diodes): a cylinder with a metal cap at each
/// end. IPC zero orientation: along X, pin 1 on the left (the cathode, for a diode).
/// </summary>
public sealed class MelfFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "melf";

    /// <inheritdoc/>
    public override string Title => "MELF / MiniMELF";

    /// <inheritdoc/>
    public override string Description =>
        "Cylindrical part with an end cap at each end. Draw it lying along X, pin 1 on the left. Set polarised for diodes (pin 1 = cathode).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Overall length (X)"),
        new("D", "Diameter"),
        new("T", "End cap length"),
        new("B", "Cathode band width, by pin 1's cap (polarised; for the 3D body; default 0.15 L)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("polarised", ParameterType.Boolean, "Whether pin 1 is marked (diodes); default false"),
        new("material", ParameterType.String, "The body, for the 3D model: glass (translucent amber with a black band; the default when polarised) or plastic (opaque; the default otherwise)", Allowed: ["glass", "plastic"]),
    ];

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), d = reader.Positive("D"), t = reader.Positive("T");
        foreach (string name in new[] { "L", "D", "T" })
        {
            reader.WantTolerance(name);
        }

        bool polarised = reader.Bool("polarised");
        Dimension? band = reader.OptionalDim("B");
        LeadedReading.Positive(reader, ("B", band));
        reader.String("material");
        if (reader.Failed)
        {
            return null;
        }

        if (t.Max * 2 >= l.Min)
        {
            reader.Issues.Error(reader.DimPath("T"), "The end caps (2 × T) must be shorter than the length L.");
            return null;
        }

        // The band (B, request 20261214-1600) stays in the cathode half, clear of pin 1's cap.
        if (band is { } bw)
        {
            if (!polarised)
            {
                reader.Issues.Warning(reader.DimPath("B"), "B is the cathode band's width, drawn only on a polarised part: it is ignored.");
            }
            else if (bw.Nominal >= (l.Nominal / 2) - t.Nominal)
            {
                reader.Issues.Error(reader.DimPath("B"), "The cathode band (B) must be narrower than half the length less an end cap (L / 2 − T).");
                return null;
            }
        }

        // IPC-7351 (2005) Table 3-7: cylindrical end cap terminations; the land width uses the diameter.
        return new PackageGeometry(Id, l, d, d.Max, TwoTerminal.Rows(LeadType.Melf, l.Scale(0.5), t, d)) { Polarised = polarised, Standoff = 0 };
    }
}
