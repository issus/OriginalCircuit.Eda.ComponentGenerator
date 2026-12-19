using OriginalCircuit.Eda.ComponentGenerator.Definitions;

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

    /// <inheritdoc/>
    public override string Id => Kind switch
    {
        DualRowKind.Soic => "soic",
        DualRowKind.Sop => "sop",
        DualRowKind.Sot23 => "sot-23",
        _ => "sot-flat-lead",
    };

    /// <inheritdoc/>
    public override string Title => Kind switch
    {
        DualRowKind.Soic => "SOIC",
        DualRowKind.Sop => "SOP / SSOP / TSSOP / MSOP / TSOP-II",
        DualRowKind.Sot23 => "SOT-23 / SC-70 / SC-88",
        _ => "Flat-lead SOT (SOT-563, SOT-723, SOT-23F)",
    };

    /// <inheritdoc/>
    public override string Description =>
        "Leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. " +
        "pinsPerSide counts lead places on one side, including empty ones; list empty places in omit (numbered as if every place were filled). " +
        "Take D, E1, E, A, e, b and L from the package drawing with their tolerances." +
        (Kind is DualRowKind.Soic or DualRowKind.Sop ? " A thermal pad (PowerPAD, EPAD, HSOIC, HTSSOP) takes D2 and E2, and exposedPadNumber if it is not numbered after the leads." : "");

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions => Kind is DualRowKind.Soic or DualRowKind.Sop ? [.. s_dimensions, .. s_padDimensions] : s_dimensions;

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

    private static readonly DimensionSpec[] s_padDimensions =
    [
        new("D2", "Exposed (thermal) pad length along Y, the rows", Required: false),
        new("E2", "Exposed (thermal) pad width along X, across the rows", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind switch
    {
        DualRowKind.Sop => [PinsPerSide, Omit, Numbering, QuadReading.ExposedPadNumber, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_sopKinds), Draft],
        DualRowKind.Sot23 => [PinsPerSide, Omit, Numbering, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_sotKinds), Draft],
        DualRowKind.SotFlat => [PinsPerSide, Omit, Numbering, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_flatKinds), Draft],
        _ => [PinsPerSide, Omit, Numbering, QuadReading.ExposedPadNumber, Draft],
    };

    private static ParameterSpec PinsPerSide { get; } = new("pinsPerSide", ParameterType.Integer, "Lead places on each side, including empty places", Required: true);

    private static ParameterSpec Omit { get; } = new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right)");

    // Request 20261219-1030: Broadcom ASSR-601J, an SO-16 with 12 leads numbered 1-10, 15 and 16.
    private static ParameterSpec Numbering { get; } = new("numbering", ParameterType.String, "How the leads are numbered with empty places (omit): sequence (the default: 1, 2, 3, … in order, skipping the empty places) or places (each lead keeps its place number, as a dip does: an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16)", Allowed: ["sequence", "places"]);

    private static ParameterSpec Draft { get; } = new("draft", ParameterType.Number, "The moulding's side draft in degrees, for the 3D body (default the template's, 7 to 12 by package; 0 for vertical sides, as Mini-Circuits CD542)");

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

        return new PackageGeometry(Id, e1, d, a.Max, leadRows) { Standoff = a1.Nominal, ExposedPads = pads };
    }
}
