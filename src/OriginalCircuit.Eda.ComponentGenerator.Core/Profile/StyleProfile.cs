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
    public string Version { get; set; } = "115";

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
    /// <exception cref="JsonException">The text is not a valid profile.</exception>
    public static StyleProfile Parse(string json)
    {
        StyleProfile profile = JsonSerializer.Deserialize<StyleProfile>(json, JsonOptions) ?? new StyleProfile();
        if (profile.Footprint?.PadShape == PadShape.Polygon)
        {
            throw new JsonException("footprint.padShape: polygon is the shape of one manufacturer pad with its own outline, not a default for generated pads.");
        }

        return profile;
    }

    /// <summary>Writes the profile as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

/// <summary>
/// One through-hole density level: how its holes and pads are sized from the lead, and its
/// courtyard. Values come with their source (a document, revision and page).
/// </summary>
public sealed class ThroughHoleLevel
{
    /// <summary>The level: least, nominal or most.</summary>
    public string Level { get; set; } = "";

    /// <summary>The hole over the lead's largest size (a round lead's diameter, a flat one's diagonal), in mm.</summary>
    public double HoleAllowance { get; set; }

    /// <summary>The annular ring: the pad is the hole plus this on each side, in mm.</summary>
    public double AnnularRing { get; set; }

    /// <summary>The least ring along a pitch where round pads are narrowed into obrounds to keep the pad spacing (default the profile's ThroughHoleMinAnnularRing).</summary>
    public double? MinAnnularRing { get; set; }

    /// <summary>The courtyard's excess around the pads and body, in mm.</summary>
    public double Courtyard { get; set; }

    /// <summary>The step holes and pads are rounded up to, in mm (default the profile's ThroughHoleGrid).</summary>
    public double? Grid { get; set; }

    /// <summary>Where the values come from: document, revision and page.</summary>
    public string Source { get; set; } = "";
}

/// <summary>Footprint style.</summary>
public sealed class FootprintStyle
{
    /// <summary>A shallow copy, for a style changed for one part (its lists are shared).</summary>
    public FootprintStyle Copy() => (FootprintStyle)MemberwiseClone();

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

    /// <summary>
    /// Whether a polarised capacitor's pads are named A (pin 1, positive) and K (pin 2, negative), as
    /// a diode's, when the definition gives no pinout and its pins, if any, are A and K. The
    /// footprint keeps the package's shared name, without an AK suffix.
    /// </summary>
    public bool AnodeCathodeCapacitorPads { get; set; } = true;

    /// <summary>
    /// Whether pin numbers that share one piece of copper (a manufacturer land's numbers, a fused
    /// terminal, an exposed pad with the leads it joins) become one pad, numbered with the lowest of
    /// them, the symbol having one pin for it. Otherwise each number keeps its own pad, stacked on the
    /// land.
    /// </summary>
    public bool OnePadPerLand { get; set; } = true;

    /// <summary>
    /// The courtyard excess for area arrays (BGA) at each density level [least, nominal, most]. IPC-7351
    /// (2005) gives none for area arrays; these are the other tables' values, and v2's BGA footprints
    /// use 0.25 (nominal).
    /// </summary>
    public double[] AreaArrayCourtyard { get; set; } = [0.10, 0.25, 0.50];

    /// <summary>
    /// The courtyard excess round the manufacturer's land pattern: its distance from every pad's
    /// bounding box and from the body (the largest body). Not moved out to the courtyard grid.
    /// </summary>
    public double ManufacturerCourtyard { get; set; } = 0.20;

    /// <summary>
    /// The house through-hole rule's hole allowance (not IPC: IPC-7351 covers surface mount only):
    /// a hole is the lead tail's diagonal (its maximum b and c) plus this, rounded up to
    /// <see cref="ThroughHoleGrid"/> (a round lead: its diameter). Used where a through-hole family has no manufacturer pattern (dip, radial, axial).
    /// </summary>
    public double ThroughHoleAllowance { get; set; } = 0.30;

    /// <summary>The house through-hole rule's annular ring: a pad is its hole plus this on each side, rounded up to <see cref="ThroughHoleGrid"/>.</summary>
    public double ThroughHoleAnnularRing { get; set; } = 0.35;

