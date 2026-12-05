namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>
/// A counter-clockwise rotation about the origin. Multiples of 90° are applied exactly (no sine
/// or cosine noise), so rotated grid values stay on the grid.
/// </summary>
/// <param name="Degrees">The angle, normalised to [0, 360).</param>
public readonly record struct Rotation(double Degrees)
{
    /// <summary>No rotation.</summary>
    public static Rotation None => default;

    /// <summary>A rotation by <paramref name="degrees"/> counter-clockwise, normalised to [0, 360).</summary>
    public static Rotation FromDegrees(double degrees)
    {
        double d = degrees % 360;
        if (d < 0)
        {
            d += 360;
        }

        return new Rotation(Snap.Clean(d) == 360 ? 0 : Snap.Clean(d));
    }

    /// <summary>Whether the angle is a whole number of quarter turns.</summary>
    public bool IsQuarterTurn => Math.Abs((Degrees / 90) - Math.Round(Degrees / 90)) < 1e-9;

    /// <summary>The number of quarter turns (0–3) when <see cref="IsQuarterTurn"/>.</summary>
    public int QuarterTurns => (int)Math.Round(Degrees / 90) % 4;

    /// <summary>Rotates a point about the origin.</summary>
    public Vec2 Apply(Vec2 p)
    {
        if (IsQuarterTurn)
        {
            return QuarterTurns switch
            {
                0 => p,
                1 => new Vec2(Snap.Clean(-p.Y), Snap.Clean(p.X)),
                2 => new Vec2(Snap.Clean(-p.X), Snap.Clean(-p.Y)),
                _ => new Vec2(Snap.Clean(p.Y), Snap.Clean(-p.X)),
            };
        }

        double r = Degrees * Math.PI / 180, c = Math.Cos(r), s = Math.Sin(r);
        return new Vec2(Snap.Clean((p.X * c) - (p.Y * s)), Snap.Clean((p.X * s) + (p.Y * c)));
    }

    /// <summary>The rotation followed by <paramref name="other"/>.</summary>
    public Rotation Then(Rotation other) => FromDegrees(Degrees + other.Degrees);
}
