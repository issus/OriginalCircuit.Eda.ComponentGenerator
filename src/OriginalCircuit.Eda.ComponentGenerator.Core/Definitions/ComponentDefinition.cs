using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>An output a definition asks for.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<OutputKind>))]
public enum OutputKind
{
    /// <summary>The schematic symbol library.</summary>
    [JsonStringEnumMemberName("schlib")]
    SchLib,

    /// <summary>The footprint library (all land pattern variants, with embedded 3D bodies).</summary>
    [JsonStringEnumMemberName("pcblib")]
    PcbLib,

    /// <summary>The standalone STEP model of the body.</summary>
    [JsonStringEnumMemberName("step")]
    Step,
}

/// <summary>
/// One component's definition: the facts extracted from its datasheet. It says what the part is,
/// never how to draw it; drawing comes from the style profile. This is the versioned public
/// input contract (see <see cref="CurrentSchemaVersion"/>).
/// </summary>
public sealed class ComponentDefinition
{
    /// <summary>The schema version this build reads and writes.</summary>
    public const string CurrentSchemaVersion = "1.0";

    /// <summary>The definition's schema version ("1.0").</summary>
    [Description("The definition's schema version (\"1.0\").")]
    public string SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The outputs to generate. Each is independent: a symbol needs no package, a footprint needs no pins.</summary>
    [Description("The outputs to generate. Each is independent: a symbol needs no package, a footprint needs no pins.")]
    public List<OutputKind> Outputs { get; set; } = [];

    /// <summary>What the part is.</summary>
    [Description("What the part is.")]
    public PartInfo Part { get; set; } = new();

    /// <summary>The package: its family and dimensions. Required for footprint and STEP outputs.</summary>
    [Description("The package: its family and dimensions. Required for footprint and STEP outputs.")]
    public PackageDefinition? Package { get; set; }

    /// <summary>The manufacturer's recommended land pattern, if the datasheet gives one.</summary>
    [Description("The manufacturer's recommended land pattern, if the datasheet gives one.")]
    public LandPatternsDefinition? LandPatterns { get; set; }

    /// <summary>Where pin 1 sits in the machine frame. Required for footprint outputs.</summary>
    [Description("Where pin 1 sits in the machine frame. Required for footprint outputs.")]
    public OrientationDefinition? Orientation { get; set; }

    /// <summary>The pins. Required for a symbol.</summary>
    [Description("The pins. Required for a symbol.")]
    public List<PinDefinition>? Pins { get; set; }

    /// <summary>Symbol options.</summary>
    [Description("Symbol options.")]
    public SymbolOptions? Symbol { get; set; }

    /// <summary>Whether the definition asks for <paramref name="kind"/>.</summary>
    public bool Wants(OutputKind kind) => Outputs.Contains(kind);
}

/// <summary>What the part is.</summary>
public sealed class PartInfo
{
    /// <summary>The manufacturer ("Texas Instruments"). Optional for generic passives.</summary>
    [Description("The manufacturer (\"Texas Instruments\"). Optional for generic passives.")]
    public string? Manufacturer { get; set; }

    /// <summary>The manufacturer's part number ("TPS62840DLCR"). Optional for generic passives.</summary>
    [Description("The manufacturer's part number (\"TPS62840DLCR\"). Optional for generic passives.")]
    public string? PartNumber { get; set; }

    /// <summary>A one-line description.</summary>
    [Description("A one-line description.")]
    public string? Description { get; set; }

    /// <summary>The library category ("Power - Switchmode", "Resistor - Chip").</summary>
    [Description("The library category (\"Power - Switchmode\", \"Resistor - Chip\").")]
    public string? Category { get; set; }

    /// <summary>The datasheet URL.</summary>
    [Description("The datasheet URL.")]
    public string? Datasheet { get; set; }

    /// <summary>Extra component parameters to write into the symbol.</summary>
    [Description("Extra component parameters to write into the symbol.")]
    public Dictionary<string, string>? Parameters { get; set; }
}

/// <summary>The package: which family and its datasheet dimensions.</summary>
public sealed class PackageDefinition
{
    /// <summary>The package family id ("chip-resistor", "soic", "qfn", …): see the family list.</summary>
    [Description("The package family id (\"chip-resistor\", \"soic\", \"qfn\", …): see the family list.")]
    public string Family { get; set; } = "";

    /// <summary>The manufacturer's package name ("SOT-23-6", "TSSOP-24", "0603").</summary>
    [Description("The manufacturer's package name (\"SOT-23-6\", \"TSSOP-24\", \"0603\").")]
    public string? Name { get; set; }

    /// <summary>The manufacturer's package code ("DBV0006A", "SOT108-1").</summary>
    [Description("The manufacturer's package code (\"DBV0006A\", \"SOT108-1\").")]
    public string? Code { get; set; }

    /// <summary>Whether names write the code exactly as given, rather than in its short form (the profile's naming.shortenCodes).</summary>
    [Description("Whether names write the code exactly as given (true), rather than in its short form: by default leading zeros are dropped from a number of four or more digits after a separator, so POD-00000098 is written POD-98 (JEDEC MS-001 keeps its zeros). The full code stays in the description, report and manifest. Give true for a code whose zeros matter.")]
    public bool? CodeVerbatim { get; set; }

    /// <summary>The words the footprint descriptions start with, in place of the family's title.</summary>
    [Description("The words each footprint description starts with, in place of the family's title (\"Chip resistor\"), for a part built on another kind's family: \"Chip fuse\", \"Chip jumper\". At most 64 printable characters; the size and density follow it.")]
    public string? Description { get; set; }

    /// <summary>An explicit footprint base name, overriding the profile's naming template.</summary>
    [Description("An explicit footprint base name, overriding the profile's naming template.")]
    public string? FootprintName { get; set; }

    /// <summary>
    /// The pads' designators by lead position, for parts whose pads are named by letters
    /// (G/D/S, B/C/E, A/K): {"1": "G", "2": "S", "3": "D"}. The keys are the pad numbers the
    /// family gives (each lead position, and each exposed pad's number). Several pads may share a
    /// designator, which Altium joins to one symbol pin. The pin-1 marks stay on position 1, and
    /// the pinout goes into the footprint name, since the footprint now carries it.
    /// </summary>
    [Description("Pad designators by lead position, for pads named by letters: {\"1\": \"G\", \"2\": \"S\", \"3\": \"D\"}. Keys are the pad numbers the family gives (each lead position and each exposed pad's number); several pads may share a designator, which Altium joins to one symbol pin. Pin 1's marks stay on position 1, and the pinout (\"GSD\") is added to the footprint and PcbLib names.")]
    public Dictionary<string, string>? Pinout { get; set; }

