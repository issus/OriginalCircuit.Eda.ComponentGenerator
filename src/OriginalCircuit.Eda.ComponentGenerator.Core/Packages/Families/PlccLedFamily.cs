using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// PLCC and mid-power LEDs (2016, 2835, 3014, 3030, 5630 and their kind): a moulded housing with a
/// reflector cup in its top, on two lead-frame pads set flush into its underside, usually of
/// different sizes (the cathode the larger). Built as the STEP library's PlccLed template builds
/// them (request 20261214-0230).
/// </summary>
/// <remarks>
/// <para>
/// IPC zero orientation: the pads along X, pin 1 on the left. The pads solder on the underside
/// only, so the lands follow IPC-7351's bottom-only rule (Table 3-8), each pad from its own length
/// T, width b and the toleranced span L1 over both.
/// </para>
/// <para>
/// IPC-7351 works a two-terminal part's lands from S, the gap between its terminals, as if they were
/// alike (Smin = Lmin − 2·Tmax). Where the two pads differ in length the gap is off centre (on a
/// 2835 the large cathode pad runs past the body centre), so each end's lands are worked from the
/// centre of that gap, where the symmetric equations see the real gap L1 − T1 − T2 at both ends,
/// and the toes still land at the ends of L1. A departure from the plain calculation, which assumes
/// a symmetric part; the report notes it.
/// </para>
/// </remarks>
public sealed class PlccLedFamily : PackageFamily
{
    private static readonly string[] s_cavities = ["rounded", "round", "chamfered"];
    private static readonly string[] s_fills = ["phosphor", "clear", "diffused", "none"];
    private static readonly string[] s_housings = ["white", "black"];
    private static readonly string[] s_marks = ["cut", "dot", "none"];

    /// <inheritdoc/>
    public override string Id => "plcc-led";

    /// <inheritdoc/>
    public override string Title => "PLCC / mid-power LED";

