using System.ComponentModel;
using System.Text.Json.Serialization;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

namespace OriginalCircuit.Eda.ComponentGenerator.Definitions;

/// <summary>What a foot's <c>x</c> and <c>y</c> locate.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FootPoint>))]
public enum FootPoint
{
    /// <summary>The foot's centre.</summary>
    [JsonStringEnumMemberName("centre")]
    Centre,

    /// <summary>The middle of the foot's toe end.</summary>
    [JsonStringEnumMemberName("toe")]
    Toe,
}

/// <summary>
/// The foot of a surface terminal on the board, as the drawing dimensions it, from which a custom
/// part's pad gets its IPC-7351 lands (request 20261223-0405).
/// </summary>
public sealed class FootDefinition
{
    /// <summary>How the terminal is formed, which picks the table of solder fillet goals.</summary>
    [Description("How the terminal is formed, which picks IPC-7351's table of solder fillet goals and its courtyard excess: gull-wing (Tables 3-2 and 3-3, by the pitch to the next foot), j-lead (3-4), chip (3-5), chip-small (3-6), melf (3-7), bottom-only (3-8), castellated (3-9), butt (3-10), inward-l (3-11), flat-lug (3-12), flat-no-lead (3-13) or small-outline-no-lead (3-14).")]
    public FootLeadType? LeadType { get; set; }

    /// <summary>The direction the toe points, degrees.</summary>
    [Description("The direction the foot's outer end (its toe) points, degrees counter-clockwise: 0 to +X, 90 to +Y, 180 to -X, 270 to -Y.")]
    public double? Toe { get; set; }

    /// <summary>The foot's place along X.</summary>
    [Description("The foot's centre along X, or its toe end's with at \"toe\", from the drawing's origin (offsetX and offsetY apply). A tolerance is taken along the toe's direction only.")]
    public Dimension? X { get; set; }

    /// <summary>The foot's place along Y.</summary>
    [Description("The foot's centre along Y, or its toe end's with at \"toe\". A tolerance is taken along the toe's direction only.")]
    public Dimension? Y { get; set; }

    /// <summary>What x and y locate.</summary>
    [Description("What x and y locate: \"centre\", the foot's centre (default), or \"toe\", the middle of its toe end.")]
    public FootPoint? At { get; set; }

    /// <summary>The foot's size across the toe's direction.</summary>
    [Description("The foot's width, across the toe's direction, with its tolerance.")]
    public Dimension? Width { get; set; }

    /// <summary>The foot's size along the toe's direction.</summary>
    [Description("The foot's length on the board, from heel to toe, with its tolerance.")]
    public Dimension? Length { get; set; }
}

/// <summary>The terminal forms a <see cref="FootDefinition"/> takes: the names of <see cref="LeadType"/>.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FootLeadType>))]
public enum FootLeadType
{
    /// <summary>Flat ribbon L and gull-wing leads (Tables 3-2 and 3-3).</summary>
    [JsonStringEnumMemberName("gull-wing")]
    GullWing = LeadType.GullWing,

    /// <summary>J leads (Table 3-4).</summary>
    [JsonStringEnumMemberName("j-lead")]
    JLead = LeadType.JLead,

    /// <summary>Rectangular end terminations, 1608 (0603) and larger (Table 3-5).</summary>
    [JsonStringEnumMemberName("chip")]
    Chip = LeadType.Chip,

    /// <summary>Rectangular end terminations, smaller than 1608 (0603) (Table 3-6).</summary>
    [JsonStringEnumMemberName("chip-small")]
    ChipSmall = LeadType.ChipSmall,

    /// <summary>Cylindrical end caps (Table 3-7).</summary>
    [JsonStringEnumMemberName("melf")]
    Melf = LeadType.Melf,

    /// <summary>Bottom-only terminations (Table 3-8).</summary>
    [JsonStringEnumMemberName("bottom-only")]
    BottomOnly = LeadType.BottomOnly,

    /// <summary>Castellated terminations (Table 3-9).</summary>
    [JsonStringEnumMemberName("castellated")]
    Castellated = LeadType.Castellated,

    /// <summary>Butt joints (Table 3-10).</summary>
    [JsonStringEnumMemberName("butt")]
    Butt = LeadType.Butt,

    /// <summary>Inward flat ribbon L leads (Table 3-11).</summary>
    [JsonStringEnumMemberName("inward-l")]
    InwardL = LeadType.InwardL,

    /// <summary>Flat lug leads (Table 3-12).</summary>
    [JsonStringEnumMemberName("flat-lug")]
    FlatLug = LeadType.FlatLug,

    /// <summary>Flat no-lead terminals, QFN (Table 3-13).</summary>
    [JsonStringEnumMemberName("flat-no-lead")]
    FlatNoLead = LeadType.FlatNoLead,

    /// <summary>Small outline no-lead terminals, SON and DFN (Table 3-14).</summary>
    [JsonStringEnumMemberName("small-outline-no-lead")]
    SmallOutlineNoLead = LeadType.SmallOutlineNoLead,
}
