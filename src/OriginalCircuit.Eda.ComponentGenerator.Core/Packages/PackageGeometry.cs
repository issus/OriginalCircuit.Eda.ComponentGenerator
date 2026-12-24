using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages;

/// <summary>
/// How a lead or termination meets the board, which selects the IPC-7351 solder fillet goals.
/// </summary>
public enum LeadType
{
    /// <summary>Flat ribbon L and gull-wing leads (IPC-7351 Tables 3-2 and 3-3, by pitch).</summary>
    GullWing,

    /// <summary>J leads, folded back under the body (Table 3-4).</summary>
    JLead,

    /// <summary>Rectangular or square-end chip components of 1608 (0603) and larger (Table 3-5).</summary>
    Chip,

    /// <summary>Rectangular or square-end chip components smaller than 1608 (0603) (Table 3-6).</summary>
    ChipSmall,

    /// <summary>Cylindrical end-cap terminations, MELF (Table 3-7).</summary>
    Melf,

    /// <summary>Bottom-only terminations (Table 3-8).</summary>
    BottomOnly,

    /// <summary>Leadless chip carriers with castellated terminations (Table 3-9).</summary>
    Castellated,

    /// <summary>Butt joints (Table 3-10).</summary>
    Butt,

    /// <summary>Inward flat ribbon L and gull-wing leads, e.g. moulded tantalum capacitors (Table 3-11).</summary>
    InwardL,

    /// <summary>Flat lug leads (Table 3-12).</summary>
    FlatLug,

    /// <summary>Flat no-lead, e.g. QFN (Table 3-13).</summary>
    FlatNoLead,

    /// <summary>Small outline no-lead, e.g. SON/DFN (Table 3-14).</summary>
    SmallOutlineNoLead,
}

/// <summary>A side of a package in the IPC zero-orientation frame.</summary>
public enum PackageSide
{
    /// <summary>The left side: leads point to −X.</summary>
    Left,

    /// <summary>The right side: leads point to +X.</summary>
    Right,

    /// <summary>The top side: leads point to +Y.</summary>
    Top,

    /// <summary>The bottom side: leads point to −Y.</summary>
    Bottom,
}

/// <summary>Helpers for <see cref="PackageSide"/>.</summary>
public static class PackageSides
{
    /// <summary>The unit vector pointing out of the side.</summary>
    public static Vec2 Outward(this PackageSide side) => side switch
    {
        PackageSide.Left => new Vec2(-1, 0),
        PackageSide.Right => new Vec2(1, 0),
        PackageSide.Top => new Vec2(0, 1),
        _ => new Vec2(0, -1),
    };

    /// <summary>The unit vector running along the side (+Y for left/right rows, +X for top/bottom rows).</summary>
    public static Vec2 Along(this PackageSide side) => side is PackageSide.Left or PackageSide.Right ? new Vec2(0, 1) : new Vec2(1, 0);

    /// <summary>The side opposite.</summary>
    public static PackageSide Opposite(this PackageSide side) => side switch
    {
        PackageSide.Left => PackageSide.Right,
        PackageSide.Right => PackageSide.Left,
        PackageSide.Top => PackageSide.Bottom,
        _ => PackageSide.Top,
    };
}

/// <summary>One lead of a row.</summary>
/// <param name="Designator">The pin number.</param>
/// <param name="Offset">Its centre's position along the row (Y for left/right rows, X for top/bottom rows).</param>
/// <param name="Width">Its width, if it differs from the row's.</param>
public sealed record Lead(string Designator, double Offset, Dimension? Width = null)
{
    /// <summary>The terminal's corners that shape its IPC land too (corners[].land), as seen from above.</summary>
    public IReadOnlyList<CornerDefinition> LandCorners { get; init; } = [];
}

/// <summary>
/// A row of leads on one side of the package, with the dimensions IPC-7351's tolerance analysis
/// needs. All distances are from the body centre along the side's outward direction.
/// </summary>
/// <param name="Side">The side.</param>
/// <param name="LeadType">How the leads meet the board.</param>
/// <param name="TipDistance">From the body centre to the lead tips (half the lead span L for a symmetric package).</param>
/// <param name="TerminalLength">The lead's contact length, in from its tip (T).</param>
/// <param name="TerminalWidth">The lead width (W, b).</param>
/// <param name="Leads">The leads, in pin order.</param>
public sealed record LeadRow(PackageSide Side, LeadType LeadType, Dimension TipDistance, Dimension TerminalLength, Dimension TerminalWidth, IReadOnlyList<Lead> Leads)
{
    /// <summary>
    /// Whether the row is a heat-sink tab: one wide land that may reach past the body centre, so
    /// its inner extent G is allowed to be negative.
    /// </summary>
    public bool IsTab { get; init; }

