using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Which dual-row package a <see cref="DualRowFamily"/> describes.</summary>
public enum DualRowKind
{
    /// <summary>SOIC (JEDEC MS-012/MS-013).</summary>
    Soic,

    /// <summary>SOP, SSOP, TSSOP, MSOP, TSOP type II.</summary>
    Sop,

    /// <summary>SOT-23, SC-70, SC-88 and other small gull-wing transistor outlines.</summary>
    Sot23,

    /// <summary>Flat-lead small outlines lying on the seating plane (SOT-563, SOT-723, SOT-23F, SC-89).</summary>
    SotFlat,

    /// <summary>Ceramic dual flatpacks (CFP; TI W, MIL-STD-1835 GDFP): straight leads, formed for the board.</summary>
    Cfp,
}

/// <summary>
/// Moulded packages with gull-wing or flat leads along the left and right sides. IPC zero
/// orientation: the rows run along Y, pin 1 at the top of the left side, numbered down the left
/// and up the right. Dimensions use the JEDEC letters of the package drawing.
/// </summary>
public sealed class DualRowFamily : PackageFamily
{
    /// <inheritdoc/>
    public override bool TakesExposedPads => Kind is DualRowKind.Soic or DualRowKind.Sop;

    private static readonly string[] s_sopKinds = ["SOP", "SSOP", "TSSOP", "MSOP", "TSOP"];
    private static readonly string[] s_sotKinds = ["SOT-23", "SC-70", "SC-88", "SOT-26", "SOT-363", "TSOT-23"];
    private static readonly string[] s_flatKinds = ["SOT-563", "SOT-666", "SOT-723", "SOT-23F", "SC-89", "SOT-FL"];

    /// <summary>Creates the family for one kind of dual-row package.</summary>
    public DualRowFamily(DualRowKind kind) => Kind = kind;

    /// <summary>The kind of package.</summary>
    public DualRowKind Kind { get; }

    /// <summary>
    /// soic and sop take an unplated slot through the board under the body: an isolated current
    /// sensor's or isolator's creepage slot (LEM GO-SME SOIC8, 7.54 x 1 mm; requests 20261221-1830
    /// item 2, 20261221-2030).
    /// </summary>
    public override bool TakesBoardHole => Kind is DualRowKind.Soic or DualRowKind.Sop;

    /// <inheritdoc/>
    public override string Id => Kind switch
    {
        DualRowKind.Soic => "soic",
        DualRowKind.Sop => "sop",
        DualRowKind.Sot23 => "sot-23",
        DualRowKind.Cfp => "cfp",
        _ => "sot-flat-lead",
    };

    /// <inheritdoc/>
    public override string Title => Kind switch
    {
        DualRowKind.Soic => "SOIC",
        DualRowKind.Sop => "SOP / SSOP / TSSOP / MSOP / TSOP-II",
        DualRowKind.Sot23 => "SOT-23 / SC-70 / SC-88",
        DualRowKind.Cfp => "CFP (ceramic dual flatpack)",
        _ => "Flat-lead SOT (SOT-563, SOT-723, SOT-23F)",
    };

    /// <inheritdoc/>
    public override string Description =>
        "Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. " +
        "pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). " +
        "Take D, E1, E, A, e, b and L from the package drawing with their tolerances." +
        (Kind is DualRowKind.Soic or DualRowKind.Sop ? " A thermal pad (PowerPAD, EPAD, HSOIC, HTSSOP) takes D2 and E2, and exposedPadNumber if it is not numbered after the leads." : "") +
        (Kind == DualRowKind.Cfp ? " A CFP's leads come straight out of its sides and are formed for the board by the user: E and L are the formed gull-wing leads, which the lands are for. params.leads straight draws the 3D body as shipped instead, Es the span over the straight leads' tips and Ae their centre line above the seating plane." : "");

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions => Kind switch
    {
        DualRowKind.Soic or DualRowKind.Sop => [.. s_dimensions, s_bodyThickness, s_shoulder, .. s_padDimensions],
        DualRowKind.SotFlat => s_dimensions,
        DualRowKind.Cfp => [.. s_dimensions, s_cfpDimensions[0], s_cfpDimensions[1]],
        _ => [.. s_dimensions, s_shoulder],
    };

    // Coto's COTOMOS relays: 1.2 mm leads at the shoulder narrowing to a 0.5 mm foot (request
    // 20261219-2100 item 1; STEP e61decb).
    // ST SCLT3-8B (HTSSOP-38): A 1.2 maximum, A2 0.8 to 1.05 (request 20261221-2000 item 6).
    private static readonly DimensionSpec s_bodyThickness = new("A2", "Body thickness, for the 3D body: without A1, the standoff is A - A2 (both maxima; ST HTSSOP-38: A 1.2, A2 0.8 to 1.05)", Required: false);