    /// <summary>
    /// The least annular ring the house through-hole rule leaves along the pitch where it narrows
    /// round pads into obrounds to keep <see cref="MinPadSpacing"/> between close leads (a
    /// profile value, not IPC; the ring across the pitch stays <see cref="ThroughHoleAnnularRing"/>).
    /// </summary>
    public double ThroughHoleMinAnnularRing { get; set; } = 0.15;

    /// <summary>The step the house through-hole rule rounds holes and pads up to.</summary>
    public double ThroughHoleGrid { get; set; } = 0.05;

    /// <summary>
    /// The through-hole density levels (request 20261217-1400: through-hole parts get least,
    /// nominal and most land patterns, as surface-mount parts do, beside the maker's). Three
    /// entries, least first; each sizes holes and pads as the house rule does, with its own
    /// allowance, ring and courtyard. Null for one land pattern (the maker's, or the house rule's).
    /// <para>
    /// The built-in table is the one the owner chose (request 20261222-0330), from the PCB-3D.com
    /// tutorial "How to calculate PTH hole and pad diameter sizes according to IPC-7251, IPC-2222
    /// and IPC-2221 standards?" (https://www.pcb-3d.com/wordpress/tutorials/how-to-calculate-pth-hole-and-pad-diameter-sizes-according-to-ipc-7251-ipc-2222-and-ipc-2221-standards/,
    /// retrieved 2026-12-22; read and checked against its worked example). The project has no copy
    /// of IPC-7251, IPC-2221 or IPC-2222, so these are not verified against the standards:
    /// <list type="bullet">
    /// <item>Hole = the lead's largest size + 0.25 (Level A, most) / 0.20 (B, nominal) / 0.15 (C,
    /// least), which the page attributes to IPC-2222.</item>
    /// <item>Pad = hole + 2 × 0.05 minimum annular ring + 0.60 / 0.50 / 0.40 fabrication allowance
    /// (the page cites IPC-2221): a ring of 0.35 / 0.30 / 0.25 each side. Its worked example, a
    /// 0.55 lead, gives holes 0.80 / 0.75 / 0.70 and pads 1.50 / 1.35 / 1.20, as these do.</item>
    /// <item>The page gives no courtyard, rounding or flat-lead rule. The courtyard is IPC-7351's
    /// surface-mount excess for the level (0.5 / 0.25 / 0.1), rounding stays the profile's 0.05 grid,
    /// and a flat lead's size is its diagonal, as the owner chose.</item>
    /// </list>
    /// </para>
    /// </summary>
    public List<ThroughHoleLevel>? ThroughHoleLevels { get; set; } = DefaultThroughHoleLevels();

    private const string ThroughHoleSource = "PCB-3D.com PTH hole and pad tutorial (IPC-2222 hole allowance, IPC-2221 fabrication allowance; not verified against the standards), retrieved 2026-12-22; courtyard IPC-7351 level excess";

    private static List<ThroughHoleLevel> DefaultThroughHoleLevels() =>
    [
        new() { Level = "least", HoleAllowance = 0.15, AnnularRing = 0.25, MinAnnularRing = 0.05, Courtyard = 0.10, Source = "Level C: " + ThroughHoleSource },
        new() { Level = "nominal", HoleAllowance = 0.20, AnnularRing = 0.30, MinAnnularRing = 0.05, Courtyard = 0.25, Source = "Level B: " + ThroughHoleSource },
        new() { Level = "most", HoleAllowance = 0.25, AnnularRing = 0.35, MinAnnularRing = 0.05, Courtyard = 0.50, Source = "Level A: " + ThroughHoleSource },
    ];

    /// <summary>The smallest copper gap between lead pads and an exposed pad.</summary>
    public double MinExposedPadSpacing { get; set; } = 0.20;

    /// <summary>
    /// The narrowest an exposed pad's tab land may be cut to, to keep <see cref="MinExposedPadSpacing"/>
    /// from the lead lands, before it is left off: a strip of copper narrower than this holds no joint
    /// (a profile value, not IPC; request 20261217-0400).
    /// </summary>
    public double MinTabLandWidth { get; set; } = 0.10;

    /// <summary>Silkscreen line width.</summary>
    public double SilkscreenLineWidth { get; set; } = 0.15;

