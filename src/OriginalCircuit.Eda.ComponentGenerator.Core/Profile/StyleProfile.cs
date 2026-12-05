using System.Text.Json;
using System.Text.Json.Serialization;
using OriginalCircuit.Eda.ComponentGenerator.Model;

namespace OriginalCircuit.Eda.ComponentGenerator.Profile;

/// <summary>
/// Every drawing decision the generators make that is a house style rather than a fact about the
/// part: footprint graphics, IPC tolerances, symbol geometry, naming and layer assignments. The
/// defaults here are the Celestial Altium Library v3 profile; a JSON profile file overrides any
/// of them. Changing the profile and regenerating keeps a whole library consistent.
/// </summary>
public sealed class StyleProfile
{
    /// <summary>The profile's name.</summary>
    public string Name { get; set; } = "Celestial v3";

    /// <summary>The profile's version, recorded in every manifest.</summary>
    public string Version { get; set; } = "1";

    /// <summary>Footprint style.</summary>
    public FootprintStyle Footprint { get; set; } = new();

    /// <summary>Symbol style.</summary>
    public SymbolStyle Symbol { get; set; } = new();

    /// <summary>Naming.</summary>
    public NamingStyle Naming { get; set; } = new();

    /// <summary>Altium layer assignments.</summary>
    public AltiumStyle Altium { get; set; } = new();

    /// <summary>A new Celestial v3 profile (the built-in defaults).</summary>
    public static StyleProfile Default => new();

    /// <summary>The serializer options for profile files.</summary>
    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    /// <summary>Reads a profile file; settings it omits keep their defaults.</summary>
    public static StyleProfile Parse(string json) =>
        JsonSerializer.Deserialize<StyleProfile>(json, JsonOptions) ?? new StyleProfile();

    /// <summary>Writes the profile as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

/// <summary>Footprint style.</summary>
public sealed class FootprintStyle
{
    /// <summary>The IPC-7351 data set used for fillet goals ("ipc-7351-2005").</summary>
    public string IpcDataSet { get; set; } = "ipc-7351-2005";

    /// <summary>F: the board fabrication (land pattern) tolerance (IPC-7351 §3.1.4 worked example: 0.1).</summary>
    public double FabricationTolerance { get; set; } = 0.10;

    /// <summary>P: the placement accuracy, diameter of true position (IPC-7351 §3.1.4 worked example: 0.05).</summary>
    public double PlacementTolerance { get; set; } = 0.05;

    /// <summary>The shape of generated pads.</summary>
    public PadShape PadShape { get; set; } = PadShape.RoundedRectangle;

    /// <summary>For rounded rectangles: the corner radius as a fraction of the shorter side.</summary>
    public double PadCornerRatio { get; set; } = 0.25;

    /// <summary>The largest corner radius, so big pads are not rounded excessively.</summary>
    public double PadMaxCornerRadius { get; set; } = 0.25;

    /// <summary>The smallest copper gap between neighbouring pads; pad widths are reduced to keep it.</summary>
    public double MinPadSpacing { get; set; } = 0.20;

    /// <summary>The smallest copper gap between lead pads and an exposed pad.</summary>
    public double MinExposedPadSpacing { get; set; } = 0.20;

    /// <summary>Silkscreen line width.</summary>
    public double SilkscreenLineWidth { get; set; } = 0.15;

    /// <summary>The clearance from silkscreen to pad copper (allowing for the solder mask opening).</summary>
    public double SilkscreenToPadClearance { get; set; } = 0.20;

    /// <summary>The shortest silkscreen segment worth drawing; shorter pieces are dropped.</summary>
    public double SilkscreenMinSegment { get; set; } = 0.20;

    /// <summary>The silkscreen pin-1 dot's diameter.</summary>
    public double SilkscreenPin1DotDiameter { get; set; } = 0.40;

    /// <summary>Assembly layer line width.</summary>
    public double AssemblyLineWidth { get; set; } = 0.10;

    /// <summary>The assembly layer pin-1 chamfer, as a fraction of the shorter body side (capped by <see cref="AssemblyPin1ChamferMax"/>).</summary>
    public double AssemblyPin1ChamferRatio { get; set; } = 0.25;

    /// <summary>The largest assembly pin-1 chamfer.</summary>
    public double AssemblyPin1ChamferMax { get; set; } = 1.0;

    /// <summary>The largest reference designator height on the assembly layer.</summary>
    public double AssemblyTextMaxHeight { get; set; } = 1.0;

    /// <summary>The smallest reference designator height on the assembly layer.</summary>
    public double AssemblyTextMinHeight { get; set; } = 0.30;

    /// <summary>The assembly text stroke width as a fraction of its height.</summary>
    public double AssemblyTextStrokeRatio { get; set; } = 0.15;

    /// <summary>Courtyard line width.</summary>
    public double CourtyardLineWidth { get; set; } = 0.05;

    /// <summary>The grid the courtyard's edges are moved out to.</summary>
    public double CourtyardGrid { get; set; } = 0.05;

    /// <summary>Component outline line width.</summary>
    public double ComponentOutlineLineWidth { get; set; } = 0.05;

