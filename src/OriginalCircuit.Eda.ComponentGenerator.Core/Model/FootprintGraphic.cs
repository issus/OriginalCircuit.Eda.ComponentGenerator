using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>A non-pad drawing element of a footprint on one logical layer.</summary>
/// <param name="Layer">The layer.</param>
public abstract record FootprintGraphic(FootprintLayer Layer)
{
    /// <summary>The element turned by <paramref name="rotation"/> about the footprint origin.</summary>
    public abstract FootprintGraphic Rotated(Rotation rotation);

    /// <summary>The element's bounding rectangle (including line width).</summary>
    public abstract Rect2 Bounds { get; }
}

/// <summary>A straight line segment.</summary>
/// <param name="Layer">The layer.</param>
/// <param name="Start">The start point.</param>
/// <param name="End">The end point.</param>
/// <param name="Width">The line width.</param>
public sealed record FootprintLine(FootprintLayer Layer, Vec2 Start, Vec2 End, double Width) : FootprintGraphic(Layer)
{
    /// <inheritdoc/>
    public override FootprintGraphic Rotated(Rotation rotation) => this with { Start = rotation.Apply(Start), End = rotation.Apply(End) };

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Bounding([Start, End]).Inflate(Width / 2);
}

/// <summary>A circular arc (a full circle when <see cref="SweepAngle"/> is 360).</summary>
/// <param name="Layer">The layer.</param>
/// <param name="Centre">The centre.</param>
/// <param name="Radius">The radius to the line's centre.</param>
/// <param name="StartAngle">The start angle, degrees counter-clockwise from +X.</param>
/// <param name="SweepAngle">The sweep, degrees counter-clockwise.</param>
/// <param name="Width">The line width.</param>
public sealed record FootprintArc(FootprintLayer Layer, Vec2 Centre, double Radius, double StartAngle, double SweepAngle, double Width) : FootprintGraphic(Layer)
{
    /// <inheritdoc/>
    public override FootprintGraphic Rotated(Rotation rotation) => this with
    {
        Centre = rotation.Apply(Centre),
        StartAngle = SweepAngle >= 360 ? 0 : Geometry.Rotation.FromDegrees(StartAngle + rotation.Degrees).Degrees,
    };

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Centred(Centre, 2 * Radius, 2 * Radius).Inflate(Width / 2);
}

/// <summary>A filled polygon (a copper, paste, mask or silkscreen region).</summary>
/// <param name="Layer">The layer.</param>
/// <param name="Points">The outline, counter-clockwise, not closed.</param>
public sealed record FootprintPolygon(FootprintLayer Layer, IReadOnlyList<Vec2> Points) : FootprintGraphic(Layer)
{
    /// <summary>On <see cref="FootprintLayer.KeepOut"/>, or a copper layer's keep-out: what the area keeps out.</summary>
    public KeepoutBars Bars { get; init; } = KeepoutBars.All;

    /// <inheritdoc/>
    public override FootprintGraphic Rotated(Rotation rotation) => this with { Points = Points.Select(rotation.Apply).ToList() };

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Bounding(Points);
}

/// <summary>Where a text's anchor point sits relative to the text.</summary>
public enum TextAnchor
{
    /// <summary>The anchor is the centre of the text.</summary>
    Centre,

    /// <summary>The anchor is the lower-left corner.</summary>
    BottomLeft,
}

/// <summary>A text, or a special string such as the reference designator.</summary>
/// <param name="Layer">The layer.</param>
/// <param name="Text">The text; <see cref="DesignatorText"/> for the reference designator.</param>
/// <param name="Position">The anchor point.</param>
/// <param name="Height">The character height.</param>
/// <param name="StrokeWidth">The stroke width.</param>
public sealed record FootprintText(FootprintLayer Layer, string Text, Vec2 Position, double Height, double StrokeWidth) : FootprintGraphic(Layer)
{
    /// <summary>The special text that becomes the reference designator.</summary>
    public const string DesignatorText = ".Designator";

    /// <summary>The rotation, degrees counter-clockwise.</summary>
    public double Rotation { get; init; }

    /// <summary>Where <see cref="Position"/> sits on the text.</summary>
    public TextAnchor Anchor { get; init; } = TextAnchor.Centre;

    /// <inheritdoc/>
    public override FootprintGraphic Rotated(Rotation rotation) => this with
    {
        Position = rotation.Apply(Position),
        Rotation = Upright(Geometry.Rotation.FromDegrees(Rotation + rotation.Degrees).Degrees),
    };

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Centred(Position, Height * Math.Max(1, Text.Length) * 0.8, Height);

    /// <summary>Centred text turned upside down reads the same turned the right way up, so keep it between 0° and 180°.</summary>
    private double Upright(double degrees) => Anchor == TextAnchor.Centre && degrees >= 180 - 1e-9 ? Geometry.Rotation.FromDegrees(degrees - 180).Degrees : degrees;
}