    /// <inheritdoc/>
    public override string Description =>
        "PLCC and mid-power LEDs (2016, 2835, 3014, 3030 and their kind): a moulded housing with a reflector cup, on two lead-frame pads flush with its underside, often of different sizes. " +
        "Drawn from the top, the pads along X: pin 1 (the cathode, unless anodeFirst) on the left, T1 by b1, pin 2 on the right, T2 by b2. " +
        "The IPC lands use the bottom-only rule, each pad's worked from the gap between them.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Body length (X)"),
        new("W", "Body width (Y)"),
        new("A", "Height from the seating plane to the top of the housing"),
        new("T1", "Pin 1's (left) pad length along X, from its outer end"),
        new("b1", "Pin 1's pad width along Y"),
        new("T2", "Pin 2's (right) pad length along X, from its outer end (default T1)", Required: false),
        new("b2", "Pin 2's pad width along Y (default b1)", Required: false),
        new("L1", "The pads' overall span along X, outer end to outer end, when they stop short of the body's ends (default L)", Required: false),
        new("G", "The gap between the two pads, when the drawing states it (REF or TYP taken as exact): it replaces the L1 − T1 − T2 tolerance stack in the IPC calculation where larger", Required: false),
        new("C", "The reflector cup's opening along X, its diameter when round (for the 3D body; default in proportion to the body)", Required: false),
        new("C1", "The cup's opening along Y (for the 3D body; default in proportion to the body)", Required: false),
        new("R", "The corner radius (rounded cup) or chamfer (chamfered cup) of the cup's opening (for the 3D body)", Required: false),
        new("H1", "The cup's depth from the top (for the 3D body)", Required: false),
        new("c", "The lead frame's thickness under the pads (for the 3D body; default min(0.2, 0.3 A))", Required: false),
        new("M", "The polarity mark's size: the cut corner's leg or the dot's diameter (for the 3D body)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("anodeFirst", ParameterType.Boolean, "Whether pin 1 (on the left) is the anode, as some makers number them; default false (pin 1 the cathode)"),
        new("cavity", ParameterType.String, "The cup's plan shape, for the 3D body: rounded (a rounded rectangle, the default), round or chamfered", Allowed: s_cavities),
        new("fill", ParameterType.String, "What fills the cup, for the 3D body: phosphor (a white LED, the default), clear, diffused or none", Allowed: s_fills),
        new("housing", ParameterType.String, "The housing's colour, for the 3D body: white (the default) or black", Allowed: s_housings),
        new("mark", ParameterType.String, "The polarity mark on the top at the cathode end, for the 3D body: cut (a cut corner, the default), dot or none", Allowed: s_marks),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "D";

    /// <inheritdoc/>
    public override bool TakesEmitters => true;

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <summary>The pads named K and A (A and K with anodeFirst), as a chip LED's are.</summary>
    public override Dictionary<string, string>? DefaultPinout(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return AnodeFirst(package)
            ? new(StringComparer.Ordinal) { ["1"] = "A", ["2"] = "K" }
            : new(StringComparer.Ordinal) { ["1"] = "K", ["2"] = "A" };
    }

    /// <summary>Whether the definition numbers the anode 1 (read after validation).</summary>
    public static bool AnodeFirst(PackageDefinition package) => LeadedReading.Flag(package, "anodeFirst");

    /// <summary>The pads' nominal centres along X, pin 1's and pin 2's, from the body centre.</summary>
    public static (double Pin1, double Pin2) PadCentres(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        (double span, double t1, double t2) = Nominals(package);
        return (Math.Round((-span / 2) + (t1 / 2), 6), Math.Round((span / 2) - (t2 / 2), 6));
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        PackageDefinition p = reader.Package;
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), a = reader.Positive("A");
        Dimension t1 = reader.Positive("T1"), b1 = reader.Positive("b1");
        Dimension t2 = reader.OptionalDim("T2") is not null ? reader.Positive("T2") : t1;
        Dimension b2 = reader.OptionalDim("b2") is not null ? reader.Positive("b2") : b1;
        Dimension span = reader.OptionalDim("L1") is not null ? reader.Positive("L1") : l;
        bool anodeFirst = reader.Bool("anodeFirst");
        foreach (string name in new[] { "cavity", "fill", "housing", "mark" })
        {
            reader.String(name);
        }

        if (p.Emitters is not null && reader.String("fill") == "none")
        {
            reader.Issues.Error($"{reader.Path}.emitters", "A cup with no fill has no lens to colour: give fill clear, diffused or phosphor.");
        }

        LeadedReading.Positive(reader, ("C", reader.OptionalDim("C")), ("C1", reader.OptionalDim("C1")), ("H1", reader.OptionalDim("H1")), ("c", reader.OptionalDim("c")), ("M", reader.OptionalDim("M")));
        if (reader.OptionalDim("R") is { } r && r.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("R"), "R must be at least zero.");
        }

        // The IPC lands rest on these tolerances.
        foreach (string name in new[] { reader.OptionalDim("L1") is null ? "L" : "L1", "T1", "b1", "T2", "b2" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (span.Nominal > l.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("L1"), $"The pads' span L1 ({PackageReader.F(span.Nominal)}) must not be longer than the body (L = {PackageReader.F(l.Nominal)}): the pads are under it.");
        }

        // Only pads that meet at their nominal sizes are impossible: a gap the tolerance stack can close
        // is the IPC calculation's to handle (the lands keep to the nominal gap), or the stated G's.
        if (t1.Nominal + t2.Nominal >= span.Nominal - 1e-9)
        {
            reader.Issues.Error(reader.DimPath(reader.OptionalDim("T2") is null ? "T1" : "T2"), $"The pads (T1 + T2 = {PackageReader.F(t1.Nominal + t2.Nominal)}) must leave a gap within {(reader.OptionalDim("L1") is null ? "L" : "L1")} ({PackageReader.F(span.Nominal)}).");
        }

        foreach ((string name, Dimension b) in new[] { ("b1", b1), ("b2", b2) })
        {
            if (b.Nominal > w.Nominal + 1e-9)
            {
                reader.Issues.Error(reader.DimPath(name), $"The pad width {name} ({PackageReader.F(b.Nominal)}) must not be wider than the body (W = {PackageReader.F(w.Nominal)}).");
            }
        }

        // The drawing's gap between the pads, in place of the L1, T1 and T2 stack where larger.
        Dimension? gap = reader.OptionalDim("G");
        double stack = span.Min - t1.Max - t2.Max;
        if (gap is { } g)
        {
            if (g.Min <= 0 || g.Max >= span.Min)
            {
                reader.Issues.Error(reader.DimPath("G"), "The gap between the pads G must be greater than zero and shorter than the span.");
            }
            else if (g.Min < stack - 1e-9)
            {
                reader.Issues.Info(reader.DimPath("G"), FormattableString.Invariant($"G min {g.Min} is no more than the span min less both pads' max ({Math.Round(stack, 3)}): the lands are calculated from the pads as usual."));
            }
        }

        if (reader.Failed)
        {
            return null;
        }

        // Each end measured from the centre of the gap between the pads (see the remarks): there the
        // left pad's tip is L1/2 + c away and the right's L1/2 − c, and both see S = L1 − T1 − T2.
        double c = Math.Round((t1.Nominal - t2.Nominal) / 2, 6);
        var origin = new Vec2(c, 0);
        LeadRow left = new(PackageSide.Left, LeadType.BottomOnly, span.Scale(0.5).Shift(c), t1, b1, [new Lead("1", 0, b1)]) { Origin = origin, InnerGap = gap };
        LeadRow right = new(PackageSide.Right, LeadType.BottomOnly, span.Scale(0.5).Shift(-c), t2, b2, [new Lead("2", 0, b2)]) { Origin = origin, InnerGap = gap };
        List<string> notes = [];
        if (Math.Abs(c) > 1e-9)
        {
            notes.Add(string.Create(CultureInfo.InvariantCulture,
                $"pads of different lengths: each end's lands are worked from the centre of the gap between the pads (x = {PackageReader.F(c)}), where IPC-7351's symmetric S is the real gap L1 − T1 − T2 = {PackageReader.F(span.Nominal - t1.Nominal - t2.Nominal)} mm nominal"));
        }

        return new PackageGeometry(Id, l, w, a.Max, [left, right])
        {
            PolarityDesignator = anodeFirst ? "2" : null,
            Notes = notes,
        };
    }

    private static (double Span, double T1, double T2) Nominals(PackageDefinition p)
    {
        double Nom(string key, double fallback) => p.Dims.TryGetValue(key, out Dimension d) ? d.Nominal : fallback;
        double t1 = Nom("T1", 0);
        return (Nom("L1", Nom("L", 0)), t1, Nom("T2", t1));
    }
}