    /// <summary>
    /// The space between this row's terminals and the opposite row's under the body, when the
    /// drawing states it (AVX's "S min"). The IPC calculation otherwise takes S from L and T,
    /// whose tolerances stack: a stated minimum larger than Lmin − 2·Tmax replaces it.
    /// </summary>
    public Dimension? InnerGap { get; init; }

    /// <summary>
    /// Where the IPC heel goals stop short of the terminals' smallest gap (Smin: the drawing's G min,
    /// or L min − 2 × T max), so the lands don't reach further in than the terminals can.
    /// </summary>
    public HeelStop HeelStop { get; init; }

    /// <summary>
    /// Whether the row's terminals were placed one by one (a dfn's terminals list): their lands
    /// are kept apart from their neighbours along the side, in any row, by splitting the gap
    /// between the terminals, rather than by the row's pitch.
    /// </summary>
    public bool Placed { get; init; }

    /// <summary>
    /// Whether the row's gull-wing feet start under the body: a surface-mount pin header's feet run
    /// out from posts through its insulator, which stands on them. Their lands keep the IPC heel
    /// and are not clipped at the body's edge, as a leaded package's are.
    /// </summary>
    public bool FeetUnderBody { get; init; }

    /// <summary>
    /// Whether the row's lands never face the opposite row's: a single-row pin header's feet alternate
    /// side to side, each opposite a gap, so the IPC gap between the rows is not raised to the
    /// profile's pad spacing (request 20261222-0300 item 4); the neighbours' spacing is checked on the
    /// pads themselves.
    /// </summary>
    public bool Staggered { get; init; }

    /// <summary>
    /// The point the row's tip distance is measured from: the body centre by default. Two ends whose
    /// terminals differ in length (a PLCC LED's large cathode and small anode pads) measure from the
    /// centre of the gap between them, where the IPC calculation's symmetric S is the real gap.
    /// </summary>
    public Vec2 Origin { get; init; }

    /// <summary>The smallest centre-to-centre spacing between neighbouring leads, or null for a single lead.</summary>
    public double? Pitch
    {
        get
        {
            List<double> offsets = Leads.Select(l => l.Offset).Order().ToList();
            return offsets.Count < 2 ? null : offsets.Zip(offsets.Skip(1), (a, b) => b - a).Min();
        }
    }

    /// <summary>The position of a lead's tip centre on the board.</summary>
    public Vec2 TipCentre(Lead lead, double tipDistance) => Origin + (Side.Outward() * tipDistance) + (Side.Along() * lead.Offset);
}

/// <summary>An exposed (thermal) pad under the body.</summary>
/// <param name="Designator">Its pin number.</param>
/// <param name="Centre">Its centre.</param>
/// <param name="Width">Its X size (E2).</param>
/// <param name="Height">Its Y size (D2).</param>
public sealed record ExposedPad(string Designator, Vec2 Centre, Dimension Width, Dimension Height)
{
    /// <summary>The lead designators the pad is one piece with: their lands run in to meet its land.</summary>
    public IReadOnlyList<string> Joins { get; init; } = [];

    /// <summary>The size of a 45° chamfer on one corner (0 for none), for the 3D body.</summary>
    public double Chamfer { get; init; }

    /// <summary>The chamfered corner.</summary>
    public PadCorner ChamferCorner { get; init; }

    /// <summary>The pad's corners that shape its IPC land too (corners[].land), as seen from above.</summary>
    public IReadOnlyList<CornerDefinition> LandCorners { get; init; } = [];

    /// <summary>Degrees the pad is turned counter-clockwise about its centre (0 for a pad square to the body).</summary>
    public double Rotation { get; init; }

    /// <summary>Rectangles one piece with the pad (tie-bar tabs), at their nominal size: they carry its designator.</summary>
    public IReadOnlyList<Rect2> Tabs { get; init; } = [];

    /// <summary>The tabs (by index into <see cref="Tabs"/>) that are terminals at the body edge: their IPC lands take the peripheral leads' toe.</summary>
    public IReadOnlyList<int> TerminalTabs { get; init; } = [];

    /// <summary>
    /// Whether the pad is a lead's wider part under the moulding (a flat-lead terminal's
    /// bodyWidth; request 20261216-0100): it carries the lead's number and is no pad of its own.
    /// </summary>
    public bool Widening { get; init; }