    /// <summary>The dimensions, by their JEDEC/datasheet letter (D, E, E1, e, b, L, A, …), in mm.</summary>
    [Description("The dimensions, by their JEDEC/datasheet letter (D, E, E1, e, b, L, A, …), in mm.")]
    public Dictionary<string, Dimension> Dims { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Family parameters that are not dimensions (pin counts, lead form, kind, omitted pins).</summary>
    [Description("Family parameters that are not dimensions (pin counts, lead form, kind, omitted pins).")]
    public Dictionary<string, JsonElement>? Params { get; set; }

    /// <summary>
    /// The exposed pads, for a package with more than one, or one off the body centre (power
    /// MOSFET DFNs: an off-centre drain pad and a smaller source pad). In place of D2 and E2, for
    /// the families that take an exposed pad.
    /// </summary>
    [Description("The exposed pads, for a package with more than one or one off the body centre (power MOSFET DFNs: an off-centre drain pad and a smaller source pad). Use in place of D2 and E2, in the families that take an exposed pad. Each pad is placed in IPC zero orientation from the body centre.")]
    public List<ExposedPadDefinition>? ExposedPads { get; set; }

    /// <summary>
    /// Terminals placed one by one, for a dfn or qfn whose terminals differ in size or pitch along a side
    /// (a buck converter's large power terminals beside small signal ones, a switch-node strip out
    /// to one end), in place of pinsPerSide, e, b and L; or a multi-colour chip LED's terminations.
    /// </summary>
    [Description("Terminals placed one by one: for a dfn or qfn whose terminals differ in size or pitch (large power terminals beside small signal ones, a switch-node strip out to one end, a qfn with pin 1 on a short side), in place of pinsPerSide (dfn) or nd and ne (qfn), and e, b and L; for a chip-led, its terminations (3 or 4 for a multi-colour part), on the left and right ends. Each terminal's outer end is at the body edge of its side.")]
    public List<TerminalDefinition>? Terminals { get; set; }

    /// <summary>A bumped die's terminals, placed one by one: round bumps and stadium-shaped solder bars.</summary>
    [Description("A die family's terminals, placed one by one in IPC zero orientation from the die centre: round bumps (width alone) and stadium-shaped solder bars (width and length, turned by rotation), as EPC's eGaN dies stand on.")]
    public List<DieBumpDefinition>? Bumps { get; set; }

    /// <summary>A hole through the board under the part, from its drawing: a reverse-mount LED's lens hole (chip-led, custom) or an isolator's creepage slot (soic, sop).</summary>
    [Description("A hole through the board under the part: the hole a reverse-mount LED's lens shines through (a reverse-mount chip-led, or a custom part such as a reverse-mount PLCC LED), or the unplated creepage slot under an isolated current sensor or isolator (soic, sop; LEM GO-SME), as the land pattern drawing shows it from the top of the board, x and y from the body centre (a chip-led's params.rotation turns it with the part): drawn as a board cutout with its keep-out.")]
    public BoardHoleDefinition? BoardHole { get; set; }

    /// <summary>Keep-out areas under the part, from its drawing (request 20261222-0846).</summary>
    [Description("Keep-out areas the maker marks under the part (Molex 1054500101's 7.00 × 5.65 under the connector), x and y from the body centre in IPC zero orientation: each written as an Altium keep-out region on the Keep-Out layer, which keeps tracks, vias, copper and pads of every layer out of it, or only what its bars names. Altium has no keep-out for components. At most 32.")]
    public List<KeepoutDefinition>? Keepouts { get; set; }

    /// <summary>Where the maker puts the board edge, for an edge-mounted connector (request 20261222-0846).</summary>
    [Description("Where the maker puts the board edge, for a connector that overhangs it (USB, HDMI, RJ45): a straight line across the footprint at x (a vertical edge) or y (a horizontal edge), from the body centre in IPC zero orientation. Drawn on the assembly layer across the part, and on silkscreen where it is clear of the pads.")]
    public BoardEdgeDefinition? BoardEdge { get; set; }

    /// <summary>Non-plated holes for the part's pegs and locating posts, in every land pattern (request 20261217-1400).</summary>
    [Description("Non-plated holes for the part's pegs and locating posts (a tactile switch's pegs), round or slotted, x and y from the body centre in IPC zero orientation: in every land pattern, with no copper and no number. For custom packages.")]
    public List<NonPlatedHoleDefinition>? Holes { get; set; }

    /// <summary>The part's plan-view outline (body and terminals standing out past it), for the 2D layers (request 20261217-1520).</summary>
    [Description("The part's outline seen from above, as the board sees it: the body's plan view with the terminals that stand out past it (a tactile switch's gull wings, a ground tab, an actuator), its corners in order as [x, y] from the body centre in IPC zero orientation. The assembly outline and the silkscreen follow it (the silkscreen kept clear of the pads), and the courtyard takes it in. The 3D body stays the D x E box. For custom and pin-header packages.")]
    public List<double[]>? Outline { get; set; }

    /// <summary>Further shapes of the plan view, such as a switch's actuator (request 20261223-0305).</summary>
    [Description("Further closed shapes of the part seen from above, besides its outline: a switch's lever, its slot, a round button. Each is drawn on silkscreen, clear of the pads, holes and mask openings by their true shapes, and whole on the assembly layer, in every land pattern. A shape may stand out past the body (a side lever): the courtyard takes it in and the body's outline is opened where it leaves the body. At most 32.")]
    public List<InnerOutlineDefinition>? InnerOutlines { get; set; }

    /// <summary>What the silkscreen outline is clipped to (request 20261223-0335 item 2).</summary>
    [Description("What the silkscreen's body outline is kept clear of: box (default), each pad's and hole's bounding rectangle; or shape, its true shape, which leaves more of the outline beside round pads and peg holes. Inner outlines always take the true shapes. For custom and pin-header packages.")]
    public SilkscreenClipping? SilkscreenClipping { get; set; }

    /// <summary>Whether the body outline is drawn on silkscreen (default true; request 20261224-0650).</summary>
    [Description("Whether the body outline is drawn on silkscreen (default true). False leaves it off, where the maker wants the board clear or the outline would read as nothing: the pin-1 mark, inner outlines, board edge and assembly layer stay. For custom and pin-header packages.")]
    public bool? SilkscreenOutline { get; set; }

    /// <summary>Areas the silkscreen's lines keep out of (request 20261224-0650).</summary>
    [Description("Areas the maker wants clear of silkscreen, or parts of the outline that lie off the board, x and y from the body centre in IPC zero orientation: the body outline, inner outlines, leads and board edge are cut clear of them on silkscreen. The pin-1 mark and the assembly layer stay. For custom and pin-header packages. At most 32.")]
    public List<SilkscreenAreaDefinition>? SilkscreenClearAreas { get; set; }

    /// <summary>Where the pin-1 dot goes, in place of the usual spot (requests 20261224-0716 and 0722).</summary>
    [Description("Where the silkscreen's pin-1 dot goes, its centre from the body centre in IPC zero orientation, in place of the usual spot at the body's end or beyond pad 1. Every footprint has it there; where a pad or hole comes too near, it moves to the nearest clear place, within 1 mm, and the report says so. For custom and pin-header packages.")]
    public SilkscreenPointDefinition? SilkscreenPin1Dot { get; set; }

    /// <summary>The corner of the body the filled pin-1 triangle goes to, or none (request 20261224-0722).</summary>
    [Description("The corner of the body (dims E × D) that the silkscreen's filled pin-1 triangle goes to, in place of the one nearest pad 1; or none, for no triangle. The assembly layer keeps its own pin-1 mark. For custom and pin-header packages.")]
    public SilkscreenTriangle? SilkscreenPin1Triangle { get; set; }

    /// <summary>The colour of each emitter, for the 3D lens (request 20261214-0500).</summary>
    [Description("The colour of each emitter, for the 3D lens: one per emitter, in the order they sit across the lens (where the package shows no order, the order of params.pinFunctions or package.terminals). The lens takes a tint of the colour, striped in that order when they differ; two alike give a plain lens. A white emitter keeps the phosphor yellow. For chip-led, plcc-led and radial.")]
    public List<EmitterColour>? Emitters { get; set; }

    /// <summary>The axis the lens's colour bands run along (request 20261214-0910).</summary>
    [Description("The axis the emitters' colour bands run along, in IPC zero orientation: x (from -X to +X) or y (from +Y down). Left out, the lens's longer side. Set it where the dice sit in a column along the other axis, as on many square or round lenses. Needs package.emitters.")]
    public EmitterAxis? EmitterAxis { get; set; }

    /// <summary>The 3D body's appearance overrides.</summary>
    [Description("The 3D body's appearance overrides.")]
    public BodyOptions? Body { get; set; }
}

/// <summary>One terminal of a bumped die: a round bump, or a stadium-shaped solder bar.</summary>
public sealed class DieBumpDefinition
{
    /// <summary>The pad number.</summary>
    [Description("The pad number. Several bumps or bars may share one (a source bar split in two).")]
    public string Number { get; set; } = "";

    /// <summary>The centre's X offset from the die centre.</summary>
    [Description("The centre's X offset from the die centre, in mm.")]
    public double X { get; set; }

    /// <summary>The centre's Y offset from the die centre.</summary>
    [Description("The centre's Y offset from the die centre, in mm.")]
    public double Y { get; set; }

    /// <summary>A bump's diameter, or a bar's width.</summary>
    [Description("A round bump's diameter, or a bar's width, in mm.")]
    public double Width { get; set; }

    /// <summary>A bar's overall length, its rounded ends included; null for a round bump.</summary>
    [Description("A solder bar's overall length, its rounded ends included, in mm: at least its width. Leave out for a round bump.")]
    public double? Length { get; set; }

    /// <summary>A bar's turn from lying along X, degrees anticlockwise.</summary>
    [Description("A bar's turn from lying along X, in degrees anticlockwise (90: along Y). Default 0.")]
    public double? Rotation { get; set; }
}
/// <summary>One exposed pad of a package, in IPC zero orientation from the body centre.</summary>
public sealed class ExposedPadDefinition
{
    /// <summary>Its pad number (default: numbered on from the last lead, in list order).</summary>
    [Description("Its pad number (default: numbered on from the last lead, in list order). A letter designator (D, S) is given through package.pinout, keyed by this number. Pads may share a number, as one pin in several pieces: their lands keep no spacing from each other.")]
    public string? Number { get; set; }

    /// <summary>Its size along X (E2), with tolerances.</summary>
    [Description("Its size along X (E2), with tolerances.")]
    public Dimension Width { get; set; }

    /// <summary>Its size along Y (D2), with tolerances.</summary>
    [Description("Its size along Y (D2), with tolerances.")]
    public Dimension Height { get; set; }

    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>The size of a 45° chamfer on one corner (a pin-1 index on the pad), for the 3D body.</summary>
    [Description("The size of a 45° chamfer on one corner (a pin-1 index on the pad), for the 3D body; the lands stay rectangular.")]
    public double? Chamfer { get; set; }

    /// <summary>The chamfered corner (default top-left, pin 1's).</summary>
    [Description("The chamfered corner (default top-left, pin 1's).")]
    public PadCorner? ChamferCorner { get; set; }

    /// <summary>
    /// The lead positions the pad is one piece with (a drain paddle that runs out to leads 5–8):
    /// their lands are run in to meet the pad's land instead of keeping clear of it.
    /// </summary>
    [Description("The lead positions the pad is one piece with (a drain paddle that runs out to leads 5-8): their lands run in to meet the pad's land instead of keeping clear of it. A lead runs in to the nearest piece of the pad (its land or a tab). The pad and its joined leads are one pad, numbered with the lowest (unless the profile keeps a pad per number, when each must be one net with the pad: the same designator through package.pinout, or pins of the same name).")]
    public List<string>? Joins { get; set; }

    /// <summary>Shaped corners (a pin-1 notch, rounded corners), for the 3D body: the lands stay rectangular unless a corner says land: true.</summary>
    [Description("Shaped corners as seen from above (a pin-1 notch, rounded corners), for the 3D body; the IPC lands stay rectangular unless a corner says land: true.")]
    public List<CornerDefinition>? Corners { get; set; }

    /// <summary>Turns the pad counter-clockwise about its centre by this many degrees (45 for a diamond). Its land keeps the pad's size; the lead lands are cut back to keep clear of it.</summary>
    [Description("Turns the pad counter-clockwise about its centre by this many degrees (45 for a diamond). Its land keeps the pad's size; the lead lands are cut back to keep clear of it.")]
    public double? Rotation { get; set; }

    /// <summary>
    /// Rectangles that are one piece of copper with the pad (tie-bar tabs out to the body edge, the
    /// prongs either side of a notch): each carries the pad's number, and its land keeps clear of
    /// the lead lands but not of the pad.
    /// </summary>
    [Description("Rectangles that are one piece of copper with the pad, in top view from the body centre: tie-bar tabs out to the body edge, or the prongs either side of a notch, given as separate rectangles. Each must touch the pad or another of its tabs (overlap it, on a turned pad: the tabs stay square to the body), and carries the pad's number; its land is the tab's nominal size, narrowed to keep clear of the lead lands, and needs no spacing from the pad's own land. The qfn and dfn 3D bodies draw them as one piece with the pad; other bodies leave them off.")]
    public List<PadTabDefinition>? Tabs { get; set; }

    /// <summary>Whether the rotation turns the pad off the body's axes (not a multiple of 90°).</summary>
    public bool IsTurned() => Rotation is double r && Math.Abs(Math.IEEERemainder(r, 90)) > 1e-9;

    /// <summary>The pad's size along X and Y once a rotation by a multiple of 90° is applied (an odd one swaps them).</summary>
    public (Dimension X, Dimension Y) SquareSize() =>
        Rotation is double r && !IsTurned() && Math.Abs(Math.IEEERemainder(r, 180)) > 1e-9 ? (Height, Width) : (Width, Height);

}

/// <summary>A rectangle that is one piece with an exposed pad (a tie-bar tab), in top view from the body centre.</summary>
public sealed class PadTabDefinition
{
    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>Its size along X, with tolerances.</summary>
    [Description("Its size along X, with tolerances.")]
    public Dimension Width { get; set; }

    /// <summary>Its size along Y, with tolerances.</summary>
    [Description("Its size along Y, with tolerances.")]
    public Dimension Height { get; set; }

    /// <summary>
    /// Whether the tab is a terminal soldered at the body edge (TI hot-rod QFN's IN and OUT bars and
    /// L-shaped corner leads; request 20261221-1930): its IPC lands run out past the edge by the toe
    /// the peripheral leads' lands take. It must reach the body edge.
    /// </summary>
    [Description("Whether the tab is a terminal soldered at the body edge (hot-rod QFN bars and fingers): its IPC lands run out past the edge by the peripheral leads' toe. It must reach the body edge.")]
    public bool? Terminal { get; set; }
}

/// <summary>One terminal of a no-lead package, placed by hand: it runs in from the body edge of its side.</summary>
public sealed class TerminalDefinition
{
    /// <summary>Its pad number (default: its place in the list, from 1).</summary>
    [Description("Its pad number (default: its place in the list, from 1).")]
    public string? Number { get; set; }

