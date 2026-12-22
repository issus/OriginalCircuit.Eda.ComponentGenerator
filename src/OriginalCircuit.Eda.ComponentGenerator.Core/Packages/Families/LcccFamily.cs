using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Leadless ceramic chip carriers (LCCC; TI FK, JEDEC MS-004; request 20261221-2000 item 1):
/// castellated terminals on all four sides, each a plated half-round up the ceramic's side and a pad
/// L in from the edge on the underside. IPC zero orientation as a chip carrier (IPC-7351 §16,
/// "Leadless Chip Carriers: Pin 1 on Top Center"): pin 1 at the centre of the top side, numbered
/// counter-clockwise. Lands use IPC-7351 Table 3-9 (castellated terminations), the terminals'
/// outer ends at the body's edge.
/// </summary>
public sealed class LcccFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "lccc";

    /// <inheritdoc/>
    public override string Title => "LCCC (leadless ceramic chip carrier)";

    /// <inheritdoc/>
    public override string Description =>
        "Castellated terminals on four sides of a ceramic body, the pads L in from its edge on the underside. Draw it with pin 1 at the centre of the top side, numbered counter-clockwise (TI FK: 3 2 1 20 19 along the top). " +
        "D and E are the body, along Y and X; nd and ne the terminals on the left and right, and on the top and bottom, sides (ne odd).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along Y (the left and right sides)"),
        new("E", "Body width along X (the top and bottom sides)"),
        new("A", "Seated height, to the lid's top (maximum)"),
        new("A1", "How far the pads stand proud of the ceramic's underside, for the 3D model (default 0.03)", Required: false),
        new("e", "Terminal pitch"),
        new("b", "Pad width along its side"),
        new("L", "Pad length in from the body's edge on the underside"),
        new("d", "The castellations' diameter, for the 3D model (default 0.7 × b)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        QuadReading.Nd, QuadReading.Ne,
        new("omit", ParameterType.IntegerList, "Empty terminal places, numbered as if every place were filled (1 at the centre of the top side, counter-clockwise)"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "U";

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension? a1 = reader.OptionalDim("A1"), castellation = reader.OptionalDim("d");
        foreach (string name in new[] { "D", "E", "b", "L" })
        {
            reader.WantTolerance(name);
        }

        int nd = QuadReading.Count(reader, "nd", 1, 256), ne = QuadReading.Count(reader, "ne", 1, 256);
        if (nd < 0 || ne < 0 || QuadReading.Omitted(reader, 2 * (nd + ne)) is not { } omit || reader.Failed)
        {
            return null;
        }

        if (ne % 2 == 0)
        {
            reader.Issues.Error(reader.ParamPath("ne"), "Pin 1 of an LCCC is at the centre of the top side, so ne must be odd.");
            return null;
        }

        if (2 * l.Max >= Math.Min(d.Min, e.Min))
        {
            reader.Issues.Error(reader.DimPath("L"), "The pads (L from each edge) meet across the body.");
            return null;
        }

        if (b.Nominal >= pitch.Nominal || castellation is { } c && (c.Min <= 0 || c.Nominal > pitch.Nominal))
        {
            reader.Issues.Error(reader.DimPath(b.Nominal >= pitch.Nominal ? "b" : "d"), "The terminals are as wide as their pitch: check b, d and e.");
            return null;
        }

        if (a1 is { } stand && (stand.Min < 0 || stand.Nominal >= a.Nominal))
        {
            reader.Issues.Error(reader.DimPath("A1"), "The pads' stand-off (A1) must be at least zero and below the height (A).");
            return null;
        }

        // As a PLCC: the quad order starts at the top's centre to put pin 1 there, counter-clockwise.
        IReadOnlyList<LeadPlace> quad = LeadLayout.Quad(nd, ne, pitch.Nominal);
        int start = (2 * nd) + ne + ((ne - 1) / 2);
        LeadPlace[] places = [.. quad.Skip(start), .. quad.Take(start)];
        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet());
        var leadRows = rows.OrderBy(r => r.Key).Select(r => r.Key is PackageSide.Left or PackageSide.Right
            ? new LeadRow(r.Key, LeadType.Castellated, e.Scale(0.5), l, b, r.Value)
            : new LeadRow(r.Key, LeadType.Castellated, d.Scale(0.5), l, b, r.Value)).ToList();
        return new PackageGeometry(Id, e, d, a.Max, leadRows);
    }
}
