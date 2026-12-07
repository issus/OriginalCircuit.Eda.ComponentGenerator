using System.Globalization;

namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>A point or vector in the footprint plane, in millimetres (X right, Y up).</summary>
/// <param name="X">The X coordinate.</param>
/// <param name="Y">The Y coordinate.</param>
public readonly record struct Vec2(double X, double Y)
{
    /// <summary>The origin.</summary>
    public static Vec2 Zero => default;

    /// <summary>Adds two vectors.</summary>
    public static Vec2 operator +(Vec2 a, Vec2 b) => new(a.X + b.X, a.Y + b.Y);

    /// <summary>Subtracts two vectors.</summary>
    public static Vec2 operator -(Vec2 a, Vec2 b) => new(a.X - b.X, a.Y - b.Y);

    /// <summary>Negates a vector.</summary>
    public static Vec2 operator -(Vec2 a) => new(-a.X, -a.Y);

    /// <summary>Scales a vector.</summary>
    public static Vec2 operator *(Vec2 a, double s) => new(a.X * s, a.Y * s);

    /// <summary>The vector's length.</summary>
    public double Length => Math.Sqrt((X * X) + (Y * Y));

    /// <summary>The dot product.</summary>
    public static double Dot(Vec2 a, Vec2 b) => (a.X * b.X) + (a.Y * b.Y);

    /// <summary>The named form of <c>+</c>.</summary>
    public static Vec2 Add(Vec2 a, Vec2 b) => a + b;

    /// <summary>The named form of binary <c>-</c>.</summary>
    public static Vec2 Subtract(Vec2 a, Vec2 b) => a - b;

    /// <summary>The named form of unary <c>-</c>.</summary>
    public static Vec2 Negate(Vec2 a) => -a;

    /// <summary>The named form of <c>*</c>.</summary>
    public static Vec2 Multiply(Vec2 a, double s) => a * s;

    /// <inheritdoc/>
    public override string ToString() =>
        string.Create(CultureInfo.InvariantCulture, $"({X:0.####}, {Y:0.####})");
}