    /// <summary>The pad numbers of a fused lead, one terminal for several pins (request 20261214-1120).</summary>
    [Description("For a fused lead, one terminal that is several pins (Infineon PG-TDSON-8 FL: source pins 1 to 3 as one bar), its pad numbers, in place of number: two or more. The body draws one bar and the footprint one pad for it, numbered with the lowest (unless the profile keeps a pad per number). For dfn and qfn.")]
    public List<string>? Numbers { get; set; }

    /// <summary>The body edge it runs in from.</summary>
    [Description("The body edge it runs in from: left, right, top or bottom.")]
    public TerminalSide Side { get; set; }

    /// <summary>Its centre's position along that edge: Y for the left and right edges, X for the top and bottom, from the body centre.</summary>
    [Description("Its centre's position along that edge: Y for the left and right edges, X for the top and bottom, from the body centre.")]
    public double Offset { get; set; }

    /// <summary>Its width along the edge (b), with tolerances.</summary>
    [Description("Its width along the edge (b), with tolerances.")]
    public Dimension Width { get; set; }

    /// <summary>A chip LED termination's castellation, for the 3D body.</summary>
    [Description("A chip LED termination's castellation, for the 3D body: middle (a half round in the middle of its width, the default), corner (a quarter round at the substrate's corner, for a termination flush with a side) or none.")]
    public Castellation? Castellation { get; set; }

    /// <summary>Its length in from the edge (L), with tolerances.</summary>
    [Description("Its length in from the edge (L), with tolerances. A chip-led's terminations all run T along the underside: leave it out.")]
    public Dimension Length { get; set; }

    /// <summary>Shaped corners (a pin-1 notch, rounded corners), for the 3D body: the lands stay rectangular unless a corner says land: true.</summary>
    [Description("Shaped corners as seen from above (a pin-1 notch, rounded corners), for the 3D body; the IPC lands stay rectangular unless a corner says land: true.")]
    public List<CornerDefinition>? Corners { get; set; }

    /// <summary>Whether its inner end is a full half round, for the 3D body.</summary>
    [Description("dfn and qfn: its inner end (away from the body edge) drawn as a full half round across its width, for the 3D body, as ST's UDFN-6 rounds pins 2-6; the lands stay rectangular. Not with corners; the terminal must be longer than half its width.")]
    public bool? RoundedEnd { get; set; }

    /// <summary>
    /// For a flat-lead terminal that widens under the moulding: its width there (ROHM TUMD2M's
    /// cathode, b6), with tolerances.
    /// </summary>
    [Description("For a flat-lead terminal that widens under the moulding (ROHM TUMD2M's cathode: b 0.80 where it leaves the body, b6 1.00 underneath): its width there, with tolerances. The body draws the wider part one piece with the lead; every footprint widens the land over it, as one pad.")]
    public Dimension? BodyWidth { get; set; }

    /// <summary>How far the wider part runs out from the terminal's inner end.</summary>
    [Description("With bodyWidth: how far the wider part runs out from the terminal's inner end (Toshiba US2H: the inner 1.1 mm). Default: all of its underside under the moulding.")]
    public double? BodyLength { get; set; }

    /// <summary>For a flat-lead terminal: the ± tolerance of its inner end's place, where the drawing fixes it better than the stack of E and the terminal's length.</summary>
    [Description("For a flat-lead terminal: the ± tolerance (mm) of its inner end's place, where the drawing fixes it better than the stack of E and length tolerances (a long terminal given as L + L3 + L1, whose summed tolerances would push its IPC heel in). The IPC heel is then taken from the inner end at E/2 − length (nominal) ± this, where that leaves more room.")]
    public double? InnerTolerance { get; set; }

    /// <summary>For a flat-lead terminal: how far its tip stands out of the moulding, mm, where the two ends differ.</summary>
    [Description("For a flat-lead terminal: how far (mm) its tip stands out of the moulding's end, where the drawing gives the two ends different stand-outs (TO-277: the cathode tab 0.25, the anodes 0.35). The tip moves from E/2 by the difference from the centred stand-out (E − E1)/2, keeping E's tolerance. Default: (E − E1)/2.")]
    public double? StandOut { get; set; }

}

/// <summary>A side of a package in IPC zero orientation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TerminalSide>))]
public enum TerminalSide
{
    /// <summary>The left edge.</summary>
    [JsonStringEnumMemberName("left")]
    Left,

    /// <summary>The right edge.</summary>
    [JsonStringEnumMemberName("right")]
    Right,

    /// <summary>The top edge.</summary>
    [JsonStringEnumMemberName("top")]
    Top,

    /// <summary>The bottom edge.</summary>
    [JsonStringEnumMemberName("bottom")]
    Bottom,
}

/// <summary>Where a chip LED termination's castellation is.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Castellation>))]
public enum Castellation
{
    /// <summary>None: the end is plain.</summary>
    [JsonStringEnumMemberName("none")]
    None,

    /// <summary>A half round in the middle of the termination's width.</summary>
    [JsonStringEnumMemberName("middle")]
    Middle,

    /// <summary>A quarter round at the substrate's corner, for a termination flush with a side.</summary>
    [JsonStringEnumMemberName("corner")]
    Corner,
}

/// <summary>A non-plated hole: a peg's or locating post's, round or slotted.</summary>
public sealed class NonPlatedHoleDefinition
{
    /// <summary>The centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>The centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>The hole's diameter, or a slot's width.</summary>
    [Description("The hole's diameter, or a slot's width.")]
    public double Diameter { get; set; }

    /// <summary>A slot's overall length along X before the rotation.</summary>
    [Description("A slot's overall length, round-ended, along X before the rotation (default none: a round hole). Longer than diameter.")]
    public double? SlotLength { get; set; }

    /// <summary>The slot's rotation, degrees counter-clockwise.</summary>
    [Description("The slot's rotation in degrees, counter-clockwise (default 0).")]
    public double? Rotation { get; set; }

    /// <summary>pin-header: the moulded peg that locates in this hole, for the 3D model.</summary>
    [Description("pin-header only: the insulator's moulded locating peg in this round hole, for the 3D model (Harwin M20-875, Sullins guide posts).")]
    public PegDefinition? Peg { get; set; }
}

/// <summary>A hole cut through the board, as the land pattern drawing shows it from the top of the board. The part's rotation turns it with the part.</summary>
public sealed class BoardHoleDefinition
{
    /// <summary>Its shape.</summary>
    [Description("Its shape: rectangle (the default), round (a circle, or an ellipse inside width × height) or slot (a rectangle with round ends).")]
    public BoardHoleShape? Shape { get; set; }

    /// <summary>Its size along X.</summary>
    [Description("Its size along X.")]
    public double Width { get; set; }

    /// <summary>Its size along Y.</summary>
    [Description("Its size along Y.")]
    public double Height { get; set; }

    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>A shaped hole's corners, [x, y] from (x, y), in place of shape, width and height.</summary>
    [Description("A shaped hole's corners in order, each [x, y] measured from x and y (default the body centre), in place of shape, width and height: a T-shaped cut-out for JST's PA bottom-entry headers. One simple polygon, convex or not, 3 to 256 corners, its edges not crossing.")]
    public List<double[]>? Outline { get; set; }
}

/// <summary>What silkscreen lines are clipped to round pads and holes.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SilkscreenClipping>))]
public enum SilkscreenClipping
{
    /// <summary>Their bounding rectangles.</summary>
    [JsonStringEnumMemberName("box")]
    Box,

    /// <summary>Their true shapes.</summary>
    [JsonStringEnumMemberName("shape")]
    Shape,
}

/// <summary>A closed shape of the plan view besides the outline: a polygon, a rectangle or a circle.</summary>
public sealed class InnerOutlineDefinition
{
    /// <summary>The shape's centre's X, or where a polygon is measured from.</summary>
    [Description("The rectangle's or circle's centre's X from the body centre in IPC zero orientation, or where points are measured from (default 0).")]
    public double X { get; set; }

    /// <summary>The shape's centre's Y, or where a polygon is measured from.</summary>
    [Description("The rectangle's or circle's centre's Y from the body centre in IPC zero orientation, or where points are measured from (default 0).")]
    public double Y { get; set; }

    /// <summary>A rectangle's size along X.</summary>
    [Description("A rectangle's size along X. Give one of width and height, diameter, or points.")]
    public double? Width { get; set; }

    /// <summary>A rectangle's size along Y.</summary>
    [Description("A rectangle's size along Y.")]
    public double? Height { get; set; }

    /// <summary>A rectangle's corner radius.</summary>
    [Description("The radius of a rectangle's corners, at most half its shorter side, which makes round ends (default 0, sharp).")]
    public double? CornerRadius { get; set; }

    /// <summary>A circle's diameter.</summary>
    [Description("A circle's diameter (a round button).")]
    public double? Diameter { get; set; }

    /// <summary>A polygon's corners, [x, y] from (x, y).</summary>
    [Description("A polygon's corners in order, each [x, y] measured from x and y: one simple polygon, 3 to 256 corners.")]
    public List<double[]>? Points { get; set; }

    /// <summary>Whether it is drawn on silkscreen (default true).</summary>
    [Description("Whether the shape is drawn on silkscreen (default true). False draws it on the assembly layer only, for a lever over the pads of which only fragments would show.")]
    public bool? Silkscreen { get; set; }
}

/// <summary>A keep-out area under the part: a rectangle, or an outline.</summary>
public sealed class KeepoutDefinition
{
    /// <summary>Its size along X.</summary>
    [Description("A rectangle's size along X.")]
    public double Width { get; set; }

    /// <summary>Its size along Y.</summary>
    [Description("A rectangle's size along Y.")]
    public double Height { get; set; }

    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("The rectangle's centre's X offset from the body centre, or where an outline is measured from (default 0).")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("The rectangle's centre's Y offset from the body centre, or where an outline is measured from (default 0).")]
    public double Y { get; set; }

    /// <summary>An outline's corners, [x, y] from (x, y), in place of width and height.</summary>
    [Description("An area's corners in order, each [x, y] measured from x and y, in place of width and height: one simple polygon, 3 to 256 corners.")]
    public List<double[]>? Outline { get; set; }

    /// <summary>What the area keeps out (default everything).</summary>
    [Description("What the area keeps out, any of vias, tracks, copper (polygon pours, fills and regions), smd-pads and through-hole-pads (default all of them). [\"vias\"] is for a low part under which vias are not recommended but tracks may run (Samtec SS4).")]
    public List<KeepoutObject>? Bars { get; set; }

