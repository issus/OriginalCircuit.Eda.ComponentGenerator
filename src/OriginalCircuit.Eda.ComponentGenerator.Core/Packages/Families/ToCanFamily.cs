using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Metal-can transistor outlines (TO-18, TO-46, TO-5, TO-39, TO-99; request 20261221-1930 item 1,
/// STEP 8661d81): a round header with a key tab and a can on it, round leads on a circle straight
/// down through the board. Seen from above, pin 1 lies at pin1Angle (default 180°, on −X) and the
/// leads are numbered counter-clockwise from it, as the STEP template numbers them. The footprint
/// is the manufacturer's hole pattern or the profile's through-hole levels from the lead diameter.
/// </summary>
public sealed class ToCanFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "to-can";

    /// <inheritdoc/>
    public override string Title => "Metal-can transistor outline (TO-18, TO-46, TO-5, TO-39)";

    /// <inheritdoc/>
    public override string Description =>
        "A round header (flange) with a key tab, a can on it, and round leads on a circle running straight down through the board. " +
        "Enter the leads seen from above: drawings usually show a bottom view, which mirrors them. Pin 1 lies at pin1Angle (default 180°, on −X), the others counter-clockwise from it, leadSpacing apart (default 90° for three leads, else evenly round the circle). " +
        "The footprint is the manufacturer's (landPatterns.manufacturer), or else the profile's through-hole levels from the lead diameter b.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "Q";

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.RoundLeads;

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "The can's diameter"),
        new("D1", "The header's (flange's) diameter, at least the can's"),
        new("A", "Height from the header's underside to the can's top"),
        new("A1", "The header's underside above the board (default 0, resting on it)", Required: false),
        new("e", "The diameter of the circle the leads' centres lie on"),
        new("b", "Lead diameter"),
        new("L", "The leads' length below the header, for the 3D model"),
        new("k", "The key tab's width (default none: no tab)", Required: false),
        new("k1", "How far the key tab reaches out past the header's edge (with k)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leads", ParameterType.Integer, "The number of leads (default 3)"),
        new("leadSpacing", ParameterType.Number, "The angle between neighbouring leads in degrees (default 90 for three leads, else 360 / leads)"),
        new("pin1Angle", ParameterType.Number, "Pin 1's direction seen from above, degrees counter-clockwise from +X (default 180, on −X)"),
        new("tabAngle", ParameterType.Number, "The key tab's direction seen from above, degrees counter-clockwise from +X (default half a lead spacing clockwise from pin 1)"),
    ];

    /// <summary>The leads' places seen from above, pin 1 first, counter-clockwise.</summary>
    public static IReadOnlyList<Vec2> Places(int leads, double circle, double spacing, double pin1) =>
        [.. Enumerable.Range(0, leads).Select(i =>
        {
            double angle = (pin1 + (i * spacing)) * Math.PI / 180;
            return new Vec2(Math.Round(circle / 2 * Math.Cos(angle), 6), Math.Round(circle / 2 * Math.Sin(angle), 6));
        })];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), d1 = reader.Positive("D1"), a = reader.Positive("A"), e = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension? a1 = reader.OptionalDim("A1"), k = reader.OptionalDim("k"), k1 = reader.OptionalDim("k1");
        int leads = reader.Int("leads", 3);
        double spacing = reader.Number("leadSpacing") ?? (leads == 3 ? 90 : 360.0 / Math.Max(leads, 1));
        double pin1 = reader.Number("pin1Angle") ?? 180;
        _ = reader.Number("tabAngle");
        if (reader.Failed)
        {
            return null;
        }

        if (leads is < 1 or > 16)
        {
            reader.Issues.Error(reader.ParamPath("leads"), "A metal can has 1 to 16 leads.");
            return null;
        }

        if (!(spacing > 0) || spacing * (leads - 1) >= 360 - 1e-9)
        {
            reader.Issues.Error(reader.ParamPath("leadSpacing"), "The leads' spacing must be over zero and keep them all within one turn.");
            return null;
        }

        if (d1.Nominal < d.Nominal || e.Nominal + b.Nominal > d1.Nominal)
        {
            reader.Issues.Error(reader.DimPath(d1.Nominal < d.Nominal ? "D1" : "e"), "The header (D1) is at least as wide as the can (D), and the leads (e, b) come out within it.");
            return null;
        }

        if (k is null != k1 is null || k is { } w && (w.Min <= 0 || k1!.Value.Min <= 0))
        {
            reader.Issues.Error(reader.DimPath(k is null ? "k" : "k1"), "The key tab takes both k (its width) and k1 (how far it reaches past the header), each over zero.");
            return null;
        }

        IReadOnlyList<Vec2> places = Places(leads, e.Nominal, spacing, pin1);
        double chord = 2 * (e.Nominal / 2) * Math.Sin(spacing * Math.PI / 360);
        if (leads > 1 && chord <= b.Nominal)
        {
            reader.Issues.Error(reader.DimPath("b"), "The leads touch round the circle: check b, e and leadSpacing.");
            return null;
        }

        double reach = (d1.Nominal / 2) + (k1?.Nominal ?? 0);
        return new PackageGeometry(Id, d1, d1, a.Max + (a1?.Nominal ?? 0), [])
        {
            Points = [.. places.Select((p, i) => new PointTerminal((i + 1).ToString(CultureInfo.InvariantCulture), p))],
            HoleLead = new LeadSection(b, b, Round: true),
            Standoff = a1?.Nominal ?? 0,
            Round = true,
            Polarised = true,
            Extent = k1 is null ? null : new Rect2(new Vec2(-reach, -reach), new Vec2(reach, reach)),
        };
    }
}
