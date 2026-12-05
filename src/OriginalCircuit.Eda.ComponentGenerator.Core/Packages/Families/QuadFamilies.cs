using System.Globalization;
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

    /// <summary>The exposed pad, if D2 and E2 are given; an error if only one is.</summary>
    public static IReadOnlyList<ExposedPad> ExposedPads(PackageReader reader, int leadCount, double bodyX, double bodyY)
    {
        Dimension? d2 = reader.OptionalDim("D2"), e2 = reader.OptionalDim("E2");
        if (d2 is null && e2 is null)
        {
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

        string number = reader.String("exposedPadNumber") ?? (leadCount + 1).ToString(CultureInfo.InvariantCulture);
        return [new ExposedPad(number, Vec2.Zero, e2.Value, d2.Value)];
    }
}

/// <summary>
/// Quad flat packs (QFP, LQFP, TQFP): gull-wing leads on all four sides. IPC zero orientation:
/// pin 1 at the top of the left side, numbered counter-clockwise (down the left, along the
/// bottom, up the right, along the top).
/// </summary>
public sealed class QfpFamily : PackageFamily
{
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
        int count = leadRows.Sum(r => r.Leads.Count);
        return new PackageGeometry(Id, e1, d1, a.Max, leadRows)
        {
            Standoff = a1.Nominal,
            ExposedPads = QuadReading.ExposedPads(reader, count, e1.Nominal, d1.Nominal),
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
    private static readonly string[] s_qfnKinds = ["QFN", "VQFN", "WQFN", "UQFN", "TQFN", "MLF"];
    private static readonly string[] s_dfnKinds = ["DFN", "SON", "VSON", "WSON", "USON", "TDFN", "UDFN"];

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
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along Y"),
        new("E", "Body width along X"),
        new("A", "Height (maximum)"),
        new("A1", "Terminal standoff", Required: false),
        new("A3", "Lead frame thickness (for the 3D body)", Required: false),
        new("e", "Terminal pitch"),
        new("b", "Terminal width"),
        new("L", "Terminal length, in from the body edge"),
        new("D2", "Exposed pad length along Y", Required: false),
        new("E2", "Exposed pad width along X", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters => Kind == NoLeadKind.Qfn
        ? [QuadReading.Nd, QuadReading.Ne, QuadReading.Omit, QuadReading.ExposedPadNumber, new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_qfnKinds)]
        : [new("pinsPerSide", ParameterType.Integer, "Terminal places on each side, including empty places", Required: true), QuadReading.Omit, QuadReading.ExposedPadNumber,
           new("kind", ParameterType.String, "The package family name, for the 3D model", Allowed: s_dfnKinds)];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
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

        if (l.Max * 2 >= Math.Min(e.Min, d.Min))
        {
            reader.Issues.Error(reader.DimPath("L"), "The terminals (2 × L) must be shorter than the body.");
            return null;
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet());
        LeadType type = Kind == NoLeadKind.Qfn ? LeadType.FlatNoLead : LeadType.SmallOutlineNoLead;
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, type,
            (r.Key is PackageSide.Left or PackageSide.Right ? e : d).Scale(0.5), l, b, r.Value)).ToList();
        int count = leadRows.Sum(r => r.Leads.Count);
        return new PackageGeometry(Id, e, d, a.Max, leadRows)
        {
            ExposedPads = QuadReading.ExposedPads(reader, count, e.Nominal, d.Nominal),
        };
    }
}