    /// <summary>The one copper layer the area is on (default every layer; request 20261224-0740).</summary>
    [Description("The one copper layer the area applies to, top (where the part is mounted) or bottom, for an area whose maker only wants the board's surface clear (a SIM socket's contacts): planes and tracks may run under it on the other layers. Default every layer.")]
    public PadSide? Layer { get; set; }
}

/// <summary>An area to keep clear of silkscreen: a rectangle, or an outline.</summary>
public sealed class SilkscreenAreaDefinition
{
    /// <summary>Its size along X.</summary>
    [Description("A rectangle's size along X.")]
    public double Width { get; set; }

    /// <summary>Its size along Y.</summary>
    [Description("A rectangle's size along Y.")]
    public double Height { get; set; }

    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("The rectangle's centre's X offset from the body centre, or where an outline is measured from (default 0).")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("The rectangle's centre's Y offset from the body centre, or where an outline is measured from (default 0).")]
    public double Y { get; set; }

    /// <summary>An outline's corners, [x, y] from (x, y), in place of width and height.</summary>
    [Description("An area's corners in order, each [x, y] measured from x and y, in place of width and height: one simple polygon, 3 to 256 corners.")]
    public List<double[]>? Outline { get; set; }
}

/// <summary>A place on the silkscreen (package.silkscreenPin1Dot).</summary>
public sealed class SilkscreenPointDefinition
{
    /// <summary>Its X offset from the body centre.</summary>
    [Description("Its X offset from the body centre.")]
    public double? X { get; set; }

    /// <summary>Its Y offset from the body centre.</summary>
    [Description("Its Y offset from the body centre.")]
    public double? Y { get; set; }
}

/// <summary>Where the silkscreen's filled pin-1 triangle goes (package.silkscreenPin1Triangle), in IPC zero orientation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SilkscreenTriangle>))]
public enum SilkscreenTriangle
{
    /// <summary>The body's top left corner.</summary>
    [JsonStringEnumMemberName("top-left")]
    TopLeft,

    /// <summary>The body's top right corner.</summary>
    [JsonStringEnumMemberName("top-right")]
    TopRight,

    /// <summary>The body's bottom left corner.</summary>
    [JsonStringEnumMemberName("bottom-left")]
    BottomLeft,

    /// <summary>The body's bottom right corner.</summary>
    [JsonStringEnumMemberName("bottom-right")]
    BottomRight,

    /// <summary>No triangle.</summary>
    [JsonStringEnumMemberName("none")]
    None,
}

/// <summary>What a keep-out area can keep out.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<KeepoutObject>))]
public enum KeepoutObject
{
    /// <summary>Vias.</summary>
    [JsonStringEnumMemberName("vias")]
    Vias,

    /// <summary>Tracks and arcs.</summary>
    [JsonStringEnumMemberName("tracks")]
    Tracks,

    /// <summary>Copper areas: polygon pours, fills and regions.</summary>
    [JsonStringEnumMemberName("copper")]
    Copper,

    /// <summary>Surface-mount pads.</summary>
    [JsonStringEnumMemberName("smd-pads")]
    SmdPads,

    /// <summary>Through-hole pads.</summary>
    [JsonStringEnumMemberName("through-hole-pads")]
    ThroughHolePads,
}

/// <summary>Where the board edge runs across a footprint: one of x or y.</summary>
public sealed class BoardEdgeDefinition
{
    /// <summary>A vertical edge's X.</summary>
    [Description("A vertical board edge: its X from the body centre.")]
    public double? X { get; set; }

    /// <summary>A horizontal edge's Y.</summary>
    [Description("A horizontal board edge: its Y from the body centre.")]
    public double? Y { get; set; }
}

/// <summary>The axis an LED lens's colour bands run along.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmitterAxis>))]
public enum EmitterAxis
{
    /// <summary>Along X, from -X to +X.</summary>
    [JsonStringEnumMemberName("x")]
    X,

    /// <summary>Along Y, from +Y down.</summary>
    [JsonStringEnumMemberName("y")]
    Y,
}

/// <summary>An LED emitter's colour, which its 3D lens takes.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<EmitterColour>))]
public enum EmitterColour
{
    /// <summary>Red.</summary>
    [JsonStringEnumMemberName("red")]
    Red,

    /// <summary>Orange.</summary>
    [JsonStringEnumMemberName("orange")]
    Orange,

    /// <summary>Amber.</summary>
    [JsonStringEnumMemberName("amber")]
    Amber,

    /// <summary>Yellow.</summary>
    [JsonStringEnumMemberName("yellow")]
    Yellow,

    /// <summary>Yellow-green.</summary>
    [JsonStringEnumMemberName("yellow-green")]
    YellowGreen,

    /// <summary>Green.</summary>
    [JsonStringEnumMemberName("green")]
    Green,

    /// <summary>Blue.</summary>
    [JsonStringEnumMemberName("blue")]
    Blue,

    /// <summary>Violet.</summary>
    [JsonStringEnumMemberName("violet")]
    Violet,

    /// <summary>Ultraviolet: a violet tint.</summary>
    [JsonStringEnumMemberName("uv")]
    Uv,

    /// <summary>Infrared: a dark, nearly black tint.</summary>
    [JsonStringEnumMemberName("ir")]
    Ir,

    /// <summary>White (phosphor-converted): the phosphor yellow.</summary>
    [JsonStringEnumMemberName("white")]
    White,
}

/// <summary>The shape of a hole cut through the board.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<BoardHoleShape>))]
public enum BoardHoleShape
{
    /// <summary>A rectangle.</summary>
    [JsonStringEnumMemberName("rectangle")]
    Rectangle,

    /// <summary>A circle, or an ellipse inside the width and height.</summary>
    [JsonStringEnumMemberName("round")]
    Round,

    /// <summary>A rectangle with round ends across its shorter side.</summary>
    [JsonStringEnumMemberName("slot")]
    Slot,
}

/// <summary>A shaped corner of a no-lead terminal or exposed pad, as seen from above.</summary>
public sealed class CornerDefinition
{
    /// <summary>Which corner.</summary>
    [Description("Which corner: top-left (toward pin 1's corner of the body), top-right, bottom-left or bottom-right.")]
    public PadCorner Corner { get; set; }

    /// <summary>How it is shaped.</summary>
    [Description("How it is shaped: chamfer (cut straight across), round (rounded to a radius) or notch (a quarter circle centred on the corner, cut out).")]
    public CornerShape Shape { get; set; }

    /// <summary>The chamfer along each side, or the radius.</summary>
    [Description("The chamfer along each side (along X when sizeY is given), or the radius.")]
    public double Size { get; set; }

    /// <summary>A chamfer's leg along Y, where it differs from the one along X (Size).</summary>
    [Description("A chamfer's leg along Y, where it differs from the one along X (size): Toshiba DFN4D's terminals are cut 0.14 along X by 0.08 along Y. Chamfers only.")]
    public double? SizeY { get; set; }

    /// <summary>Whether a package terminal's or exposed pad's corner also shapes its IPC lands.</summary>
    [Description("For a package terminal or exposed pad: whether the corner also shapes its IPC lands, which are otherwise rectangles (Nexperia SOT1255-2's triangular pads 2 and 5 and the chamfered corner terminals beside them). A land larger or smaller than the terminal takes the same legs, cut down to fit; the exposed pad's land then keeps its spacing from the lead lands by their shapes. A manufacturer pad's corners always shape it.")]
    public bool? Land { get; set; }
}

/// <summary>How a corner of a terminal or exposed pad is shaped.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<CornerShape>))]
public enum CornerShape
{
    /// <summary>Cut straight across, the size along each side.</summary>
    [JsonStringEnumMemberName("chamfer")]
    Chamfer,

    /// <summary>Rounded to a radius of the size.</summary>
    [JsonStringEnumMemberName("round")]
    Round,

    /// <summary>A quarter circle of radius the size, centred on the corner, cut out.</summary>
    [JsonStringEnumMemberName("notch")]
    Notch,
}

/// <summary>A corner of a pad in IPC zero orientation.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PadCorner>))]
public enum PadCorner
{
    /// <summary>Top left (pin 1's corner).</summary>
    [JsonStringEnumMemberName("top-left")]
    TopLeft,

    /// <summary>Top right.</summary>
    [JsonStringEnumMemberName("top-right")]
    TopRight,

    /// <summary>Bottom left.</summary>
    [JsonStringEnumMemberName("bottom-left")]
    BottomLeft,

    /// <summary>Bottom right.</summary>
    [JsonStringEnumMemberName("bottom-right")]
    BottomRight,
}

/// <summary>A flat no-lead body's wettable-flank step, cut out of each terminal's outer end.</summary>
public sealed class WettableFlank
{
    /// <summary>How far in from the body edge the step reaches, in mm.</summary>
    [Description("How far in from the body edge the step reaches, in mm.")]
    public double Depth { get; set; }

    /// <summary>The step's height up from the terminal's underside, in mm (default half the lead frame thickness A3).</summary>
    [Description("The step's height up from the terminal's underside, in mm (default half the lead frame thickness A3).")]
    public double? Height { get; set; }
}

/// <summary>Overrides for how the 3D body looks.</summary>
public sealed class BodyOptions
{
    /// <summary>The moulding colour as #RRGGBB.</summary>
    [Description("The moulding colour as #RRGGBB: epoxy, a chip resistor's protective coat (default black; KOA SG73P is dark green), ceramic (a crystal's base included, default black), ferrite, a tantalum body or an electrolytic's sleeve (a radial's bare can too).")]
    public string? Colour { get; set; }

    /// <summary>The polarity stripe's or band's colour as #RRGGBB.</summary>
    [Description("The polarity stripe's or band's colour as #RRGGBB: on a radial electrolytic's sleeve, and the cathode band of an axial, moulded or chip diode (default light grey; black on a glass axial body).")]
    public string? StripeColour { get; set; }

    /// <summary>The polarity mark's colour as #RRGGBB, on an aluminium electrolytic's can top.</summary>
    [Description("The polarity mark's colour as #RRGGBB, printed on an aluminium electrolytic's can top: an aluminium-electrolytic, and a radial with params.stripe top or params.can bare (default dark; KEMET prints it red).")]
    public string? MarkColour { get; set; }

    /// <summary>The pin-1 mark's diameter in mm (the dot moulded or lasered on the top), where the datasheet gives it.</summary>
    [Description("The pin-1 mark's diameter in mm, the dot on the top of an IC, crystal or BGA body, where the datasheet gives it (default: the template's, scaled to the body).")]
    public double? Pin1MarkDiameter { get; set; }

