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
    public string SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>The outputs to generate. Each is independent: a symbol needs no package, a footprint needs no pins.</summary>
    public List<OutputKind> Outputs { get; set; } = [];

    /// <summary>What the part is.</summary>
    public PartInfo Part { get; set; } = new();

    /// <summary>The package: its family and dimensions. Required for footprint and STEP outputs.</summary>
    public PackageDefinition? Package { get; set; }

    /// <summary>The manufacturer's recommended land pattern, if the datasheet gives one.</summary>
    public LandPatternsDefinition? LandPatterns { get; set; }

    /// <summary>Where pin 1 sits in the machine frame. Required for footprint outputs.</summary>
    public OrientationDefinition? Orientation { get; set; }

    /// <summary>The pins. Required for a symbol.</summary>
    public List<PinDefinition>? Pins { get; set; }

    /// <summary>Symbol options.</summary>
    public SymbolOptions? Symbol { get; set; }

    /// <summary>Whether the definition asks for <paramref name="kind"/>.</summary>
    public bool Wants(OutputKind kind) => Outputs.Contains(kind);
}

/// <summary>What the part is.</summary>
public sealed class PartInfo
{
    /// <summary>The manufacturer ("Texas Instruments"). Optional for generic passives.</summary>
    public string? Manufacturer { get; set; }

    /// <summary>The manufacturer's part number ("TPS62840DLCR"). Optional for generic passives.</summary>
    public string? PartNumber { get; set; }

    /// <summary>A one-line description.</summary>
    public string? Description { get; set; }

    /// <summary>The library category ("Power - Switchmode", "Resistor - Chip").</summary>
    public string? Category { get; set; }

    /// <summary>The datasheet URL.</summary>
    public string? Datasheet { get; set; }

    /// <summary>Extra component parameters to write into the symbol.</summary>
    public Dictionary<string, string>? Parameters { get; set; }
}

/// <summary>The package: which family and its datasheet dimensions.</summary>
public sealed class PackageDefinition
{
    /// <summary>The package family id ("chip-resistor", "soic", "qfn", …): see the family list.</summary>
    public string Family { get; set; } = "";

    /// <summary>The manufacturer's package name ("SOT-23-6", "TSSOP-24", "0603").</summary>
    public string? Name { get; set; }

    /// <summary>The manufacturer's package code ("DBV0006A", "SOT108-1").</summary>
    public string? Code { get; set; }

    /// <summary>An explicit footprint base name, overriding the profile's naming template.</summary>
    public string? FootprintName { get; set; }

    /// <summary>The dimensions, by their JEDEC/datasheet letter (D, E, E1, e, b, L, A, …), in mm.</summary>
    public Dictionary<string, Dimension> Dims { get; set; } = new(StringComparer.Ordinal);

    /// <summary>Family parameters that are not dimensions (pin counts, lead form, kind, omitted pins).</summary>
    public Dictionary<string, JsonElement>? Params { get; set; }

    /// <summary>The 3D body's appearance overrides.</summary>
    public BodyOptions? Body { get; set; }
}

/// <summary>Overrides for how the 3D body looks.</summary>
public sealed class BodyOptions
{
    /// <summary>The moulding colour as #RRGGBB.</summary>
    public string? Colour { get; set; }

    /// <summary>Whether to build the simplified body (no cosmetic rounds or markings).</summary>
    public bool Simplified { get; set; }
}

/// <summary>The land patterns given by the datasheet.</summary>
public sealed class LandPatternsDefinition
{
    /// <summary>The manufacturer's recommended land pattern.</summary>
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
    public string? Source { get; set; }

    /// <summary>The pad length (across the row, along the lead).</summary>
    public double? PadLength { get; set; }

    /// <summary>The pad width (along the row).</summary>
    public double? PadWidth { get; set; }

    /// <summary>The centre-to-centre distance between the left and right pad rows (C).</summary>
    public double? RowSpacing { get; set; }

    /// <summary>The centre-to-centre distance between the top and bottom pad rows, for quad packages (default <see cref="RowSpacing"/>).</summary>
    public double? RowSpacingY { get; set; }

    /// <summary>The shape of the uniform pads.</summary>
    public PadShapeName? Shape { get; set; }

    /// <summary>The corner radius of rounded-rectangle pads as a fraction of the shorter side.</summary>
    public double? CornerRatio { get; set; }

    /// <summary>Explicit pads (replacing uniform pads of the same number).</summary>
    public List<ManufacturerPad>? Pads { get; set; }

    /// <summary>Separate paste apertures (for exposed pads drawn with a windowpane stencil).</summary>
    public List<PasteApertureDefinition>? PasteApertures { get; set; }

    /// <summary>A rotation (degrees counter-clockwise) that brings the drawing into IPC zero orientation, if it was drawn turned.</summary>
    public double? Rotation { get; set; }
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
}

/// <summary>One pad of a manufacturer land pattern.</summary>
public sealed class ManufacturerPad
{
    /// <summary>The pad number ("1", "EP").</summary>
    public string Number { get; set; } = "";

    /// <summary>The centre X.</summary>
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    public double Y { get; set; }

    /// <summary>The X size.</summary>
    public double Width { get; set; }

    /// <summary>The Y size.</summary>
    public double Height { get; set; }

    /// <summary>The shape (default the profile's pad shape).</summary>
    public PadShapeName? Shape { get; set; }

    /// <summary>The corner ratio for rounded rectangles.</summary>
    public double? CornerRatio { get; set; }

    /// <summary>The pad rotation, degrees.</summary>
    public double? Rotation { get; set; }

    /// <summary>A plated hole diameter, for a through-hole pad.</summary>
    public double? Drill { get; set; }

    /// <summary>Whether the pad is the exposed (thermal) pad.</summary>
    public bool ExposedPad { get; set; }

    /// <summary>Whether the pad has its own paste opening (false when paste apertures replace it).</summary>
    public bool? Paste { get; set; }

    /// <summary>A paste expansion override (negative shrinks).</summary>
    public double? PasteExpansion { get; set; }

    /// <summary>A solder mask expansion override.</summary>
    public double? MaskExpansion { get; set; }
}

/// <summary>A separate paste (stencil) aperture.</summary>
public sealed class PasteApertureDefinition
{
    /// <summary>The centre X.</summary>
    public double X { get; set; }

    /// <summary>The centre Y.</summary>
    public double Y { get; set; }

    /// <summary>The X size.</summary>
    public double Width { get; set; }

    /// <summary>The Y size.</summary>
    public double Height { get; set; }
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
    public Pin1Position? Pin1 { get; set; }

    /// <summary>An explicit rotation of the IPC zero-orientation pattern, degrees counter-clockwise.</summary>
    public double? Rotation { get; set; }
}

/// <summary>Symbol options.</summary>
public sealed class SymbolOptions
{
    /// <summary>The symbol name, overriding the profile's naming template.</summary>
    public string? Name { get; set; }

    /// <summary>The designator prefix ("U", "Q", "D"; default "U").</summary>
    public string? DesignatorPrefix { get; set; }

    /// <summary>The layout ("auto", "rectangle", "opamp", "comparator", …; default "auto").</summary>
    public string? Layout { get; set; }

    /// <summary>The existing footprint the symbol is used with, for a symbol-only request.</summary>
    public string? Footprint { get; set; }

    /// <summary>A PcbLib holding that footprint, to check the symbol's pin numbers against its pads.</summary>
    public string? FootprintLibrary { get; set; }

    /// <summary>The most pins on one side of one part before the symbol is split into parts.</summary>
    public int? MaxPinsPerSide { get; set; }
}
