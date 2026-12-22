using System.ComponentModel;
using System.Text.Json.Serialization;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>A pin's electrical type, as schematic ERC sees it.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<PinElectrical>))]
public enum PinElectrical
{
    /// <summary>An input.</summary>
    [JsonStringEnumMemberName("input")]
    Input,

    /// <summary>An output.</summary>
    [JsonStringEnumMemberName("output")]
    Output,

    /// <summary>A bidirectional pin.</summary>
    [JsonStringEnumMemberName("bidirectional")]
    Bidirectional,

    /// <summary>An open-collector or open-drain output.</summary>
    [JsonStringEnumMemberName("open-collector")]
    OpenCollector,

    /// <summary>An open-emitter or open-source output.</summary>
    [JsonStringEnumMemberName("open-emitter")]
    OpenEmitter,

    /// <summary>A passive pin.</summary>
    [JsonStringEnumMemberName("passive")]
    Passive,

    /// <summary>A high-impedance (tri-state) pin.</summary>
    [JsonStringEnumMemberName("hi-z")]
    HiZ,

    /// <summary>A power pin.</summary>
    [JsonStringEnumMemberName("power")]
    Power,
}

/// <summary>A side of a symbol.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SymbolSide>))]
public enum SymbolSide
{
    /// <summary>The left side.</summary>
    [JsonStringEnumMemberName("left")]
    Left,

    /// <summary>The right side.</summary>
    [JsonStringEnumMemberName("right")]
    Right,

    /// <summary>The top side.</summary>
    [JsonStringEnumMemberName("top")]
    Top,

    /// <summary>The bottom side.</summary>
    [JsonStringEnumMemberName("bottom")]
    Bottom,
}

/// <summary>A zone along a symbol side.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<SymbolZone>))]
public enum SymbolZone
{
    /// <summary>The upper (or leftmost) part of the side.</summary>
    [JsonStringEnumMemberName("upper")]
    Upper,

    /// <summary>The middle of the side.</summary>
    [JsonStringEnumMemberName("middle")]
    Middle,

    /// <summary>The lower (or rightmost) part of the side.</summary>
    [JsonStringEnumMemberName("lower")]
    Lower,
}

/// <summary>An explicit placement for a pin, overriding the placement rules.</summary>
public sealed class PinPlacement
{
    /// <summary>The side (default: the one the pin's role gives).</summary>
    [Description("The side (default: the one the pin's role gives).")]
    public SymbolSide? Side { get; set; }

    /// <summary>The zone along the side (default middle when a side is given, else the role's).</summary>
    [Description("The zone along the side (default middle when a side is given, else the role's).")]
    public SymbolZone? Zone { get; set; }

    /// <summary>The order within the zone (lower first).</summary>
    [Description("The order within the zone (lower first).")]
    public int? Order { get; set; }

    /// <summary>The part (1-based) for multi-part symbols.</summary>
    [Description("The part (1-based) for multi-part symbols.")]
    public int? Part { get; set; }

    /// <summary>
    /// Blank rows above this pin, in place of the gap the layout rules give (0 closes it); the pin
    /// keeps the place its role gives unless side, zone or order say otherwise (request 20261214-1100).
    /// </summary>
    [Description("Blank rows above this pin, in place of the gap the layout rules give: 0 closes a gap, 2 opens two rows (0 to 8). On a side's top pin, the rows above it. The channel-row layouts only open rows (at least this many above the pin); opamp and comparator don't use it. On its own it moves nothing else: the pin keeps the place its role gives.")]
    public int? GapBefore { get; set; }

    /// <summary>Whether it places the pin (a side, zone, order or part), not only its gap.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Places => Side is not null || Zone is not null || Order is not null || Part is not null;
}

/// <summary>One pin of the component.</summary>
public sealed class PinDefinition
{
    /// <summary>The pin number as on the footprint ("1", "A1", "EP").</summary>
    [Description("The pin number as on the footprint (\"1\", \"A1\", \"EP\").")]
    public string Number { get; set; } = "";

    /// <summary>
    /// The pin name ("VIN", "PA0", "RESET"). Active-low pins are named without a bar and marked
    /// <see cref="ActiveLow"/>. To bar only part of a name, put Altium's marker (a backslash) after
    /// each barred character: PA1/N\R\S\T\ (in JSON each backslash is written twice).
    /// </summary>
    [Description("The pin name (\"VIN\", \"PA0\", \"RESET\"). Active-low pins are named without a bar and marked activeLow. To bar only part of a name, put Altium's marker (a backslash) after each barred character: PA1/N\\R\\S\\T\\ (in JSON each backslash is written twice).")]
    public string Name { get; set; } = "";