    /// <summary>Where the pin-1 mark's centre sits on the top, from the body centre, mm.</summary>
    [Description("Where the pin-1 mark sits on the top, its centre from the body centre in mm, in the top view in IPC zero orientation (pin 1 at the top left). Default: the corner by pin 1. For a mark the drawing shows elsewhere, as TTM Xinger's in the middle of a short side; a drawing's bottom view is mirrored (x becomes -x). lga, qfn, dfn, bga, rf-transformer and the dual-row bodies (soic, sop, sot-23, sot-flat-lead) only; the mark must lie on the top, no nearer an edge than the corner mark.")]
    public PointDefinition? Pin1MarkAt { get; set; }

    /// <summary>A bevelled pin-1 edge on a dual-row body: how far in across the top the 45\u00B0 bevel reaches.</summary>
    [Description("A bevelled pin-1 edge on a dual-row (soic, sop, sot-23 and the like) or dip body, as NXP marks SOT96-1 and Toshiba its DIP4: a 45\u00B0 bevel along the whole top edge on pin 1's side, reaching this far in across the top, in mm (JEDEC MS-012 h: 0.25-0.50). It combines with the pin-1 dot; set pin1Dot false for a bevel alone.")]
    public double? Pin1Bevel { get; set; }

    /// <summary>Whether the body has its pin-1 dot (default true).</summary>
    [Description("Whether the body has its pin-1 dot or dimple (default true): false for a body marked only by a bevel (pin1Bevel), as NXP's SO8. A power-tab body has none unless this is true (or pin1MarkDiameter is given): then a moulded dimple at the top-left corner, as LFPAK drawings show. A dip body likewise has none unless this is true (or pin1MarkDiameter is given): then a moulded dimple by pin 1 in place of the end notch (Vishay DIP-6). A sot-flat-lead body has none unless asked either: then the moulded dimple a soic has (Panasonic SSOP4).")]
    public bool? Pin1Dot { get; set; }

    /// <summary>Whether a DIP or dual-row body has a pin-1 notch in its end.</summary>
    [Description("Whether the body has a half-round pin-1 notch in the end nearer pin 1. dip: default true, or false when pin1Dot or pin1MarkDiameter gives a pin-1 dimple; set true to have both, false for neither. Dual-row bodies (soic, sop, sot-23, sot-flat-lead): default false, as Allegro's MA/LA SOIC-16W show one (with pin1Dot false to drop the corner dimple). Other bodies ignore it.")]
    public bool? Pin1Notch { get; set; }

    /// <summary>The pin-1 notch's diameter, in mm.</summary>
    [Description("The pin-1 notch's diameter, in mm (Allegro's R0.76 is 1.52). dip: default the template's; dual-row bodies: default min(1.0, 0.4 × the body's smaller side), and giving it cuts the notch unless pin1Notch is false. It must be under half the body's width across its end.")]
    public double? Pin1NotchDiameter { get; set; }

    /// <summary>The radius rounding the moulding's top perimeter, mm.</summary>
    [Description("The radius rounding the moulded body's top perimeter, in mm, for a filleted look: gull-wing bodies (soic, sop, sot-23, qfp and the like), flat-lead, qfn and dfn (a lidded one rounds its lid), dip, sod, do-214, moulded-capacitor, do-218, a moulded bga's cap and a chip-array's ceramic edges (a concave array's notched long edges stay square), an anti-vibration aluminium-electrolytic's holder posts, and a radial's bare can (its top edge). Default: the template's, in proportion to the body (at most 0.1 mm on most); square on qfn, dfn and the holder. Other bodies ignore it with a warning.")]
    public double? TopRound { get; set; }

    /// <summary>The radius of the moulding's corners seen from above, mm.</summary>
    [Description("The radius of the moulded body's corners seen from above, in mm, where the drawing rounds them: the dual-row bodies (soic, sop, sot-23, sot-flat-lead, flat-lead and the like). Default: square. Other bodies ignore it with a warning.")]
    public double? CornerRadius { get; set; }

    /// <summary>A 45-degree chamfer on all four body corners in plan, mm along each side.</summary>
    [Description("qfn and dfn only: a 45-degree chamfer on all four corners of the body in plan, this far (mm) along each side, as a punched package's corners are cut (TI RTK VQFN-20). Terminals, exposed pads and a lid must stay inside it; the corner pin-1 mark moves in to keep clear. Not with pin1Band unless the body is lidded. Other bodies ignore it with a warning.")]
    public double? CornerChamfer { get; set; }

    /// <summary>The pin-1 mark's colour as #RRGGBB.</summary>
    [Description("The pin-1 mark's colour as #RRGGBB, and the other marks printed on the top (a band): default white, or near-black on a light body.colour, so the mark shows (Mini-Circuits CD542's white body).")]
    public string? Pin1DotColour { get; set; }

    /// <summary>The pin-1 mark's shape on a chip-array body.</summary>
    [Description("The pin-1 mark printed on the body's top at pin 1's corner: dot or square. A chip-array body (Sunlord SLBL's black square) or an rf-transformer (on its top hat, or else its core) has none otherwise; pin1Dot true gives the dot. Other bodies ignore it with a warning.")]
    public Pin1MarkShape? Pin1Mark { get; set; }

    /// <summary>The terminals' plating, which colours them.</summary>
    [Description("The terminals' plating, which colours them, as the datasheet gives it: tin, gold or silver, on every body: its leads, terminals, balls, exposed pads and tabs. Default tin (matte tin), except an rf-transformer's castellations, a qfn LCC's terminals and a pin-header's posts (gold). NiPdAu and other finishes: pick the nearest colour.")]
    public TerminalFinish? TerminalFinish { get; set; }

    /// <summary>pin-header: the posts' plating where they mate, above (or in front of) the insulator.</summary>
    [Description("pin-header only: the posts' plating where they mate, above the insulator (in front of it on a right-angle header): tin, gold or silver. Default terminalFinish, or gold. Harwin plates gold where the contacts mate and tin on the tails.")]
    public TerminalFinish? MatingFinish { get; set; }

    /// <summary>pin-header: the posts' plating on the tails and feet, below (or behind) the insulator.</summary>
    [Description("pin-header only: the posts' plating on the tails, bends and surface-mount feet, below the insulator (behind it on a right-angle header): tin, gold or silver. Default terminalFinish, or gold.")]
    public TerminalFinish? TailFinish { get; set; }

    /// <summary>Which surface carries the pin-1 mark on an rf-transformer.</summary>
    [Description("rf-transformer only: the surface the pin-1 mark is on: top (the default: the top hat, or else the core), base-top (the base's top beside pin 1) or base-underside (the base's underside, as MACOM's bottom views draw it). Gives the part a mark; pin1MarkAt places it, seen from above, also underneath.")]
    public Pin1Surface? Pin1Surface { get; set; }

    /// <summary>Whether a flat no-lead or dual-row body is marked by a band at pin 1's end in place of the dot.</summary>
    [Description("A printed band across the top at pin 1's end in place of the pin-1 dot, as two-terminal no-lead diodes mark their cathode (onsemi DSN2, Comchip CDBU00340): true for a qfn or dfn body, or a dual-row (soic, sop and the like) body. Its width defaults to 0.15 of the body across that end.")]
    public bool? Pin1Band { get; set; }

    /// <summary>The pin-1 band's width in mm, where the datasheet gives it.</summary>
    [Description("The pin-1 band's width in mm (with pin1Band), where the datasheet gives it.")]
    public double? Pin1BandWidth { get; set; }

    /// <summary>The pin-1 band's offset in mm from pin 1's end of the body to its near edge.</summary>
    [Description("The pin-1 band's offset in mm (with pin1Band): from pin 1's end of the top to the band's near edge, 0 for a band printed right to the end (Comchip CDBU0240). Default the smaller of 0.1 and 0.05 of the body's length across that end.")]
    public double? Pin1BandOffset { get; set; }

    /// <summary>Wettable-flank (step-cut) terminals on a flat no-lead (qfn, dfn) body.</summary>
    [Description("Wettable-flank (step-cut) terminals on a flat no-lead (qfn, dfn) body: a step cut out of each terminal's outer end.")]
    public WettableFlank? WettableFlank { get; set; }

    /// <summary>A 45\u00B0 chamfer in mm on the corner leads of a flat no-lead body's uniform rows.</summary>
    [Description("A 45\u00B0 chamfer in mm (along each side) on the corner leads of a qfn or dfn body's uniform rows: the inner-end corner of each row's first and last terminal that faces the package corner.")]
    public double? CornerLeadChamfer { get; set; }

    /// <summary>Exposed metal on the body's top, such as a top-cooled DFN's clip (request 20261214-1030).</summary>
    [Description("Exposed metal on the body's top (a top-cooled DFN's source clip, onsemi Dual Cool): rectangles in top view, IPC zero orientation, x and y from the body centre. Each is set into the moulding in the terminals' finish. For qfn, dfn and the dual-row leaded families (soic, sop, sot-23, sot-flat-lead, flat-lead, sot-143, sot-223). On a qfn or dfn a pad may reach the body edge; on a leaded body it must stay on the flat of the top.")]
    public List<TopPadDefinition>? TopPads { get; set; }

    /// <summary>How deep the top pads are set into the moulding, in mm (default the smaller of 0.1 and A/4).</summary>
    [Description("How deep the top pads are set into the moulding, in mm (default the smaller of 0.1 and A/4). Needs topPads.")]
    public double? TopPadThickness { get; set; }

    /// <summary>How far the top pads stand above the moulding, in mm (default 0: flush).</summary>
    [Description("How far the top pads stand above the moulding, in mm (default 0: flush). The body's height becomes A plus this. Needs topPads.")]
    public double? TopPadProtrusion { get; set; }

    /// <summary>Slots cut through a power-tab's tab, as an LFPAK's mounting base has (request 20261214-1030).</summary>
    [Description("Slots cut right through a power-tab's tab (Nexperia LFPAK56: three 0.56 x 0.85 slots), for the 3D body: rectangles in top view, IPC zero orientation (leads left, tab right), x and y from the body centre. Under the body the moulding fills a slot; out of it the slot is open. Each must lie on the tab. power-tab only.")]
    public List<TabSlotDefinition>? TabSlots { get; set; }

    /// <summary>Bars joining flat leads along the body's side, as a TOLL's source comb (request 20261214-1040).</summary>
    [Description("Bars joining flat leads along the moulding's side, as a TOLL's source comb (MCC MCTL300N10Y: sources 2 to 8), for the 3D body: each joins the listed leads (two or more, on one side, with no other lead between them) in the gaps between them, reaching length out from the moulding, flush with the underside. Each lead keeps its own pad. flat-lead only.")]
    public List<LeadCombDefinition>? LeadCombs { get; set; }