    /// <summary>Whether the pad is turned off the body's axes.</summary>
    public bool Turned => Math.Abs(Math.IEEERemainder(Rotation, 90)) > 1e-9;

    /// <summary>The pad's nominal outline, turned and placed, counter-clockwise.</summary>
    public IReadOnlyList<Vec2> Outline
    {
        get
        {
            double a = Rotation * Math.PI / 180, cos = Math.Cos(a), sin = Math.Sin(a);
            return [.. Rect2.Centred(Vec2.Zero, Width.Nominal, Height.Nominal).Corners
                .Select(p => new Vec2(Centre.X + (p.X * cos) - (p.Y * sin), Centre.Y + (p.X * sin) + (p.Y * cos)))];
        }
    }
}

/// <summary>A terminal placed at a point rather than in a lead row: a ball, a through-hole pin or a connector contact.</summary>
/// <param name="Designator">Its pin number or name ("1", "A1", "AB12").</param>
/// <param name="Centre">Its centre in IPC zero orientation.</param>
/// <summary>
/// A non-plated hole for a peg or locating post: round, or a round-ended slot <paramref name="SlotLength"/>
/// long along X before <paramref name="Rotation"/> (degrees counter-clockwise).
/// </summary>
/// <param name="Centre">The hole's centre.</param>
/// <param name="Diameter">The hole's diameter, or the slot's width.</param>
/// <param name="SlotLength">The slot's overall length, or null for a round hole.</param>
/// <param name="Rotation">The slot's rotation, degrees.</param>
public sealed record NonPlatedHole(Vec2 Centre, double Diameter, double? SlotLength, double Rotation);

public sealed record PointTerminal(string Designator, Vec2 Centre);

/// <summary>An area array's ball dimensions, which the land calculation needs (the balls are the package's points).</summary>
/// <param name="BallDiameter">The ball diameter (b).</param>
/// <param name="Pitch">The ball pitch along X (e).</param>
/// <param name="BallHeight">The ball height above the seating plane, to the package underside (A1).</param>
/// <summary>A through-hole lead's tail in section: a rectangle of width by thickness, or a round wire.</summary>
/// <param name="Width">The width (b), or a round lead's diameter.</param>
/// <param name="Thickness">The thickness (c); a round lead's diameter again.</param>
/// <param name="Round">Whether the lead is a round wire, whose hole is sized from its diameter rather than its diagonal.</param>
public sealed record LeadSection(Dimension Width, Dimension Thickness, bool Round = false);

public sealed record BallGrid(Dimension BallDiameter, double Pitch, double BallHeight)
{
    /// <summary>The row pitch along Y (default: <see cref="Pitch"/>).</summary>
    public double RowPitch { get; init; } = Pitch;
}

/// <summary>
/// A package as the footprint generator sees it, in IPC-7351 zero orientation with the origin at
/// the body centre: the body's extents and every lead row's toleranced dimensions.
/// </summary>
/// <param name="Family">The family id.</param>
/// <param name="BodyLength">The body's X extent.</param>
/// <param name="BodyWidth">The body's Y extent.</param>
/// <param name="Height">The overall height above the seating plane (maximum).</param>
/// <param name="Rows">The lead rows.</param>
public sealed record PackageGeometry(string Family, Dimension BodyLength, Dimension BodyWidth, double Height, IReadOnlyList<LeadRow> Rows)
{
    /// <summary>An area array's (BGA) ball dimensions; null otherwise.</summary>
    public BallGrid? Grid { get; init; }

    /// <summary>The terminals placed at points rather than in rows (balls, through-hole pins, contacts), in pin order.</summary>
    public IReadOnlyList<PointTerminal> Points { get; init; } = [];

    /// <summary>Why IPC-7351 gives the package no land pattern, so its only footprint is the manufacturer's; null otherwise.</summary>
    public string? ManufacturerOnly { get; init; }

    /// <summary>
    /// The cross-section of the through-hole leads' tails, where the profile's through-hole rule
    /// sizes the holes and pads when no manufacturer land pattern is given (dip); null otherwise.
    /// </summary>
    public LeadSection? HoleLead { get; init; }

    /// <summary>
    /// A custom part's through-hole pin size (b), its largest across: the lead the profile's
    /// through-hole levels size its drilled pads from (request 20261222-0330); null otherwise.
    /// </summary>
    public Dimension? PinSize { get; init; }

    /// <summary>The exposed pads.</summary>
    public IReadOnlyList<ExposedPad> ExposedPads { get; init; } = [];

    /// <summary>
    /// Whether the IPC lands are the terminals at their nominal size at every density level
    /// (pullBackLands: pad, for pulled-back terminals; request 20261222-0100 item 2).
    /// </summary>
    public bool LandsAtTerminals { get; init; }