    /// <summary>The clearance from silkscreen to pad copper (allowing for the solder mask opening).</summary>
    public double SilkscreenToPadClearance { get; set; } = 0.20;

    /// <summary>
    /// The clearance from silkscreen to pad copper on the smallest parts, those whose body is no
    /// longer than <see cref="SilkscreenSmallPartMaxLength"/> (EIA 0402 and smaller): the house
    /// rule keeps their silkscreen within 0.10 mm of the pads.
    /// </summary>
    public double SilkscreenSmallPartPadClearance { get; set; } = 0.10;

    /// <summary>
    /// The longest body (its longer side, nominal) that takes <see cref="SilkscreenSmallPartPadClearance"/>:
    /// 1.10 takes an EIA 0402 (1.0 long, up to 1.1 on some drawings) and smaller, but not an 0603
    /// (1.6; request 20261213-0900).
    /// </summary>
    public double SilkscreenSmallPartMaxLength { get; set; } = 1.10;

    /// <summary>
    /// The two-terminal families whose silkscreen bars along the body's long edges sit at the pad
    /// clearance from the pads when the body edge is further out (a pattern narrower than the
    /// body), rather than on the body edge: the house rule for chip resistors and MLCCs.
    /// </summary>
    public List<string> SilkscreenPadGapFamilies { get; set; } = ["chip-resistor", "chip-capacitor"];

    /// <summary>
    /// The families whose courtyard takes in the silkscreen as well as the body and pads: a PLCC LED's
    /// pads run past its body's ends, so the cathode bar beyond the cathode pad would otherwise lie
    /// outside the courtyard (request 20261214-0230).
    /// </summary>
    public List<string> CourtyardSilkscreenFamilies { get; set; } = ["plcc-led"];

    /// <summary>
    /// How far inside the body <see cref="SilkscreenPadGapFamilies"/>' bars may move to sit at the pad
    /// clearance. A body edge further out than that (a large part on a much narrower pattern, as a
    /// high-voltage 1808) keeps its bars on the body, which they then follow.
    /// </summary>
    public double SilkscreenPadGapMaxInset { get; set; } = 0.30;

    /// <summary>The shortest silkscreen segment worth drawing; shorter pieces are dropped.</summary>
    public double SilkscreenMinSegment { get; set; } = 0.20;

    /// <summary>
    /// How far a body-outline edge the pads all but cover may move out to clear them (a small
    /// no-lead part's edges, under its corner pads and exposed pad). An edge that would have to
    /// move further, past a row of lead toes, is left off.
    /// </summary>
    public double SilkscreenMaxOutlineShift { get; set; } = 0.30;

    /// <summary>The silkscreen polarity bar's width: the bold line across the pin-1 end of a polarised two-terminal part.</summary>
    public double SilkscreenPolarityLineWidth { get; set; } = 0.40;

    /// <summary>The silkscreen pin-1 dot's diameter: outside the body, beyond pin 1's pad.</summary>
    public double SilkscreenPin1DotDiameter { get; set; } = 0.40;

    /// <summary>
    /// The shallowest cathode segment worth drawing on a polarised round body (a radial can): the
    /// filled segment between the body circle and a chord just clear of the cathode pad. Shallower,
    /// the pin-1 dot marks the part instead (request 20261212-2330).
    /// </summary>
    public double SilkscreenCathodeSegmentMinDepth { get; set; } = 0.30;

    /// <summary>
    /// The largest leg of the filled pin-1 chamfer: a right triangle under the body, hanging from
    /// the body outline at the pin-1 corner (as the v2 library draws it), so a neighbouring part
    /// cannot hide the mark. It is also at most <see cref="SilkscreenPin1ChamferBodyFraction"/> of
    /// the body's smaller side, and shrinks to clear the pads.
    /// </summary>
    public double SilkscreenPin1ChamferSize { get; set; } = 1.25;

    /// <summary>The pin-1 chamfer's largest leg as a share of the body's smaller side.</summary>
    public double SilkscreenPin1ChamferBodyFraction { get; set; } = 0.40;

    /// <summary>The smallest pin-1 chamfer drawn; where none fits under the body, only the dot marks pin 1.</summary>
    public double SilkscreenPin1ChamferMinSize { get; set; } = 0.30;