    /// <summary>Whether to build the simplified body (no cosmetic rounds or markings).</summary>
    [Description("Whether to build the simplified body (no cosmetic rounds or markings).")]
    public bool Simplified { get; set; }

    /// <summary>
    /// A STEP file to embed as the 3D body in place of the family's template: a path relative to the
    /// definition file (the CLI reads it; the web service takes it as the bodyModel upload). Model it in
    /// millimetres in IPC zero orientation, with the origin at the footprint origin (the body centre),
    /// Z = 0 on the board surface and +Z up.
    /// </summary>
    [Description("A STEP file to embed as the 3D body in place of the family's template: a path relative to the definition file (the CLI reads it; the web service takes it as the bodyModel upload). Model it in millimetres in IPC zero orientation, with the origin at the footprint origin (the body centre), Z = 0 on the board surface and +Z up.")]
    public string? Model { get; set; }
}

/// <summary>A piece of exposed metal on a package's top, in top view from the body centre.</summary>
public sealed class TopPadDefinition
{
    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>Its size along X.</summary>
    [Description("Its size along X.")]
    public double Width { get; set; }

    /// <summary>Its size along Y.</summary>
    [Description("Its size along Y.")]
    public double Height { get; set; }

    /// <summary>The radius rounding its corners in plan (default 0).</summary>
    [Description("The radius rounding its corners in plan (default 0: square), under half its smaller side.")]
    public double? CornerRadius { get; set; }
}

/// <summary>A bar joining flat leads along a body's side.</summary>
public sealed class LeadCombDefinition
{
    /// <summary>The pad numbers of the leads it joins.</summary>
    [Description("The pad numbers of the leads it joins: two or more on one side, with no other lead between them.")]
    public List<string> Pins { get; set; } = [];

    /// <summary>How far it reaches, in mm: out from the moulding, or in from the slots' ends with <see cref="SlotLength"/>.</summary>
    [Description("How far it reaches, in mm: out from the moulding's side, short of the lead tips; or, with slotLength, inward from the slots' ends (default: to the leads' inner ends under the body). Required without slotLength.")]
    public double? Length { get; set; }

    /// <summary>
    /// How far the slots between the leads run in from their tips (L4 on Infineon's HSOF outline,
    /// request 20261214-1140), for a comb under the moulding.
    /// </summary>
    [Description("For a comb under the moulding (Infineon HSOF: L4): how far the slots between the leads run in from the lead tips, in mm. The leads stay separate for this length; beyond it the comb joins them, flush with the underside and covered by the moulding. Must end short of the leads' inner ends (the stand-out plus L).")]
    public double? SlotLength { get; set; }
}

/// <summary>A slot through a power-tab's tab, in top view from the body centre.</summary>
public sealed class TabSlotDefinition
{
    /// <summary>Its centre's X offset from the body centre.</summary>
    [Description("Its centre's X offset from the body centre.")]
    public double X { get; set; }

    /// <summary>Its centre's Y offset from the body centre.</summary>
    [Description("Its centre's Y offset from the body centre.")]
    public double Y { get; set; }

    /// <summary>Its size along X.</summary>
    [Description("Its size along X.")]
    public double Width { get; set; }

    /// <summary>Its size along Y.</summary>
    [Description("Its size along Y.")]
    public double Height { get; set; }

    /// <summary>The radius rounding its corners (default 0; half the smaller side for round ends).</summary>
    [Description("The radius rounding its corners (default 0: square; up to half its smaller side, for round ends).")]
    public double? CornerRadius { get; set; }
}

/// <summary>The land patterns given by the datasheet.</summary>
public sealed class LandPatternsDefinition
{
    /// <summary>The manufacturer's recommended land pattern.</summary>
    [Description("The manufacturer's recommended land pattern.")]
    public ManufacturerLandPattern? Manufacturer { get; set; }
}

/// <summary>
/// The manufacturer's recommended land pattern, in the package's IPC zero orientation (pin 1 at
/// the top left, or on the left for two-terminal parts) with the origin at the body centre. Give
/// either the uniform pad size and row spacing (pads are placed at each terminal), explicit pads,
/// or both (explicit pads replace or add to the uniform ones by number).
/// </summary>
public sealed class ManufacturerLandPattern
{
    /// <summary>Where the pattern came from ("Datasheet p.31, Recommended land pattern").</summary>
    [Description("Where the pattern came from (\"Datasheet p.31, Recommended land pattern\").")]
    public string? Source { get; set; }

    /// <summary>The pad length (across the row, along the lead).</summary>
    [Description("The pad length (across the row, along the lead).")]
    public double? PadLength { get; set; }

    /// <summary>The pad width (along the row).</summary>
    [Description("The pad width (along the row).")]
    public double? PadWidth { get; set; }

    /// <summary>The centre-to-centre distance between the left and right pad rows (C).</summary>
    [Description("The centre-to-centre distance between the left and right pad rows (C).")]
    public double? RowSpacing { get; set; }

    /// <summary>The centre-to-centre distance between the top and bottom pad rows, for quad packages (default <see cref="RowSpacing"/>).</summary>
    [Description("The centre-to-centre distance between the top and bottom pad rows, for quad packages (default RowSpacing).")]
    public double? RowSpacingY { get; set; }

    /// <summary>The shape of the uniform pads.</summary>
    [Description("The shape of the uniform pads.")]
    public PadShapeName? Shape { get; set; }

    /// <summary>The corner radius of rounded-rectangle pads as a fraction of the shorter side.</summary>
    [Description("The corner radius of rounded-rectangle pads as a fraction of the shorter side.")]
    public double? CornerRatio { get; set; }

    /// <summary>Explicit pads (replacing uniform pads of the same number).</summary>
    [Description("Explicit pads (replacing uniform pads of the same number).")]
    public List<ManufacturerPad>? Pads { get; set; }

    /// <summary>A copy with other explicit pads, for a through-hole level.</summary>
    public ManufacturerLandPattern WithPads(List<ManufacturerPad> pads)
    {
        var copy = (ManufacturerLandPattern)MemberwiseClone();
        copy.Pads = pads;
        return copy;
    }

    /// <summary>The paste on exposed pads that give no stencil: one opening over the pad (default), or the profile's windowpane array, as the IPC patterns have.</summary>
    [Description("The paste on exposed pads that give no stencil: \"pad\", one opening over the pad (default), or \"profile\", the profile's windowpane array, as the IPC patterns have. A pad with its own paste setting, mask-defined opening or pasteApertures keeps them.")]
    public ExposedPadPasteMode? ExposedPadPaste { get; set; }

    /// <summary>Separate paste apertures (for exposed pads drawn with a windowpane stencil).</summary>
    [Description("Separate paste apertures (for exposed pads drawn with a windowpane stencil).")]
    public List<PasteApertureDefinition>? PasteApertures { get; set; }

    /// <summary>
    /// Solder mask openings of their own, each over a row of pads (NXP's HVQFN reflow lands, ADI's
    /// HMC520ALC4: one opening a row, no mask web between the pads; requests 20261219-2130 and
    /// 20261221-2030). Each pad whose copper lies within an opening has its own opening closed.
    /// </summary>
    [Description("Solder mask openings of their own, each a rectangle (x, y, width, height, cornerRatio) over a row of pads, as NXP's and ADI's gang relief draws them: each pad whose copper lies within one has its own opening closed, so no mask web is left between them.")]
    public List<MaskOpeningDefinition>? MaskOpenings { get; set; }

    /// <summary>A bga's stencil openings, one a ball, of their own size and pitch.</summary>
    [Description("A bga's stencil: one opening a ball, of its own size and, where the drawing gives one, its own pitch, in place of each ball land's own paste (EPC flip-chip dies). In the drawing's frame, as the pads.")]
    public BallStencilDefinition? BallStencil { get; set; }

    /// <summary>The plated hole diameter of the uniform pads, for through-hole parts.</summary>
    [Description("The plated hole diameter of the uniform pads, for through-hole parts. Given with no padWidth, padLength or pads, it is the maker's hole alone (Omron DIP4: 0.8): the pads are that hole plus the profile's annular ring, round with pin 1 square.")]
    public double? Drill { get; set; }

    /// <summary>The shape of pin 1's uniform pad when it differs (through-hole parts often mark pin 1 with a square pad).</summary>
    [Description("The shape of pin 1's uniform pad when it differs (through-hole parts often mark pin 1 with a square pad).")]
    public PadShapeName? Pin1Shape { get; set; }

    /// <summary>The uniform pads' solder mask expansion, where the drawing gives one (default the profile's).</summary>
    [Description("The uniform pads' solder mask expansion, where the drawing gives one (ST VFBGA178: Dsm 0.470 over Dpad 0.40 is 0.035; default the profile's). An explicit pad's own maskExpansion wins.")]
    public double? MaskExpansion { get; set; }

    /// <summary>The uniform pads' paste (stencil) expansion, where the drawing gives one (default the profile's).</summary>
    [Description("The uniform pads' paste (stencil) expansion, where the drawing gives a stencil opening apart from the pad, negative for a reduced opening (ST WLCSP-68 B0JP: a 0.275 opening over Dpad 0.200 is 0.0375; default the profile's). An explicit pad's own pasteExpansion wins.")]
    public double? PasteExpansion { get; set; }

    /// <summary>Added to every explicit pad's and paste aperture's X: moves the drawing's origin (often pin 1 or a datum) to the body centre. Uniform pads sit at the package's own terminals.</summary>
    [Description("Added to every explicit pad's and paste aperture's X: moves the drawing's origin (often pin 1 or a datum) to the body centre. Uniform pads sit at the package's own terminals.")]
    public double? OffsetX { get; set; }

    /// <summary>Added to every explicit pad's and paste aperture's Y.</summary>
    [Description("Added to every explicit pad's and paste aperture's Y.")]
    public double? OffsetY { get; set; }

    /// <summary>Thermal vias: plated holes in an exposed pad, each a through-hole pad that takes the exposed pad's number.</summary>
    [Description("Thermal vias: plated holes in an exposed pad, each a through-hole pad that takes the number of the exposed pad it sits in (or its own number).")]
    public List<ViaDefinition>? Vias { get; set; }

    /// <summary>A rotation (degrees counter-clockwise) that brings the drawing into IPC zero orientation, if it was drawn turned.</summary>
    [Description("A rotation (degrees counter-clockwise) that brings the drawing into IPC zero orientation, if it was drawn turned.")]
    public double? Rotation { get; set; }
}

/// <summary>How a manufacturer land pattern pastes an exposed pad that gives no stencil.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<ExposedPadPasteMode>))]
public enum ExposedPadPasteMode
{
    /// <summary>One opening over the whole pad.</summary>
    [JsonStringEnumMemberName("pad")]
    Pad,

    /// <summary>The profile's windowpane array (as the IPC patterns).</summary>
    [JsonStringEnumMemberName("profile")]
    Profile,
}