    private static readonly DimensionSpec s_shoulder = new("b1", "Gull-wing lead width at the shoulder, from the body down the drop, for the 3D body: it narrows to b at the lower bend (Coto CS128: b1 1.2, b 0.5; default b)", Required: false);

    private static readonly DimensionSpec[] s_dimensions =
    [
        new("D", "Body length along the rows"),
        new("E1", "Body width across the rows (without leads)"),
        new("E", "Overall span from lead tip to lead tip"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff from the seating plane to the body's underside", Required: false),
        new("e", "Lead pitch"),
        new("b", "Lead width"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Foot length: from the lead tip to the gauge plane (JEDEC L); for flat leads, the length on the board"),
    ];

    // TI 4040180 (CFP-14 W): leads 6.35 to 9.14 out of each side, their centre line 0.66 to 1.14 up
    // (request 20261221-2000 item 2, STEP 489a33c).
    private static readonly DimensionSpec[] s_cfpDimensions =
    [
        new("Es", "params.leads straight: the span over the straight leads' tips, as shipped, for the 3D body (E1 plus twice the leads' length out of the body)", Required: false),
        new("Ae", "params.leads straight: the straight leads' centre line above the seating plane, for the 3D body (default 40 % up the body)", Required: false),
    ];

    private static readonly DimensionSpec[] s_padDimensions =
    [
        new("D2", "Exposed (thermal) pad length along Y, the rows", Required: false),
        new("E2", "Exposed (thermal) pad width along X, across the rows", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind switch
    {
        DualRowKind.Sop => [PinsPerSide, Omit, Numbering, QuadReading.ExposedPadNumber, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_sopKinds), Draft, DraftBelow, LeadAngle],
        DualRowKind.Sot23 => [PinsPerSide, Omit, Numbering, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_sotKinds), Draft, DraftBelow, LeadAngle],
        DualRowKind.SotFlat => [PinsPerSide, Omit, Numbering, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_flatKinds), Draft, DraftBelow],
        DualRowKind.Cfp => [PinsPerSide, Omit, Numbering, new("leads", ParameterType.String, "The 3D body's leads: formed (the default), gull-wings on the board as E and L give them, or straight, out of the sides in the air as shipped (Es, Ae)", Allowed: ["formed", "straight"])],
        _ => [PinsPerSide, Omit, Numbering, QuadReading.ExposedPadNumber, Draft, DraftBelow, LeadAngle],
    };

    private static ParameterSpec PinsPerSide { get; } = new("pinsPerSide", ParameterType.Integer, "Lead places on each side, including empty places", Required: true);

    private static ParameterSpec Omit { get; } = new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right)");

    // Request 20261219-1030: Broadcom ASSR-601J, an SO-16 with 12 leads numbered 1-10, 15 and 16.
    private static ParameterSpec Numbering { get; } = new("numbering", ParameterType.String, "How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16)", Allowed: ["sequence", "places"]);

    private static ParameterSpec Draft { get; } = new("draft", ParameterType.Number, "The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542). With draftBelow, the draft above the parting line");

    // Coto C338S: 10 degrees above the parting line, 2 below (request 20261219-2100 item 2; STEP 9bc4f3f).
    private static ParameterSpec DraftBelow { get; } = new("draftBelow", ParameterType.Number, "The side draft below the parting line in degrees, for the 3D body, where the drawing gives it apart from the upper draft (Coto C338S: draft 10, draftBelow 2; default draft)");

