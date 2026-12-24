using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>A pad's copper shape.</summary>
public enum PadShape
{
    /// <summary>A sharp-cornered rectangle.</summary>
    Rectangle,

    /// <summary>A rectangle with rounded corners (<see cref="Pad.CornerRatio"/>).</summary>
    RoundedRectangle,

    /// <summary>A rectangle with fully rounded short ends (a stadium).</summary>
    Obround,

    /// <summary>A circle of diameter <see cref="Pad.Width"/>.</summary>
    Circle,

    /// <summary>
    /// A custom outline (<see cref="Pad.Outline"/>), written as an Altium custom-shape pad: a 1 mil
    /// pad at <see cref="Pad.Centre"/> with a copper region linked to it.
    /// </summary>
    Polygon,
}

/// <summary>What a pad is for.</summary>
public enum PadRole
{
    /// <summary>A lead or terminal of the component.</summary>
    Terminal,

    /// <summary>An exposed (thermal) pad under the body.</summary>
    ExposedPad,

    /// <summary>A mechanical pad with no electrical function (mounting tab, anchor).</summary>
    Mechanical,
}

/// <summary>A drilled hole through a pad.</summary>
/// <param name="Diameter">The finished hole diameter (the slot width for a slot).</param>
/// <param name="Plated">Whether the hole is plated.</param>
/// <param name="SlotLength">The slot's overall length, if the hole is a slot.</param>
/// <param name="Offset">The hole's centre from the pad's, in the pad's own frame before its rotation, for a
/// hole off the pad's centre (a pin-in-paste pin in an SMD pad); null for a centred hole.</param>
public sealed record PadDrill(double Diameter, bool Plated = true, double? SlotLength = null, Vec2? Offset = null);

/// <summary>
/// A pad. Its size is given unrotated (<see cref="Width"/> along X, <see cref="Height"/> along Y)
/// and then turned by <see cref="Rotation"/> about its centre.
/// </summary>
/// <param name="Designator">The pad number or name ("1", "A1", "EP").</param>
/// <param name="Centre">The pad centre.</param>
/// <param name="Width">The X size before rotation.</param>
/// <param name="Height">The Y size before rotation.</param>
/// <param name="Shape">The copper shape.</param>
public sealed record Pad(string Designator, Vec2 Centre, double Width, double Height, PadShape Shape)
{
    /// <summary>For <see cref="PadShape.RoundedRectangle"/>: the corner radius as a fraction of the shorter side (0–0.5).</summary>
    public double CornerRatio { get; init; } = 0.25;

    /// <summary>The pad's rotation about its centre, degrees counter-clockwise.</summary>
    public double Rotation { get; init; }

    /// <summary>The hole, for a through-hole pad; null for SMD.</summary>
    public PadDrill? Drill { get; init; }

    /// <summary>
    /// Whether a surface pad lies on the bottom of the board, under a part that reaches round its
    /// edge (an edge-mount SMA jack's lower ground legs; request 20261224-0509). Its place, outline
    /// and rotation are still as seen from the top. A drilled pad is on both sides and leaves this false.
    /// </summary>
    public bool Bottom { get; init; }

    /// <summary>Whether two pads have copper on the same side of the board, so that they can meet.</summary>
    public bool SharesSide(Pad other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Bottom == other.Bottom || Drill is not null || other.Drill is not null;
    }

    /// <summary>The hole's centre in the footprint: the pad centre, moved by the drill's offset turned with the pad.</summary>
    public Vec2 HoleCentre => Drill?.Offset is Vec2 offset ? Centre + Geometry.Rotation.FromDegrees(Rotation).Apply(offset) : Centre;

    /// <summary>What the pad is for.</summary>
    public PadRole Role { get; init; } = PadRole.Terminal;

    /// <summary>A solder mask expansion that overrides the design rule; null uses the rule.</summary>
    public double? SolderMaskExpansion { get; init; }