/// <summary>A pad shape name.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PadShapeName>))]
public enum PadShapeName
{
    /// <summary>A sharp-cornered rectangle.</summary>
    [JsonStringEnumMemberName("rect")]
    Rect,

    /// <summary>A rounded rectangle.</summary>
    [JsonStringEnumMemberName("roundrect")]
    RoundRect,

    /// <summary>An obround (stadium).</summary>
    [JsonStringEnumMemberName("obround")]
    Obround,

    /// <summary>A circle.</summary>
    [JsonStringEnumMemberName("circle")]
    Circle,

    /// <summary>A custom outline, for one pad of a manufacturer land pattern (an L-shaped land): give its <c>outline</c>.</summary>
    [JsonStringEnumMemberName("polygon")]
    Polygon,

    /// <summary>
    /// Square at the outer end and rounded across the inner end (the end toward the body centre),
    /// as Skyworks draws QFN lands; drawn as a custom-shape pad.
    /// </summary>
    [JsonStringEnumMemberName("d-shaped")]
    DShaped,

    /// <summary>
    /// A regular octagon (flats across its width and height, 45° corners), as EPC draws some bump
    /// lands; drawn as a custom-shape pad.
    /// </summary>
    [JsonStringEnumMemberName("octagon")]
    Octagon,
}

/// <summary>The side of the board a surface pad, a paste aperture or a keep-out area is on.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PadSide>))]
public enum PadSide
{
    /// <summary>The top, where the part is mounted.</summary>
    [JsonStringEnumMemberName("top")]
    Top,

    /// <summary>The bottom, under the part (an edge-mount connector's lower legs).</summary>
    [JsonStringEnumMemberName("bottom")]
    Bottom,
}

/// <summary>One pad of a manufacturer land pattern.</summary>
public sealed class ManufacturerPad
{
    /// <summary>The pad number ("1", "EP").</summary>
    [Description("The pad number (\"1\", \"EP\").")]
    public string Number { get; set; } = "";

    /// <summary>Several pad numbers for one land, in place of number.</summary>
    [Description("Several pad numbers for one land, in place of number: one pad numbered with the lowest of them, carrying the land's paste, unless the profile keeps a pad per number (Diodes PowerDI5's cathode land covers its tab, 1, and its exposed pad, 4: [\"1\", \"4\"]).")]
    public List<string>? Numbers { get; set; }

    /// <summary>A copy carrying one number (a shallow copy: its lists are shared).</summary>
    public ManufacturerPad WithNumber(string number)
    {
        var copy = (ManufacturerPad)MemberwiseClone();
        copy.Number = number;
        return copy;
    }

    /// <summary>A copy with another hole and size, for a through-hole level.</summary>
    public ManufacturerPad With(double drill, double width, double height)
    {
        var copy = (ManufacturerPad)MemberwiseClone();
        copy.Drill = drill;
        copy.Width = width;
        copy.Height = height;
        return copy;
    }

    /// <summary>The centre X.</summary>
    [Description("The centre X.")]
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    [Description("The centre Y.")]
    public double Y { get; set; }

    /// <summary>The X size.</summary>
    [Description("The X size.")]
    public double Width { get; set; }

    /// <summary>The Y size.</summary>
    [Description("The Y size.")]
    public double Height { get; set; }

    /// <summary>The side of the board a surface pad is on (default top).</summary>
    [Description("The side of the board a surface pad is on: top (default) or bottom, for a part that reaches round the board's edge (an edge-mount SMA jack's lower ground legs). A bottom pad's copper, solder mask and paste are on the bottom layers; its x, y, rotation and outline are still as seen from the top, and it may share its number and place with a top pad. It takes no drill, as a drilled pad is on both sides.")]
    public PadSide? Side { get; set; }

    /// <summary>The shape (default the profile's pad shape).</summary>
    [Description("The shape (default the profile's pad shape).")]
    public PadShapeName? Shape { get; set; }

    /// <summary>For a <c>polygon</c> pad: the copper outline, its corners in order as [x, y] relative to the pad's x and y, which must lie inside it.</summary>
    [Description("For a polygon pad: the copper outline, its corners in order as [x, y] relative to the pad's x and y (the pad's anchor, which must lie inside the outline). The pad's width and height come from the outline; leave them out.")]
    public List<double[]>? Outline { get; set; }

    /// <summary>The corner ratio for rounded rectangles.</summary>
    /// <summary>Shaped corners on a rectangular pad.</summary>
    [Description("Shaped corners on a rectangular pad, in the pad's own frame before its rotation: chamfer, round or notch (a quarter circle cut out), as an exposed pad's pin-1 notch (Skyworks SKYA21003's R0.20) or rounded corners. The pad becomes a polygon; it takes no drill.")]
    public List<CornerDefinition>? Corners { get; set; }

    [Description("The corner ratio for rounded rectangles.")]
    public double? CornerRatio { get; set; }

    /// <summary>The pad rotation, degrees.</summary>
    [Description("The pad rotation, degrees.")]
    public double? Rotation { get; set; }

    /// <summary>A plated hole diameter, for a through-hole pad.</summary>
    [Description("A plated hole diameter, for a through-hole pad.")]
    public double? Drill { get; set; }

    /// <summary>A slotted hole's overall length along the pad's long side, with <see cref="Drill"/> its width.</summary>
    [Description("A slotted plated hole: its overall length along the pad's long side, round-ended, with drill its width (E-Switch EG1206, Laird CM5441's flat pins). It must be longer than drill and fit inside the pad. A tall pad is written turned 90° with its sides swapped, since Altium keeps a slot along its pad's X.")]
    public double? SlotLength { get; set; }

    /// <summary>custom: the lead through this pad's hole, its largest across, for the through-hole levels.</summary>
    [Description("custom only: the lead through this pad's plated round hole, its largest across (a round lead's diameter, a flat one's diagonal), in mm. The profile's through-hole levels size this pad's hole and copper from it in the least, nominal and most land patterns, at the maker's place and shape; package b gives it for every hole. It needs drill, and is ignored on a slot or an offset hole.")]
    public double? Lead { get; set; }

    /// <summary>custom: the terminal's foot on the board, for the IPC-7351 levels.</summary>
    [Description("custom only: the terminal's foot on the board as the drawing dimensions it, from which this pad gets its lands in the IPC-7351 least, nominal and most land patterns. Give it beside the maker's x, y, width and height, or in place of them where the maker publishes no land pattern: with no pad size on any foot, only the three levels are made. The pad is a plain surface pad: it takes no drill, rotation, corners, outline or mask opening.")]
    public FootDefinition? Foot { get; set; }

    /// <summary>A copy that is a plain land at a place and size, for an IPC level.</summary>
    public ManufacturerPad AsLand(Geometry.Rect2 land)
    {
        var copy = (ManufacturerPad)MemberwiseClone();
        (copy.X, copy.Y, copy.Width, copy.Height, copy.Foot) = (land.Centre.X, land.Centre.Y, land.Width, land.Height, null);
        return copy;
    }

    /// <summary>The hole's centre from the pad's, for a hole off the pad's centre.</summary>
    [Description("The hole's centre from the pad's centre, in the pad's own frame before its rotation, for a hole off the pad's centre: a pin-in-paste pin through its SMD pad (C&K PTS840's pins 3 and 4). It needs drill, and the hole must lie inside the pad.")]
    public PadOffsetDefinition? DrillOffset { get; set; }

    /// <summary>Whether the pad is the exposed (thermal) pad.</summary>
    [Description("Whether the pad is the exposed (thermal) pad.")]
    public bool ExposedPad { get; set; }

    /// <summary>Whether the pad has its own paste opening (false when paste apertures replace it).</summary>
    [Description("Whether the pad has its own paste opening (false when paste apertures replace it).")]
    public bool? Paste { get; set; }

    /// <summary>A paste expansion override (negative shrinks).</summary>
    [Description("A paste expansion override (negative shrinks).")]
    public double? PasteExpansion { get; set; }

    /// <summary>A solder mask expansion override.</summary>
    [Description("A solder mask expansion override.")]
    public double? MaskExpansion { get; set; }

    /// <summary>
    /// The solder mask opening's X size, for a solder-mask-defined pad whose copper is larger than
    /// its opening (TI's PowerPAD thermal land). Give it with <see cref="MaskHeight"/>.
    /// </summary>
    [Description("The solder mask opening's X size, for a solder-mask-defined pad whose copper is larger than its opening (TI's PowerPAD thermal land); give it with maskHeight. The opening is centred on the pad, and the paste covers it unless paste is false (pasteExpansion then applies to the opening).")]
    public double? MaskWidth { get; set; }

    /// <summary>The solder mask opening's Y size (with <see cref="MaskWidth"/>).</summary>
    [Description("The solder mask opening's Y size (with maskWidth).")]
    public double? MaskHeight { get; set; }

    /// <summary>
    /// A solder mask opening of its own shape, for a solder-mask-defined land whose opening is not a
    /// rectangle (EPC's PQFN lands: a comb-shaped opening over a plain copper bar; request 20261214-1010).
    /// </summary>
    [Description("A solder mask opening of its own shape, for a solder-mask-defined land whose opening is not a rectangle (EPC PQFN: a comb-shaped opening over the copper bar): its corners, each [x, y] relative to the pad's x and y, turned with the pad, within the pad's copper. The pad's own opening is closed and this one drawn on the top solder mask; the paste covers it unless paste is false. In place of maskWidth, maskHeight and maskExpansion.")]
    public List<double[]>? MaskOutline { get; set; }
}

/// <summary>An offset within a pad, in mm.</summary>
public sealed class PadOffsetDefinition
{
    /// <summary>Along the pad's X.</summary>
    [Description("Along the pad's X, mm.")]
    public double X { get; set; }

    /// <summary>Along the pad's Y.</summary>
    [Description("Along the pad's Y, mm.")]
    public double Y { get; set; }
}

/// <summary>A point, mm.</summary>
public sealed class PointDefinition
{
    /// <summary>X, mm.</summary>
    [Description("X, mm.")]
    public double X { get; set; }

    /// <summary>Y, mm.</summary>
    [Description("Y, mm.")]
    public double Y { get; set; }
}

/// <summary>A thermal via: a plated hole in an exposed pad.</summary>
public sealed class ViaDefinition
{
    /// <summary>The centre X.</summary>
    [Description("The centre X.")]
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    [Description("The centre Y.")]
    public double Y { get; set; }

    /// <summary>The finished hole diameter.</summary>
    [Description("The finished hole diameter.")]
    public double Drill { get; set; }

    /// <summary>The copper diameter round the hole (default the drill plus 0.3 mm).</summary>
    [Description("The copper diameter round the hole (default the drill plus 0.3 mm).")]
    public double? Diameter { get; set; }

