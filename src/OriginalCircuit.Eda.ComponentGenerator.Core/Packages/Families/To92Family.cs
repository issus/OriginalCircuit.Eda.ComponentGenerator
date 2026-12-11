using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// TO-92 (JEDEC TO-226): a D-shaped moulded body, a flat face and a round back, standing on two or
/// three leads in a row. Seen from above the leads run along X with pin 1 on the left and the flat
/// face toward −Y, as TI's LP0003A land pattern draws it (request 20261211-0630); the origin is the
/// body's plan centre. The leads come out of the body at the pitch e and either run straight down
/// or, formed, splay out to e1 at the board.
/// </summary>
public sealed class To92Family : PackageFamily
{
    /// <summary>The segments the round back is drawn with.</summary>
    private const int BackSegments = 16;

    /// <summary>How high formed leads seat the body when the drawing doesn't say (the STEP template's default).</summary>
    private const double FormedSeat = 3.0;

    private static readonly string[] s_forms = ["straight", "formed"];

    /// <inheritdoc/>
    public override string Id => "to-92";

    /// <inheritdoc/>
    public override string Title => "TO-92 / TO-226 (through-hole, leads in line)";

    /// <inheritdoc/>
    public override string Description =>
        "A D-shaped moulded body, flat face and round back, on two or three leads in a row. Seen from above the leads run along X with pin 1 on the left and the flat face toward -Y. " +
        "Straight leads stand at the pitch e; formed leads splay out to e1 at the board. " +
        "The footprint is the manufacturer's (landPatterns.manufacturer), or else the profile's through-hole rule from the lead section b × c.";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "Q";

    /// <inheritdoc/>
    public override string? ManufacturerOnly => Coverage.ThroughHole;

    /// <inheritdoc/>
    public override bool HasHouseLandPattern => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("E", "Body width, across the flat face and along the row of leads (X)"),
        new("D", "Body depth, from the flat face to the round back (Y)"),
        new("A", "Body height, from its underside to its top"),
        new("A1", "Height of the body's underside above the board: where formed leads seat it (TI LP0003A: 4 max; default 0 for straight leads, 3 for formed ones)", Required: false),
        new("E1", "Width of the flat face, where it is narrower than E (TI LP0003A: 3.43 min; default E)", Required: false),
        new("D1", "From the round back to the row of leads (TI LP0003A: 2.03-2.67; default E/2, the leads under the round back's centre)", Required: false),
        new("e", "Lead pitch where the leads leave the body"),
        new("e1", "Lead pitch at the board with formed leads (TI LP0003A: 2.4-2.9)", Required: false),
        new("b", "Lead width"),
        new("c", "Lead thickness"),
        new("L", "Lead length, from the body's underside to the lead ends"),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leads", ParameterType.Integer, "Number of leads: 3 (default) or 2"),
        new("form", ParameterType.String, "straight (default): the leads run down at the pitch e; formed: the outer leads splay out to e1 at the board", Allowed: s_forms),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension e = reader.Positive("E"), d = reader.Positive("D"), a = reader.Positive("A"), pitch = reader.Positive("e");
        Dimension b = reader.Positive("b"), c = reader.Positive("c");
        _ = reader.Positive("L");
        Dimension? a1 = reader.OptionalDim("A1"), e1 = reader.OptionalDim("E1"), d1 = reader.OptionalDim("D1"), formed = reader.OptionalDim("e1");
        LeadedReading.Positive(reader, ("E1", e1), ("D1", d1), ("e1", formed));
        if (a1 is { } standoff && standoff.Min < 0)
        {
            reader.Issues.Error(reader.DimPath("A1"), "A1 must be zero or more.");
        }

        int leads = reader.Int("leads", 3);
        if (leads is not (2 or 3))
        {
            reader.Issues.Error(reader.ParamPath("leads"), "A TO-92 has 2 or 3 leads.");
        }

        string form = reader.String("form") ?? "straight";
        if (form == "formed" && formed is null)
        {
            reader.Issues.Error(reader.DimPath("e1"), "Formed leads need e1, their pitch at the board.");
        }
        else if (form == "straight" && formed is not null)
        {
            reader.Issues.Error(reader.DimPath("e1"), "e1 is the formed leads' pitch: give \"form\": \"formed\".");
        }

        if (reader.Failed)
        {
            return null;
        }

        double radius = e.Nominal / 2, flat = e1?.Nominal ?? e.Nominal, back = d1?.Nominal ?? radius;
        (string Name, bool Bad, string Message)[] checks =
        [
            ("D", d.Nominal <= radius, "The body's depth D must exceed half its width E: the round back is a half circle of diameter E."),
            ("E1", flat > e.Nominal + 1e-9, "The flat face (E1) can't be wider than the body (E)."),
            ("D1", back >= d.Nominal, "The leads (D1 from the back) must lie within the body's depth D."),
            ("e", (leads - 1) * pitch.Nominal + b.Nominal > e.Max + 1e-9, "The leads reach beyond the body's width where they leave it: check e and E."),
            ("e1", formed is { } f && f.Nominal < pitch.Nominal, "Formed leads splay out: e1 can't be less than e."),
            ("b", b.Nominal >= pitch.Nominal, "The leads are as wide as the pitch: check b and e."),
        ];

        foreach ((string name, bool bad, string message) in checks.Where(x => x.Bad))
        {
            reader.Issues.Error(reader.DimPath(name), message);
        }

        if (reader.Failed)
        {
            return null;
        }

        // The leads at the board, pin 1 on the left; the row lies D1 in from the round back at +D/2.
        double step = formed?.Nominal ?? pitch.Nominal, y = Math.Round((d.Nominal / 2) - back, 6);
        var points = Enumerable.Range(0, leads)
            .Select(i => new PointTerminal((i + 1).ToString(CultureInfo.InvariantCulture), new Vec2(Math.Round((i - ((leads - 1) / 2.0)) * step, 6), y)))
            .ToList();

        // Formed leads seat the body: 3 mm unless given, as the 3D template assumes.
        double seat = a1?.Nominal ?? (form == "formed" ? FormedSeat : 0);
        if (a1 is null && form == "formed")
        {
            reader.Issues.Info(reader.DimPath("A1"), $"No A1: formed leads are taken to seat the body {PackageReader.F(FormedSeat)} mm above the board.");
        }

        return new PackageGeometry(Id, e, d, seat + a.Max, [])
        {
            Points = points,
            Standoff = seat,
            HoleLead = new LeadSection(b, c),
            Outline = Outline(e.Nominal, d.Nominal, flat),
        };
    }

    /// <summary>
    /// The body seen from above, counter-clockwise: the flat face along −Y, E1 wide, with pin 1's
    /// corner (left) chamfered to mark it on the flat-face side; the sides up to the round back's
    /// centre line, then the back, a half circle of diameter E, to +D/2.
    /// </summary>
    internal static IReadOnlyList<Vec2> Outline(double width, double depth, double flat)
    {
        double radius = width / 2, bottom = -depth / 2, centre = (depth / 2) - radius;
        double chamfer = Math.Round(Math.Min(0.5, Math.Min(flat, depth) / 8), 3);
        var outline = new List<Vec2>
        {
            new(-flat / 2, bottom + chamfer),
            new((-flat / 2) + chamfer, bottom),
            new(flat / 2, bottom),
        };
        for (int i = 0; i <= BackSegments; i++)
        {
            double t = Math.PI * i / BackSegments;
            outline.Add(new Vec2(Math.Round(radius * Math.Cos(t), 6), Math.Round(centre + (radius * Math.Sin(t)), 6)));
        }

        return outline;
    }
}