    /// <summary>Assembly layer line width.</summary>
    public double AssemblyLineWidth { get; set; } = 0.10;

    /// <summary>The assembly layer pin-1 chamfer, as a fraction of the shorter body side (capped by <see cref="AssemblyPin1ChamferMax"/>).</summary>
    public double AssemblyPin1ChamferRatio { get; set; } = 0.25;

    /// <summary>The largest assembly pin-1 chamfer.</summary>
    public double AssemblyPin1ChamferMax { get; set; } = 1.0;

    /// <summary>The largest reference designator height (on the designator layer, inside the body).</summary>
    public double AssemblyTextMaxHeight { get; set; } = 1.0;

    /// <summary>The smallest reference designator height.</summary>
    public double AssemblyTextMinHeight { get; set; } = 0.30;

    /// <summary>The reference designator's stroke width as a fraction of its height.</summary>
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

    /// <summary>
    /// The tallest a part's body may be, in mils, gaps between groups included: about what fits an A4
    /// sheet. The automatic split puts fewer pins on a side until every part fits.
    /// </summary>
    public double MaxPartHeightMils { get; set; } = 3000;

    /// <summary>The smallest body width in grid units.</summary>
    public int MinBodyWidthGrids { get; set; } = 6;

    /// <summary>The pin name font size in points (Altium's default schematic font, Times New Roman 10).</summary>
    public double FontSizePoints { get; set; } = 10;

    /// <summary>The em width in mils of one point of font size: Altium draws a 10 pt schematic font about 100 mil high.</summary>
    public double FontEmMilsPerPoint { get; set; } = 10;

    /// <summary>The space Altium leaves between a pin and its name inside the body, in mils.</summary>
    public double NameMarginMils { get; set; } = 50;

    /// <summary>The least space between the names on opposite sides, in mils.</summary>
    public double CentreGapMils { get; set; } = 100;

    /// <summary>The body width is a multiple of this many grid units (2 keeps a body centred on the origin on grid).</summary>
    public int BodyWidthStepGrids { get; set; } = 2;

    /// <summary>Empty grid units between the body's top or bottom edge and the nearest pin.</summary>
    public int BodyMarginGrids { get; set; } = 1;

    /// <summary>Empty pin slots between groups of pins (zones, roles, ports) on a side.</summary>
    public int GroupGapSlots { get; set; } = 1;

    /// <summary>
    /// Empty pin slots between a regulator's bootstrap pin and the switch node below it, so the
    /// bootstrap capacitor fits across the two pins.
    /// </summary>
    public int BootSwitchGapSlots { get; set; } = 1;

    /// <summary>
    /// Empty pin slots below a regulator's switch node before the next pin (normally the feedback),
    /// room for the inductor and the parts that join the switch node.
    /// </summary>
    public int SwitchGapSlots { get; set; } = 2;

    /// <summary>
    /// Whether a pin's alternate functions are written into its name ("PA0/ADC1_IN0/TIM2_CH1", as v2)
    /// as well as its Functions property. Off in v3: the name holds the name only, and each
    /// alternate function is one entry in Functions.
    /// </summary>
    public bool AlternateFunctionsInName { get; set; }

    /// <summary>The separator between a pin's name and its alternate functions.</summary>
    public string AlternateFunctionSeparator { get; set; } = "/";

    /// <summary>The least confidence at which the classifier's role for an unassigned pin is used.</summary>
    public double ClassifierMinConfidence { get; set; } = 0.6;
}

/// <summary>Naming.</summary>
public sealed class NamingStyle
{
    /// <summary>The footprint base name template: {mfr}, {name}, {code}, {partNumber}, {pinout} (the pads' designators in position order, when the package names them).</summary>
    public string FootprintTemplate { get; set; } = "{mfr} {name} {code} {pinout}";

    /// <summary>The symbol name template: {mfr}, {partNumber}, {name}, {code}.</summary>
    public string SymbolTemplate { get; set; } = "{mfr} {partNumber} {name}";

    /// <summary>
    /// Whether names write a package code in its short form: leading zeros dropped from each
    /// number of four or more digits after a separator (POD-00000098 is POD-98), so the name fits the 31 characters Altium
    /// keeps. A definition keeps its code as given with package.codeVerbatim.
    /// </summary>
    public bool ShortenCodes { get; set; } = true;

