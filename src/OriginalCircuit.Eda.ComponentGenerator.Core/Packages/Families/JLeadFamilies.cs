using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Shared reading of J-lead dimensions.</summary>
internal static class JLeadReading
{
    /// <summary>The J lead's terminal length, as IPC-7351 measures it for its land calculation.</summary>
    public static DimensionSpec T { get; } = new("T", "Terminal length: the lead's contact with the board, from its outer face inwards (IPC-7351 T)");

    /// <summary>Checks the terminal length against the span over the leads.</summary>
    public static bool Check(PackageReader reader, Dimension span, Dimension t, string spanName)
    {
        if (2 * t.Max >= span.Min)
        {
            reader.Issues.Error(reader.DimPath("T"), $"The terminals (T) meet across the package: check T against {spanName}.");
            return false;
        }

        return true;
    }
}

/// <summary>
/// Small outline J-lead packages (SOJ): J leads along the left and right sides, curled under the
/// body. IPC zero orientation (IPC-7351 §16, "SOIC J-Lead: Pin 1 on Upper Left"): the rows run
/// along Y, pin 1 at the top of the left side, numbered down the left and up the right. Lands
/// use IPC-7351 Table 3-4 (J leads).
/// </summary>
public sealed class SojFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "soj";

    /// <inheritdoc/>
    public override string Title => "SOJ (J-lead small outline)";

    /// <inheritdoc/>
    public override string Description =>
        "J leads along the left and right sides. Draw it with the rows vertical: pin 1 at the top of the left row, numbered down the left and up the right. " +
        "E is the span over the leads; T is each lead's contact with the board, measured inwards from its outer face.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along the rows"),
        new("E1", "Body width across the rows"),
        new("E", "Overall span over the leads"),
        new("A", "Seated height (maximum)"),
        new("A1", "Standoff from the seating plane to the body's underside", Required: false),
        new("e", "Lead pitch"),
        new("b", "Lead width"),
        JLeadReading.T,
        new("b1", "The lead's width from the body down to its underside (B or b1 on drawings), for the 3D model (default b)", Required: false),
        new("c", "Lead thickness, for the 3D model (default 0.22)", Required: false),
        new("Ae", "params.leads formed-under: the lead's centre line where it leaves the body's side, for the 3D model (ADI 21-0382: 0.926, its top 1.016 less c/2; default 40 % up the body)", Required: false),
        new("R", "params.leads formed-under: the bends' radius on the lead's centre line, for the 3D model (default about c)", Required: false),
        new("Ej", "The spacing of the J curls' inner legs, centre line to centre line, for the 3D model (E on drawings that call the span over the leads E2; default E − c − 1.6)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leads", ParameterType.String, "The lead form: j (J curls under the body, the default) or formed-under (TSOC: out of the side level, down the outside at E and in under the body as a flat foot T long, for a low standoff; ADI/Maxim 21-0382). The lands are the J-lead ones either way", Allowed: ["j", "formed-under"]),
        new("pinsPerSide", ParameterType.Integer, "Lead places on each side, including empty places", Required: true),
        new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the top left, down the left, up the right)"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), t = reader.Positive("T");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0.1);
        foreach (string name in new[] { "E", "b", "T" })
        {
            reader.WantTolerance(name);
        }

        int perSide = QuadReading.Count(reader, "pinsPerSide", 1, 512);
        if (perSide < 0 || QuadReading.Omitted(reader, 2 * perSide) is not { } omit || reader.Failed)
        {
            return null;
        }

        if (e.Nominal <= e1.Nominal)
        {
            reader.Issues.Error(reader.DimPath("E"), $"The span over the leads E ({e}) must exceed the body width E1 ({e1}).");
            return null;
        }

        // Formed-under leads (request 20261222-0230 item 9, STEP e96ef09) have no J curl or shoulder;
        // the exit height and bend radius are theirs alone.
        bool under = reader.String("leads") == "formed-under";
        foreach (string name in under ? new[] { "Ej", "b1" } : ["Ae", "R"])
        {
            if (reader.OptionalDim(name) is not null)
            {
                reader.Issues.Error(reader.DimPath(name), under
                    ? $"{name} sizes a J lead: formed-under leads have no J curl or shoulder."
                    : $"{name} shapes formed-under leads: give params.leads formed-under with it.");
                return null;
            }
        }

        if (reader.OptionalDim("Ej") is { } ej && (ej.Min <= 0 || ej.Max >= e.Min))
        {
            reader.Issues.Error(reader.DimPath("Ej"), $"The J curls' inner legs (Ej) stand inside the span over the leads E ({e}): Ej must be greater than zero and below E.");
            return null;
        }

        if (reader.OptionalDim("b1") is { } b1 && b1.Nominal < b.Nominal)
        {
            reader.Issues.Error(reader.DimPath("b1"), "The shoulder (b1) is at least as wide as the lead below it (b).");
            return null;
        }

        if (!JLeadReading.Check(reader, e, t, "E"))
        {
            return null;
        }

        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(LeadLayout.Dual(perSide, pitch.Nominal), omit.ToHashSet());
        var leadRows = rows.OrderBy(r => r.Key).Select(r => new LeadRow(r.Key, LeadType.JLead, e.Scale(0.5), t, b, r.Value)).ToList();
        return new PackageGeometry(Id, e1, d, a.Max, leadRows) { Standoff = a1.Nominal };
    }
}

