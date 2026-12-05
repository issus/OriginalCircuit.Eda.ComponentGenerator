using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>
/// A pin on a symbol part. Coordinates are in mils; <see cref="Location"/> is where the pin meets
/// the body, and the pin runs <see cref="Length"/> outward from there on its <see cref="Side"/>.
/// </summary>
/// <param name="Number">The pin number (the footprint pad designator).</param>
/// <param name="Name">The name as drawn, with Altium overbar markers (a backslash after each barred character).</param>
/// <param name="Electrical">The electrical type.</param>
/// <param name="Side">The body side the pin leaves from.</param>
/// <param name="Location">Where the pin meets the body.</param>
/// <param name="Length">The pin length.</param>
public sealed record SymbolPin(string Number, string Name, PinElectrical Electrical, SymbolSide Side, Vec2 Location, double Length)
{
    /// <summary>Whether the pin is hidden.</summary>
    public bool Hidden { get; init; }

    /// <summary>The pin's alternate functions (Altium's pin Functions property).</summary>
    public IReadOnlyList<string> Functions { get; init; } = [];

    /// <summary>The pin's description.</summary>
    public string? Description { get; init; }

    /// <summary>Whether the pin name is drawn (v2 hides an amplifier output's name at the triangle's apex).</summary>
    public bool ShowName { get; init; } = true;

    /// <summary>
    /// The name's distance in from the body edge, in mils, when it is placed explicitly (v2 sets 30
    /// for an amplifier's + and − inputs and 50 for its supplies); null for the default place.
    /// </summary>
    public double? NameMarginMils { get; init; }

    /// <summary>Whether the name is drawn bold (v2's amplifier + and − inputs).</summary>
    public bool NameBold { get; init; }

    /// <summary>The electrical end of the pin, where a wire connects.</summary>
    public Vec2 HotSpot => Side switch
    {
        SymbolSide.Left => Location + new Vec2(-Length, 0),
        SymbolSide.Right => Location + new Vec2(Length, 0),
        SymbolSide.Top => Location + new Vec2(0, Length),
        _ => Location + new Vec2(0, -Length),
    };
}

/// <summary>One part of a symbol: its body rectangle and pins (mils).</summary>
/// <param name="Id">The part number, from 1.</param>
/// <param name="Body">The body rectangle.</param>
/// <param name="Pins">The pins.</param>
public sealed record SymbolPart(int Id, Rect2 Body, IReadOnlyList<SymbolPin> Pins)
{
    /// <summary>
    /// The body outline when it is not the <see cref="Body"/> rectangle (an amplifier's triangle),
    /// as a closed polygon; <see cref="Body"/> is then its bounding box.
    /// </summary>
    public IReadOnlyList<Vec2>? Outline { get; init; }
}

/// <summary>A schematic symbol, independent of any EDA format.</summary>
/// <param name="Name">The symbol (library reference) name.</param>
/// <param name="DesignatorPrefix">The designator prefix ("IC").</param>
/// <param name="Comment">The comment field value.</param>
/// <param name="Parts">The parts.</param>
public sealed record Symbol(string Name, string DesignatorPrefix, string Comment, IReadOnlyList<SymbolPart> Parts)
{
    /// <summary>The component description.</summary>
    public string? Description { get; init; }

    /// <summary>Extra component parameters, by name.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> Parameters { get; init; } = [];

    /// <summary>All pins of all parts.</summary>
    public IEnumerable<SymbolPin> AllPins => Parts.SelectMany(p => p.Pins);
}