    /// <summary>Component centre mark line width.</summary>
    public double CentroidLineWidth { get; set; } = 0.05;

    /// <summary>The component centre cross's largest half-length.</summary>
    public double CentroidMaxHalfLength { get; set; } = 0.50;

    /// <summary>The fraction of an exposed pad's area covered by paste.</summary>
    public double ExposedPadPasteCoverage { get; set; } = 0.50;

    /// <summary>The largest paste aperture side before an exposed pad's paste is split into a grid.</summary>
    public double ExposedPadPasteMaxAperture { get; set; } = 1.20;

    /// <summary>The 3D body colour used when the model is not shown, 0xRRGGBB.</summary>
    public int BodyColour { get; set; } = 0x404040;
}

/// <summary>Symbol style. Fonts and colours are Altium's own; only geometry and placement live here.</summary>
public sealed class SymbolStyle
{
    /// <summary>The symbol grid in mils.</summary>
    public int GridMils { get; set; } = 100;

    /// <summary>The pin length in mils.</summary>
    public int PinLengthMils { get; set; } = 300;

    /// <summary>The pin pitch in grid units.</summary>
    public int PinPitchGrids { get; set; } = 1;

    /// <summary>The default designator prefix for ICs.</summary>
    public string DefaultDesignatorPrefix { get; set; } = "IC";

    /// <summary>The comment field's value.</summary>
    public string Comment { get; set; } = "=Part Number";

    /// <summary>How pin electrical types are set: "passive" (every pin passive, as v2) or "role" (from each pin's role).</summary>
    public string PinElectricalTypes { get; set; } = "passive";

    /// <summary>The most pins on one side of one part before a symbol is split into parts.</summary>
    public int MaxPinsPerSide { get; set; } = 30;

    /// <summary>The smallest body width in grid units.</summary>
    public int MinBodyWidthGrids { get; set; } = 6;

    /// <summary>Approximate width of one name character in mils, for sizing the body (Altium's default 10 pt font).</summary>
    public double CharacterWidthMils { get; set; } = 60;
}

/// <summary>Naming.</summary>
public sealed class NamingStyle
{
    /// <summary>The footprint base name template: {mfr}, {name}, {code}, {partNumber}.</summary>
    public string FootprintTemplate { get; set; } = "{mfr} {name} {code}";

    /// <summary>The symbol name template: {mfr}, {partNumber}, {name}, {code}.</summary>
    public string SymbolTemplate { get; set; } = "{mfr} {partNumber} {name}";

    /// <summary>The suffix appended to the footprint base name for each variant.</summary>
    public Dictionary<string, string> VariantSuffixes { get; set; } = new(StringComparer.Ordinal)
    {
        ["mfr"] = "",
        ["ipc-l"] = " - IPC L",
        ["ipc-n"] = " - IPC N",
        ["ipc-m"] = " - IPC M",
    };

    /// <summary>The PcbLib file name template: {category}, {footprint}.</summary>
    public string PcbLibFileTemplate { get; set; } = "PCB - {CATEGORY} - {footprint}.PcbLib";

    /// <summary>The SchLib file name template: {category}, {symbol}.</summary>
    public string SchLibFileTemplate { get; set; } = "SCH - {CATEGORY} - {symbol}.SchLib";

    /// <summary>The STEP file name template: {footprint}.</summary>
    public string StepFileTemplate { get; set; } = "{footprint}.step";

    /// <summary>How manufacturer names are written in names ("Texas Instruments" → "TI"); others are upper-cased.</summary>
    public Dictionary<string, string> Manufacturers { get; set; } = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Texas Instruments"] = "TI",
        ["STMicroelectronics"] = "ST MICROELECTRONICS",
        ["Analog Devices"] = "ANALOG DEVICES",
        ["Microchip Technology"] = "MICROCHIP",
        ["NXP Semiconductors"] = "NXP",
        ["Diodes Incorporated"] = "DIODES INC",
        ["ON Semiconductor"] = "ONSEMI",
        ["onsemi"] = "ONSEMI",
        ["Infineon Technologies"] = "INFINEON",
        ["Renesas Electronics"] = "RENESAS",
        ["Monolithic Power Systems"] = "MPS",
        ["Alpha & Omega Semiconductor"] = "AOS",
        ["Alpha and Omega Semiconductor"] = "AOS",
    };
}

/// <summary>Altium layer assignments: each component layer pair's mechanical layer numbers (top, bottom).</summary>
public sealed class AltiumStyle
{
    /// <summary>The 3D Body pair.</summary>
    public int[] Body3D { get; set; } = [1, 2];

    /// <summary>The Component Center pair.</summary>
    public int[] ComponentCenter { get; set; } = [3, 4];

    /// <summary>The Component Outline pair.</summary>
    public int[] ComponentOutline { get; set; } = [5, 6];

    /// <summary>The Assembly pair.</summary>
    public int[] Assembly { get; set; } = [13, 14];

    /// <summary>The Courtyard pair.</summary>
    public int[] Courtyard { get; set; } = [15, 16];
}