/// <summary>
/// Plastic leaded chip carriers (PLCC, square and rectangular): J leads on all four sides. IPC
/// zero orientation (IPC-7351 §16, "Plastic Leaded Chip Carriers: Pin 1 on Top Center"): pin 1 at
/// the centre of the top side, numbered counter-clockwise (along the top to the left, down the
/// left, along the bottom, up the right, back along the top). Lands use IPC-7351 Table 3-4.
/// </summary>
public sealed class PlccFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "plcc";

    /// <inheritdoc/>
    public override string Title => "PLCC (J-lead chip carrier)";

    /// <inheritdoc/>
    public override string Description =>
        "J leads on four sides. Draw it with pin 1 at the centre of the top side, numbered counter-clockwise. " +
        "D and E are the spans over the leads, D1 and E1 the body; T is each lead's contact with the board, measured inwards from its outer face. ne (leads on the top and bottom) must be odd.";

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
        JLeadReading.T,
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        QuadReading.Nd, QuadReading.Ne,
        new("omit", ParameterType.IntegerList, "Empty lead places, numbered as if every place were filled (1 at the centre of the top side, counter-clockwise)"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), d1 = reader.Positive("D1"), e = reader.Positive("E"), e1 = reader.Positive("E1"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), t = reader.Positive("T");
        Dimension a1 = reader.OptionalDim("A1") ?? Dimension.Exact(0.1);
        foreach (string name in new[] { "D", "E", "b", "T" })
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
            reader.Issues.Error(reader.ParamPath("ne"), "Pin 1 of a PLCC is at the centre of the top side, so ne must be odd.");
            return null;
        }

        if (d.Nominal <= d1.Nominal || e.Nominal <= e1.Nominal)
        {
            reader.Issues.Error(reader.DimPath(d.Nominal <= d1.Nominal ? "D" : "E"), "The span over the leads must exceed the body.");
            return null;
        }

        if (!JLeadReading.Check(reader, d, t, "D") || !JLeadReading.Check(reader, e, t, "E"))
        {
            return null;
        }

        // The quad order runs down the left, along the bottom, up the right and back along the top
        // (right to left); start it at the top's centre to put pin 1 there, counter-clockwise.
        IReadOnlyList<LeadPlace> quad = LeadLayout.Quad(nd, ne, pitch.Nominal);
        int start = (2 * nd) + ne + ((ne - 1) / 2);
        LeadPlace[] places = [.. quad.Skip(start), .. quad.Take(start)];
        Dictionary<PackageSide, List<Lead>> rows = LeadLayout.Number(places, omit.ToHashSet());
        var leadRows = rows.OrderBy(r => r.Key).Select(r => r.Key is PackageSide.Left or PackageSide.Right
            ? new LeadRow(r.Key, LeadType.JLead, e.Scale(0.5), t, b, r.Value)
            : new LeadRow(r.Key, LeadType.JLead, d.Scale(0.5), t, b, r.Value)).ToList();
        return new PackageGeometry(Id, e1, d1, a.Max, leadRows) { Standoff = a1.Nominal };
    }
}