    /// <summary>
    /// The suffix appended to the footprint base name for each variant: the IPC-7351 naming
    /// convention's density letter (L least, N nominal, M most) after a hyphen, short so the name
    /// fits the 31 characters Altium keeps. The manufacturer pattern has none.
    /// </summary>
    public Dictionary<string, string> VariantSuffixes { get; set; } = new(StringComparer.Ordinal)
    {
        ["mfr"] = "",
        ["ipc-l"] = "-L",
        ["ipc-n"] = "-N",
        ["ipc-m"] = "-M",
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
        ["Analog Devices Inc."] = "ANALOG DEVICES",
        ["Analog Devices, Inc."] = "ANALOG DEVICES",
        ["Analog Devices Inc"] = "ANALOG DEVICES",
        ["Microchip Technology"] = "MICROCHIP",
        ["NXP Semiconductors"] = "NXP",
        ["Diodes Incorporated"] = "DIODES INC",
        ["Diodes Inc"] = "DIODES INC",
        ["Diodes Inc."] = "DIODES INC",
        ["ON Semiconductor"] = "ONSEMI",
        ["onsemi"] = "ONSEMI",
        ["Infineon Technologies"] = "INFINEON",
        ["Renesas Electronics"] = "RENESAS",
        ["Monolithic Power Systems"] = "MPS",
        ["Alpha & Omega Semiconductor"] = "AOS",
        ["Alpha and Omega Semiconductor"] = "AOS",
        ["Würth Elektronik"] = "WURTH",
        ["Wurth Elektronik"] = "WURTH",
        ["MaxLinear"] = "MAXLINEAR",
        ["Toshiba Semiconductor and Storage"] = "TOSHIBA",
        ["Toshiba"] = "TOSHIBA",
        ["IXYS Integrated Circuits Division"] = "IXYS",
        ["IXYS"] = "IXYS",
        ["Rohm Semiconductor"] = "ROHM",
        ["Taiwan Semiconductor"] = "TSC",
        ["Nisshinbo Micro Devices Inc."] = "NISSHINBO",
        ["Nisshinbo Micro Devices"] = "NISSHINBO",
        ["Nisshinbo"] = "NISSHINBO",
        ["Torex Semiconductor Ltd"] = "TOREX",
        ["Torex Semiconductor"] = "TOREX",
        ["Torex"] = "TOREX",
        ["KOA Speer Electronics, Inc."] = "KOA",
        ["KOA Speer Electronics"] = "KOA",
        ["KOA"] = "KOA",
        ["KYOCERA AVX"] = "KYOCERA AVX",
        ["Bourns"] = "BOURNS",
        ["CTS Resistor Products"] = "CTS",
        ["CTS Corporation"] = "CTS",
        ["CTS"] = "CTS",
        ["AIDE CAPACITOR"] = "AIDE",
        ["AIDE"] = "AIDE",
        ["Fujie Electric"] = "FUJIE ELECTRIC",
        ["TTM Technologies"] = "TTM",
        ["TTM"] = "TTM",
        ["Winbond Electronics"] = "WINBOND",
        ["Winbond"] = "WINBOND",
        ["Allegro MicroSystems"] = "ALLEGRO",
        ["Allegro"] = "ALLEGRO",
        ["GigaDevice Semiconductor"] = "GIGADEVICE",
        ["GigaDevice"] = "GIGADEVICE",
        ["Integrated Silicon Solution"] = "ISSI",
        ["ISSI"] = "ISSI",
        ["Alliance Memory"] = "ALLIANCE",
        ["Samsung Electronics"] = "SAMSUNG",
        ["Samsung Semiconductor"] = "SAMSUNG",
        ["Samsung"] = "SAMSUNG",
        ["Micron Technology"] = "MICRON",
        ["Micron"] = "MICRON",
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

    /// <summary>The Designator pair: the reference designator for assembly drawings.</summary>
    public int[] Designator { get; set; } = [7, 8];

    /// <summary>The Assembly pair.</summary>
    public int[] Assembly { get; set; } = [13, 14];

    /// <summary>The Courtyard pair.</summary>
    public int[] Courtyard { get; set; } = [15, 16];
}