    /// <summary>A paste expansion that overrides the design rule (negative shrinks); null uses the rule.</summary>
    public double? PasteExpansion { get; init; }

    /// <summary>Whether the pad's own paste aperture is used (false when separate apertures replace it).</summary>
    public bool PasteEnabled { get; init; } = true;

    /// <summary>
    /// For <see cref="PadShape.Polygon"/>: the copper outline's vertices relative to <see cref="Centre"/>,
    /// before <see cref="Rotation"/>. <see cref="Width"/> and <see cref="Height"/> are its extent.
    /// </summary>
    public IReadOnlyList<Vec2>? Outline { get; init; }

    /// <summary>For <see cref="PadShape.Polygon"/>: the outline placed in the footprint (turned and moved to the centre); null for other shapes.</summary>
    public IReadOnlyList<Vec2>? PlacedOutline => Outline is null ? null : [.. Outline.Select(p => Geometry.Rotation.FromDegrees(Rotation).Apply(p) + Centre)];

    /// <summary>A custom-outline pad: its extent becomes the width and height.</summary>
    /// <param name="designator">The pad number.</param>
    /// <param name="anchor">The pad's location, inside the outline.</param>
    /// <param name="outline">The outline's vertices relative to <paramref name="anchor"/>.</param>
    public static Pad Polygon(string designator, Vec2 anchor, IReadOnlyList<Vec2> outline)
    {
        ArgumentNullException.ThrowIfNull(outline);
        Rect2 extent = Rect2.Bounding(outline);
        return new Pad(designator, anchor, extent.Width, extent.Height, PadShape.Polygon) { Outline = [.. outline] };
    }

    /// <summary>The pad's bounding rectangle, allowing for its rotation.</summary>
    public Rect2 Bounds
    {
        get
        {
            if (PlacedOutline is { } placed)
            {
                return Rect2.Bounding(placed);
            }

            var r = Geometry.Rotation.FromDegrees(Rotation);
            if (r.IsQuarterTurn)
            {
                bool swap = r.QuarterTurns % 2 == 1;
                return Rect2.Centred(Centre, swap ? Height : Width, swap ? Width : Height);
            }

            return Rect2.Bounding(Rect2.Centred(Vec2.Zero, Width, Height).Corners.Select(c => r.Apply(c) + Centre));
        }
    }

    /// <summary>The pad turned by <paramref name="rotation"/> about the footprint origin.</summary>
    public Pad Rotated(Rotation rotation)
    {
        Vec2 centre = rotation.Apply(Centre);
        if (Outline is not null)
        {
            // Turn the outline itself, so a custom pad stays unrotated.
            var turn = Geometry.Rotation.FromDegrees(Rotation + rotation.Degrees);
            Vec2[] turned = [.. Outline.Select(turn.Apply)];
            Rect2 extent = Rect2.Bounding(turned);
            return this with { Centre = centre, Outline = turned, Width = extent.Width, Height = extent.Height, Rotation = 0 };
        }

        var total = Geometry.Rotation.FromDegrees(Rotation + rotation.Degrees);
        if (Drill is { SlotLength: not null } or { Offset: not null })
        {
            // A slot runs along the pad's X and an offset hole sits in the pad's frame (Altium keeps
            // both so): the pad keeps its rotation, round or quarter-turned alike.
            return this with { Centre = centre, Rotation = total.Degrees };
        }

        if (total.IsQuarterTurn && Shape != PadShape.Circle)
        {
            // An axis-aligned pad turned by a quarter turn is the same pad with its sides swapped,
            // so keep pads unrotated whenever possible.
            bool swap = total.QuarterTurns % 2 == 1;
            return this with { Centre = centre, Width = swap ? Height : Width, Height = swap ? Width : Height, Rotation = 0 };
        }

        return this with { Centre = centre, Rotation = Shape == PadShape.Circle ? 0 : total.Degrees };
    }
}
