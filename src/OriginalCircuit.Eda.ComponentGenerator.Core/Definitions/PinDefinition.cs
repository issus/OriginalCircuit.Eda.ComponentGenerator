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
    /// <summary>The side.</summary>
    public SymbolSide Side { get; set; }

    /// <summary>The zone along the side (default middle).</summary>
    public SymbolZone? Zone { get; set; }

    /// <summary>The order within the zone (lower first).</summary>
    public int? Order { get; set; }

    /// <summary>The part (1-based) for multi-part symbols.</summary>
    public int? Part { get; set; }
}

/// <summary>One pin of the component.</summary>
public sealed class PinDefinition
{
    /// <summary>The pin number as on the footprint ("1", "A1", "EP").</summary>
    public string Number { get; set; } = "";

    /// <summary>The pin name ("VIN", "PA0", "RESET"). Active-low pins are named without a bar and marked <see cref="ActiveLow"/>.</summary>
    public string Name { get; set; } = "";

    /// <summary>The pin's role from the role vocabulary ("power.in", "ground", "io.port", …). Missing roles are classified from the name and reported.</summary>
    public string? Role { get; set; }

    /// <summary>The electrical type (default from the role).</summary>
    public PinElectrical? Electrical { get; set; }

    /// <summary>Whether the signal is active low (drawn with a bar).</summary>
    public bool ActiveLow { get; set; }

    /// <summary>The port or bus the pin belongs to ("PA", "SPI1", "D") for grouping.</summary>
    public string? Group { get; set; }

    /// <summary>The pin's index within its group (bit number), for ordering.</summary>
    public int? Index { get; set; }

    /// <summary>The datasheet's pin description.</summary>
    public string? Description { get; set; }

    /// <summary>Alternate functions of a multiplexed pin ("USART1_TX", "TIM2_CH1").</summary>
    public List<string>? AlternateFunctions { get; set; }

    /// <summary>Whether the pin is hidden on the symbol (for example a duplicate ground pin).</summary>
    public bool Hidden { get; set; }

    /// <summary>An explicit placement, overriding the rules.</summary>
    public PinPlacement? Placement { get; set; }
}