    // Toshiba LF4 (11-5B204S): the lead runs down at about 45 degrees (request 20261219-2030 item 1;
    // STEP e61decb).
    private static ParameterSpec LeadAngle { get; } = new("leadAngle", ParameterType.Number, "The gull-wing lead's drop to the board in degrees, 20 to 90, for the 3D body (Toshiba LF4: 45; default the template's, about 80). A shallow drop needs room between E1 and E: a span too tight for it is an error");

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(Kind == DualRowKind.SotFlat ? 0 : 0.1);
        foreach (string name in new[] { "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Number("draft") is double draft && !(draft >= 0 && draft < 45))
        {
            reader.Issues.Error(reader.ParamPath("draft"), "draft is the moulding's side draft in degrees, from 0 up to (not including) 45.");
            return null;
        }

        if (reader.Number("draftBelow") is double below && !(below >= 0 && below < 45))
        {
            reader.Issues.Error(reader.ParamPath("draftBelow"), "draftBelow is the side draft below the parting line in degrees, from 0 up to (not including) 45.");
            return null;
        }

        if (reader.Number("leadAngle") is double angle && !(angle >= 20 && angle <= 90))
        {
            reader.Issues.Error(reader.ParamPath("leadAngle"), "leadAngle is the lead's drop to the board in degrees, from 20 to 90.");
            return null;
        }

        if (reader.OptionalDim("b1") is { } shoulder && !(shoulder.Nominal >= b.Max - 1e-9))
        {
            reader.Issues.Error(reader.DimPath("b1"), "The shoulder width b1 must be at least the lead width b (its maximum).");
            return null;
        }

        int perSide = reader.Int("pinsPerSide");
        IReadOnlyList<int> omit = reader.IntList("omit");
        if (perSide < 1)
        {
            reader.Issues.Error(reader.ParamPath("pinsPerSide"), "pinsPerSide must be at least 1.");
            return null;
        }

        if (perSide > 512)
        {
            reader.Issues.Error(reader.ParamPath("pinsPerSide"), "pinsPerSide must be at most 512.");
            return null;
        }

        if (omit.Any(o => o < 1 || o > 2 * perSide))
        {
            reader.Issues.Error(reader.ParamPath("omit"), $"Omitted places must lie between 1 and {2 * perSide}.");
            return null;
        }

        if (e.Nominal <= e1.Nominal)
        {
            reader.Issues.Error(reader.DimPath("E"), $"The lead span E ({e}) must exceed the body width E1 ({e1}).");
            return null;
        }

        if (reader.OptionalDim("A2") is { } a2 && (a2.Min <= 0 || a2.Max + (reader.OptionalDim("A1")?.Min ?? 0) > a.Max + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("A2"), $"The body's thickness A2 ({a2}) must be above zero, and A1 + A2 no more than the seated height A ({a}).");
            return null;
        }

        if (Kind == DualRowKind.Cfp)
        {
            // The straight leads as shipped, for the 3D body (request 20261221-2000 item 2).
            bool straight = reader.String("leads", "formed") == "straight";
            Dimension? es = reader.OptionalDim("Es"), ae = reader.OptionalDim("Ae");
            if (straight && es is null)
            {
                reader.Issues.Error(reader.DimPath("Es"), "Straight leads (params.leads straight) need Es, the span over their tips as shipped.");
                return null;
            }

            if (!straight && (es is not null || ae is not null))
            {
                reader.Issues.Error(reader.DimPath(es is not null ? "Es" : "Ae"), "Es and Ae describe the straight leads as shipped: give them with params.leads straight.");
                return null;
            }

            if (es is { } span && span.Nominal <= e1.Nominal || ae is { } up && (up.Min <= 0 || up.Max >= a.Max))
            {
                reader.Issues.Error(reader.DimPath(es is { } s && s.Nominal <= e1.Nominal ? "Es" : "Ae"), "The straight leads must run out past the body (Es over E1) at a height inside it (Ae between zero and A).");
                return null;
            }
        }

        if ((perSide - 1) * pitch.Nominal + b.Max > d.Max + 1e-9)
        {
            reader.Issues.Warning(reader.DimPath("D"), "The leads reach beyond the body's length: check D, e and pinsPerSide.");
        }

        if (l.Nominal * 2 > e.Nominal - e1.Nominal + 1e-9 && Kind != DualRowKind.SotFlat)
        {
            reader.Issues.Warning(reader.DimPath("L"), "The feet reach under the body: check L against E and E1.");
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(LeadLayout.Dual(perSide, pitch.Nominal), omit.ToHashSet(), reader.String("numbering", "sequence") == "places");
        LeadType type = Kind == DualRowKind.SotFlat ? LeadType.FlatLug : LeadType.GullWing;
        Dimension tip = e.Scale(0.5);
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, type, tip, l, b, r.Value)).ToList();
        IReadOnlyList<ExposedPad> pads = Kind is DualRowKind.Soic or DualRowKind.Sop
            ? QuadReading.ExposedPads(reader, leadRows, e1.Nominal, d.Nominal)
            : [];

        List<IReadOnlyList<Vec2>> holes = reader.Package.BoardHole is BoardHoleDefinition hole && BoardHoleReading.Outline(reader, hole) is { } outline ? [outline] : [];
        return new PackageGeometry(Id, e1, d, a.Max, leadRows) { Standoff = reader.OptionalDim("A1") is null && reader.OptionalDim("A2") is { } body ? Math.Max(0, a.Max - body.Max) : a1.Nominal, ExposedPads = pads, BoardHoles = holes };
    }
}