    /// <summary>The pin's role from the role vocabulary ("power.in", "ground", "io.port", …). Missing roles are classified from the name and reported.</summary>
    [Description("The pin's role from the role vocabulary (\"power.in\", \"ground\", \"io.port\", …). Missing roles are classified from the name and reported.")]
    public string? Role { get; set; }

    /// <summary>The electrical type (default from the role).</summary>
    [Description("The electrical type (default from the role).")]
    public PinElectrical? Electrical { get; set; }

    /// <summary>Whether the signal is active low (drawn with a bar); unset, it is guessed from the name (nRESET, RESET#, a trailing _N without a _P or bare mate, and TI's RESETn, PORz and CSn0 unless a p or bare mate such as CK beside CKn makes it a differential pair's negative half).</summary>
    [Description("Whether the signal is active low (drawn with a bar). Unset, it is guessed from the name (nRESET, RESET#, a trailing _N without a _P or bare mate, and TI's RESETn, PORz and CSn0 unless a p or bare mate such as CK beside CKn makes it a differential pair's negative half); false keeps a bar off a name the guess would bar.")]
    public bool? ActiveLow { get; set; }

    /// <summary>The port, bus or block the pin belongs to ("PA", "SPI1", "D", a gate driver's phase "A") for grouping. Pins of one group with different roles sit together as one block.</summary>
    [Description("The port, bus or block the pin belongs to (\"PA\", \"SPI1\", \"D\", a gate driver's phase \"A\") for grouping. Pins of one group with different roles sit together as one block.")]
    public string? Group { get; set; }

    /// <summary>The pin's index within its group (bit number, or place in a block), for ordering.</summary>
    [Description("The pin's index within its group (bit number, or place in a block), for ordering.")]
    public int? Index { get; set; }

    /// <summary>
    /// The channel the pin belongs to ("A", "1", a gate driver's phase "U"): each channel is drawn as
    /// its own part, in channel order, after the device's parts: part 1 for the pins that name no
    /// channel (the whole device's supplies, references and controls) and any part a pin names with
    /// placement.part. When the pins in no channel are only supplies and grounds, they go on the first
    /// channel's part instead. Channels with the same pins are laid out alike.
    /// </summary>
    [Description("The channel the pin belongs to (\"A\", \"1\", a gate driver's phase \"U\"): each channel is drawn as its own part, in channel order, after the device's parts: part 1 for the pins that name no channel (the whole device's supplies, references and controls) and any part a pin names with placement.part. When the pins in no channel are only supplies and grounds, they go on the first channel's part instead. Channels with the same pins are laid out alike. A pin gives a channel or placement.part, not both.")]
    public string? Channel { get; set; }

    /// <summary>The datasheet's pin description.</summary>
    [Description("The datasheet's pin description.")]
    public string? Description { get; set; }

    /// <summary>Alternate functions of a multiplexed pin ("USART1_TX", "TIM2_CH1"), one entry each. Written to Altium's pin Functions; the name holds the name only.</summary>
    [Description("Alternate functions of a multiplexed pin (\"USART1_TX\", \"TIM2_CH1\"), one entry each. Written to Altium's pin Functions; the name holds the name only.")]
    public List<string>? AlternateFunctions { get; set; }

    /// <summary>Whether the pin is hidden on the symbol (for example a duplicate ground pin).</summary>
    [Description("Whether the pin is hidden on the symbol (for example a duplicate ground pin).")]
    public bool Hidden { get; set; }

    /// <summary>An explicit placement, overriding the rules.</summary>
    [Description("An explicit placement, overriding the rules.")]
    public PinPlacement? Placement { get; set; }

    /// <summary>For a supply pin dedicated to a bank of outputs: the outputs it supplies.</summary>
    [Description("For a supply pin dedicated to a bank of outputs (a clock generator's VDDO3, VDD_Y0_Y1): the outputs it supplies, each a group, a pin name or a pin pair's stem (\"OUT3\" for OUT3 and OUT3b, \"Y0\" for Y0_P and Y0_N). On a multi-part symbol the supply is drawn on the part with those outputs, directly above them. Left out, the bank comes from a group the supply shares with its outputs, or from its name where the supplies' names divide the outputs into banks.")]
    public List<string>? Supplies { get; set; }
}