    /// <summary>
    /// Rows of mechanical terminals: soldered but connected to nothing (an anti-vibration V-chip's
    /// dummy terminals). The IPC calculation lands them as it does the lead rows, their pads renamed
    /// <see cref="MechanicalDesignator"/>; they are no pins, so they are not in <see cref="Rows"/>.
    /// </summary>
    public IReadOnlyList<LeadRow> MechanicalRows { get; init; } = [];

    /// <summary>The designator of a mechanical terminal's pad.</summary>
    public const string MechanicalDesignator = "MP";

    /// <summary>The standoff, from the seating plane to the body's underside.</summary>
    public double Standoff { get; init; }

    /// <summary>Whether pin 1 matters (polarised parts and ICs); false for resistors and non-polarised capacitors.</summary>
    public bool Polarised { get; init; } = true;

    /// <summary>
    /// Whether a polarised part's silkscreen mark is a bold bar across the body's end at the marked
    /// pad (a diode's cathode bar) instead of a pin-1 dot (custom outlines; request 20261214-2140).
    /// </summary>
    public bool PolarityBar { get; init; }

    /// <summary>The body's outline seen from above, counter-clockwise (default its nominal rectangle).</summary>
    public IReadOnlyList<Vec2>? Outline { get; init; }

    /// <summary>
    /// The whole part's reach over the board where it runs past the body and pads (a right-angle
    /// header's insulator and posts beside its holes): the courtyard takes it in. Null for most parts.
    /// </summary>
    public Rect2? Extent { get; init; }

    /// <summary>
    /// Further shapes of the part's plan view inside or beside its outline (package.innerOutlines: a
    /// switch's lever, slot or button), for the silkscreen and assembly layers.
    /// </summary>
    public IReadOnlyList<InnerOutline> InnerOutlines { get; init; } = [];

    /// <summary>
    /// Whether the silkscreen's outline, leads and board edge are clipped to the pads' and holes' true
    /// shapes (package.silkscreenClipping: shape) rather than their bounding boxes.
    /// </summary>
    public bool ClipToShapes { get; init; }

    /// <summary>
    /// The plan outlines of leads that run over the board outside the body (a right-angle header's
    /// posts: each tail from its hole or foot back to the insulator, and its mating post out to the
    /// chamfered tip; request 20261222-0225): open polylines, ending on the body's edge, drawn on the
    /// silkscreen clear of the pads and on the assembly drawing. Empty for most parts.
    /// </summary>
    public IReadOnlyList<IReadOnlyList<Vec2>> LeadOutlines { get; init; } = [];

    /// <summary>Whether the body is a cylinder standing on the board, seen from above as a circle of diameter <see cref="BodyLength"/> (radial parts).</summary>
    public bool Round { get; init; }

    /// <summary>
    /// A V-chip's can standing on its seat plate (<see cref="Outline"/>): drawn as a circle of this
    /// diameter inside the plate, its negative half (+X, pin 2's side in IPC zero orientation) marked
    /// by a filled segment where the can's top is printed dark. Null for other parts.
    /// </summary>
    public double? CanDiameter { get; init; }

    /// <summary>Holes cut through the board under the part (a reverse-mount LED's lens hole), each a closed outline.</summary>
    public IReadOnlyList<IReadOnlyList<Vec2>> BoardHoles { get; init; } = [];

    /// <summary>Whether the body outline is drawn on silkscreen (package.silkscreenOutline).</summary>
    public bool SilkscreenOutline { get; init; } = true;

    /// <summary>Areas the silkscreen's lines, but not its pin-1 mark, keep out of (package.silkscreenClearAreas).</summary>
    public IReadOnlyList<IReadOnlyList<Vec2>> SilkscreenClearAreas { get; init; } = [];

    /// <summary>Where the definition puts the silkscreen's pin-1 dot (package.silkscreenPin1Dot), or null for the usual spot.</summary>
    public Vec2? SilkscreenPin1Dot { get; init; }

    /// <summary>The body corner the definition gives the silkscreen's pin-1 triangle, or none (package.silkscreenPin1Triangle); null for the corner nearest pad 1.</summary>
    public SilkscreenTriangle? SilkscreenPin1Triangle { get; init; }

    /// <summary>Keep-out areas under the part (package.keepouts), and what each keeps out on every layer.</summary>
    public IReadOnlyList<Keepout> Keepouts { get; init; } = [];

    /// <summary>Where the maker puts the board edge (package.boardEdge), or null.</summary>
    public BoardEdge? BoardEdge { get; init; }