    /// <summary>The pad number (default the number of the exposed pad the via sits in).</summary>
    [Description("The pad number (default the number of the exposed pad the via sits in).")]
    public string? Number { get; set; }
}

/// <summary>
/// A bga's stencil: one opening a ball, of its own size, at its own pitch (EPC's flip-chip dies:
/// 250 µm rounded squares 450 apart across and 425 along, over 200 µm lands at 400 pitch; request
/// 20261214-1010).
/// </summary>
public sealed class BallStencilDefinition
{
    /// <summary>The opening's X size.</summary>
    [Description("The opening's X size, in mm.")]
    public double Width { get; set; }

    /// <summary>The opening's Y size.</summary>
    [Description("The opening's Y size, in mm.")]
    public double Height { get; set; }

    /// <summary>Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5).</summary>
    [Description("Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5; default 0, square corners; 0.5 with width and height alike for a round opening).")]
    public double? CornerRatio { get; set; }

    /// <summary>The openings' pitch along X, when it differs from the balls'.</summary>
    [Description("The openings' centre-to-centre pitch along X, when it differs from the lands' (default the lands' own): the openings spread from the centre of the balls' extent.")]
    public double? PitchX { get; set; }

    /// <summary>The openings' pitch along Y, when it differs from the balls'.</summary>
    [Description("The openings' centre-to-centre pitch along Y, when it differs from the lands' (default the lands' own).")]
    public double? PitchY { get; set; }
}

/// <summary>A solder mask opening of its own over several pads (gang relief).</summary>
public sealed class MaskOpeningDefinition
{
    /// <summary>The centre X.</summary>
    [Description("The centre X.")]
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    [Description("The centre Y.")]
    public double Y { get; set; }

    /// <summary>The X size.</summary>
    [Description("The X size.")]
    public double Width { get; set; }

    /// <summary>The Y size.</summary>
    [Description("The Y size.")]
    public double Height { get; set; }

    /// <summary>Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5; default 0, square corners).</summary>
    [Description("Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5; default 0, square corners).")]
    public double? CornerRatio { get; set; }
}

/// <summary>A separate paste (stencil) aperture.</summary>
public sealed class PasteApertureDefinition
{
    /// <summary>The centre X.</summary>
    [Description("The centre X.")]
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    [Description("The centre Y.")]
    public double Y { get; set; }

    /// <summary>The X size.</summary>
    [Description("The X size.")]
    public double Width { get; set; }

    /// <summary>The Y size.</summary>
    [Description("The Y size.")]
    public double Height { get; set; }

    /// <summary>Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5; default 0, square corners).</summary>
    [Description("Rounds the corners: the radius as a fraction of the shorter side (0 to 0.5; default 0, square corners).")]
    public double? CornerRatio { get; set; }

    /// <summary>The aperture's shape where it is not a rectangle, its corners in order as [x, y] relative to its x and y.</summary>
    [Description("The aperture's shape where it is not a rectangle, in place of width, height and cornerRatio: its corners in order, each [x, y] relative to the aperture's x and y, which need not lie inside it. Give a curved edge as short straight segments. It may reach past the copper and over a hole, as a paste-in-hole overprint does (Samtec QSH -RT1: four quarters of a ring round each retention post).")]
    public List<double[]>? Outline { get; set; }

    /// <summary>The side of the board the aperture is on (default top).</summary>
    [Description("The side of the board the aperture is on: top (default) or bottom, for paste printed on both sides (Samtec IP5's paste-in-hole pins, a stencil of its own on each). Its x, y and outline are still as seen from the top.")]
    public PadSide? Side { get; set; }
}

/// <summary>A corner or side of the footprint in the machine frame.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pin1Position>))]
public enum Pin1Position
{
    /// <summary>Top left.</summary>
    [JsonStringEnumMemberName("top-left")]
    TopLeft,

    /// <summary>Top right.</summary>
    [JsonStringEnumMemberName("top-right")]
    TopRight,

    /// <summary>Bottom left.</summary>
    [JsonStringEnumMemberName("bottom-left")]
    BottomLeft,

    /// <summary>Bottom right.</summary>
    [JsonStringEnumMemberName("bottom-right")]
    BottomRight,

    /// <summary>The left side (two-terminal parts).</summary>
    [JsonStringEnumMemberName("left")]
    Left,

    /// <summary>The right side (two-terminal parts).</summary>
    [JsonStringEnumMemberName("right")]
    Right,

    /// <summary>The top side (two-terminal parts).</summary>
    [JsonStringEnumMemberName("top")]
    Top,

    /// <summary>The bottom side (two-terminal parts).</summary>
    [JsonStringEnumMemberName("bottom")]
    Bottom,
}

/// <summary>
/// Where pin 1 goes in the machine frame (X across the machine front, feeders loaded from the
/// front with the sprocket holes on the left), so that footprint 0° is the part as it sits in
/// its carrier. Give <see cref="Pin1"/> or <see cref="Rotation"/>.
/// </summary>
public sealed class OrientationDefinition
{
    /// <summary>The corner (or, for two-terminal parts, the side) pin 1 sits at.</summary>
    [Description("The corner (or, for two-terminal parts, the side) pin 1 sits at.")]
    public Pin1Position? Pin1 { get; set; }

    /// <summary>An explicit rotation of the IPC zero-orientation pattern, degrees counter-clockwise.</summary>
    [Description("An explicit rotation of the IPC zero-orientation pattern, degrees counter-clockwise.")]
    public double? Rotation { get; set; }
}

/// <summary>Symbol options.</summary>
public sealed class SymbolOptions
{
    /// <summary>The symbol name, overriding the profile's naming template.</summary>
    [Description("The symbol name, overriding the profile's naming template.")]
    public string? Name { get; set; }

    /// <summary>The designator prefix (default the profile's, "IC").</summary>
    [Description("The designator prefix (default the profile's, \"IC\").")]
    public string? DesignatorPrefix { get; set; }

    /// <summary>The layout ("auto", "rectangle", "opamp", "comparator", …; default "auto").</summary>
    [Description("The layout (\"auto\", \"rectangle\", \"opamp\", \"comparator\", …; default \"auto\").")]
    public string? Layout { get; set; }

    /// <summary>
    /// The logic layout's control pins on the left, top to bottom, with "|" for a blank row between
    /// two (request 20261223-0905: the owner's order for a flip-flop).
    /// </summary>
    [Description("The logic layout's control pins on the left, in order from the top, directly above the channel rows, with \"|\" for each blank row: [\"PRE\", \"|\", \"CLR\", \"|\", \"OE\", \"|\", \"CLK\"] draws a flip-flop's preset, clear, output enable and clock, the clock directly above the first data row. An entry is a pin's name, with or without its channel's number (CLK is also 1CLK and 2CLK) and whatever its overbar, or a role (clock.in). Pins the device lacks are left out with their blank row, so one list does for a whole family.")]
    public List<string>? ControlPins { get; set; }

    /// <summary>The existing footprint the symbol is used with, for a symbol-only request.</summary>
    [Description("The existing footprint the symbol is used with, for a symbol-only request.")]
    public string? Footprint { get; set; }

    /// <summary>
    /// A PcbLib holding that footprint, to check the symbol's pin numbers against its pads: a path
    /// relative to the definition file, read by the command line only. The web service takes the
    /// library as an upload and never opens paths.
    /// </summary>
    [Description("A PcbLib holding that footprint, to check the symbol's pin numbers against its pads: a path relative to the definition file, read by the command line only (the web service takes the library as an upload).")]
    public string? FootprintLibrary { get; set; }

    /// <summary>The most pins on one side of one part before the symbol is split into parts.</summary>
    [Description("The most pins on one side of one part before the symbol is split into parts.")]
    public int? MaxPinsPerSide { get; set; }

    /// <summary>The tallest a part's body may be, in mil: the automatic split keeps every part within it.</summary>
    [Description("The tallest a part's body may be, in mil (the profile's default is 3000, about what fits an A4 sheet). The automatic split puts fewer pins on a side until every part fits, counting the gaps between groups; a part still taller, as one split by hand, is reported.")]
    public double? MaxPartHeight { get; set; }

    /// <summary>The part's side of its SPI bus, which sets where its SPI pins go.</summary>
    [Description("The part's side of its SPI bus: controller (the default: every SPI pin on the right) or peripheral (a slave-only device such as a DAC: the whole port on the left in bus order, select, clock and data in as inputs and data out as an output).")]
    public SpiBusRole? Spi { get; set; }
}

/// <summary>A part's side of its SPI bus.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SpiBusRole>))]
public enum SpiBusRole
{
    /// <summary>The controller (host, master): every SPI pin on the right.</summary>
    [JsonStringEnumMemberName("controller")]
    Controller,

    /// <summary>A peripheral (slave): the whole port on the left in bus order; select, clock and data in are inputs, data out an output.</summary>
    [JsonStringEnumMemberName("peripheral")]
    Peripheral,
}

/// <summary>The surface an rf-transformer's pin-1 mark is on.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pin1Surface>))]
public enum Pin1Surface
{
    /// <summary>The top hat, or else the core.</summary>
    [JsonStringEnumMemberName("top")]
    Top,

    /// <summary>The base's top, beside pin 1.</summary>
    [JsonStringEnumMemberName("base-top")]
    BaseTop,

    /// <summary>The base's underside.</summary>
    [JsonStringEnumMemberName("base-underside")]
    BaseUnderside,
}

/// <summary>A terminal plating.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<TerminalFinish>))]
public enum TerminalFinish
{
    /// <summary>Tin (matte tin, the usual finish).</summary>
    [JsonStringEnumMemberName("tin")]
    Tin,

    /// <summary>Gold (ENIG, gold flash).</summary>
    [JsonStringEnumMemberName("gold")]
    Gold,

    /// <summary>Silver.</summary>
    [JsonStringEnumMemberName("silver")]
    Silver,
}

/// <summary>A printed pin-1 mark's shape.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<Pin1MarkShape>))]
public enum Pin1MarkShape
{
    /// <summary>A round dot.</summary>
    [JsonStringEnumMemberName("dot")]
    Dot,

    /// <summary>A square.</summary>
    [JsonStringEnumMemberName("square")]
    Square,
}

/// <summary>A moulded locating peg under a pin header's insulator, in its hole.</summary>
public sealed class PegDefinition
{
    /// <summary>The peg's diameter.</summary>
    [Description("The peg's diameter, at most the hole's.")]
    public double Diameter { get; set; }

    /// <summary>The peg's length below the insulator's underside.</summary>
    [Description("The peg's length below the insulator's underside.")]
    public double Length { get; set; }

    /// <summary>The chamfer on the peg's tip.</summary>
    [Description("The chamfer on the peg's tip (default none), under its radius and its length.")]
    public double? TipChamfer { get; set; }
}