    /// <summary>Non-plated holes for the part's pegs (package.holes), in every land pattern.</summary>
    public IReadOnlyList<NonPlatedHole> Holes { get; init; } = [];

    /// <summary>
    /// The lead position whose end a polarised two-terminal part's polarity mark goes at: its
    /// cathode. Null for pin 1 (the cathode of a diode numbered as IPC-7351 numbers it); an LED
    /// numbered anode first marks pin 2's end.
    /// </summary>
    public string? PolarityDesignator { get; init; }

    /// <summary>Notes for every IPC footprint's report, such as what the lands are derived from where the standard has no rule of its own.</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>The body's nominal rectangle.</summary>
    public Rect2 BodyRect => Rect2.Centred(Vec2.Zero, BodyLength.Nominal, BodyWidth.Nominal);

    /// <summary>The body's maximum rectangle.</summary>
    public Rect2 BodyMaxRect => Rect2.Centred(Vec2.Zero, BodyLength.Max, BodyWidth.Max);

    /// <summary>Every lead with its row.</summary>
    public IEnumerable<(LeadRow Row, Lead Lead)> AllLeads => Rows.SelectMany(r => r.Leads.Select(l => (r, l)));

    /// <summary>The nominal centre of pin 1's contact, or of the first lead if there is no pin "1" (the body's top-left corner when the package has no terminals of its own).</summary>
    public Vec2 Pin1Position
    {
        get
        {
            if (Rows.Count == 0 && Points.Count > 0)
            {
                return Points.FirstOrDefault(b => b.Designator == Pin1Designator)?.Centre ?? Points[0].Centre;
            }

            if (Rows.Count == 0)
            {
                // Pads come only from the manufacturer's pattern: pin 1 is at the top left by definition.
                return new Vec2(BodyRect.Min.X, BodyRect.Max.Y);
            }

            (LeadRow row, Lead lead) = AllLeads.FirstOrDefault(x => x.Lead.Designator == "1");
            if (row is null)
            {
                (row, lead) = AllLeads.First();
            }

            double contact = row.TipDistance.Nominal - (row.TerminalLength.Nominal / 2);
            return row.TipCentre(lead, contact);
        }
    }

    /// <summary>Pin 1's number: "A1" for an area array, "1" otherwise.</summary>
    public string Pin1Designator => Grid is null ? "1" : "A1";

    /// <summary>
    /// The further pad numbers of a fused lead (one terminal for several pins), by the lead's own
    /// number: its land is written once more for each.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> SharedNumbers { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Every pin number: leads, points, then exposed pads.</summary>
    public IEnumerable<string> Designators => AllLeads.Select(x => x.Lead.Designator).Concat(AllLeads.SelectMany(x => SharedNumbers.GetValueOrDefault(x.Lead.Designator) ?? [])).Concat(Points.Select(b => b.Designator)).Concat(ExposedPads.Select(p => p.Designator));
}

/// <summary>Where a row's IPC heel goals stop at the terminals' smallest gap (see <see cref="LeadRow.HeelStop"/>).</summary>
public enum HeelStop
{
    /// <summary>Never: the plain IPC-7351 heel goals.</summary>
    None,

    /// <summary>Always: a wound inductor's bottom-only terminations (request 20261214-1810).</summary>
    Always,

    /// <summary>
    /// Only where the heel goals would close the lands under 0.3 mm apart: flat leads lying almost
    /// wholly under a micro body (SOD-923; request 20261214-2000), while a SOD-123F keeps its heels.
    /// </summary>
    WhenClosed,

    /// <summary>
    /// At the terminals' inner ends as the drawing places them (<see cref="LeadRow.InnerGap"/> at its
    /// nominal size): a two-sided dfn whose drawing gives the gap between its terminals (request
    /// 20261224-0710).
    /// </summary>
    AtStatedGap,
}

/// <summary>A closed shape of the part's plan view besides its outline (package.innerOutlines).</summary>
/// <param name="Shape">The shape, in IPC zero orientation.</param>
/// <param name="Silkscreen">Whether it is drawn on silkscreen as well as on the assembly layer.</param>
public sealed record InnerOutline(RoundedShape Shape, bool Silkscreen);

/// <summary>A straight board edge across the footprint (package.boardEdge).</summary>
/// <param name="Vertical">Whether the edge runs along Y, at X = <paramref name="At"/>; otherwise along X at Y = <paramref name="At"/>.</param>
/// <param name="At">Its X (vertical) or Y (horizontal) from the body centre.</param>
public sealed record BoardEdge(bool Vertical, double At);
