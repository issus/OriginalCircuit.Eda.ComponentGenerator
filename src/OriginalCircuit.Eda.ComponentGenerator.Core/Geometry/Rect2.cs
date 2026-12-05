namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>An axis-aligned rectangle in millimetres.</summary>
/// <param name="Min">The lower-left corner.</param>
/// <param name="Max">The upper-right corner.</param>
public readonly record struct Rect2(Vec2 Min, Vec2 Max)
{
    /// <summary>A rectangle of the given size centred on <paramref name="centre"/>.</summary>
    public static Rect2 Centred(Vec2 centre, double width, double height) =>
        new(new Vec2(centre.X - (width / 2), centre.Y - (height / 2)), new Vec2(centre.X + (width / 2), centre.Y + (height / 2)));

    /// <summary>The smallest rectangle containing every point.</summary>
    public static Rect2 Bounding(IEnumerable<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        double minX = double.PositiveInfinity, minY = double.PositiveInfinity, maxX = double.NegativeInfinity, maxY = double.NegativeInfinity;
        foreach (Vec2 p in points)
        {
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
        }

        return double.IsInfinity(minX) ? default : new Rect2(new Vec2(minX, minY), new Vec2(maxX, maxY));
    }

    /// <summary>The width (X extent).</summary>
    public double Width => Max.X - Min.X;

    /// <summary>The height (Y extent).</summary>
    public double Height => Max.Y - Min.Y;

    /// <summary>The centre.</summary>
    public Vec2 Centre => new((Min.X + Max.X) / 2, (Min.Y + Max.Y) / 2);

    /// <summary>The four corners, counter-clockwise from the lower left.</summary>
    public IReadOnlyList<Vec2> Corners => [Min, new Vec2(Max.X, Min.Y), Max, new Vec2(Min.X, Max.Y)];

    /// <summary>The rectangle grown by <paramref name="margin"/> on every side.</summary>
    public Rect2 Inflate(double margin) => Inflate(margin, margin);

    /// <summary>The rectangle grown by <paramref name="dx"/> left and right and <paramref name="dy"/> top and bottom.</summary>
    public Rect2 Inflate(double dx, double dy) => new(new Vec2(Min.X - dx, Min.Y - dy), new Vec2(Max.X + dx, Max.Y + dy));

    /// <summary>The smallest rectangle containing both.</summary>
    public Rect2 Union(Rect2 other) =>
        new(new Vec2(Math.Min(Min.X, other.Min.X), Math.Min(Min.Y, other.Min.Y)), new Vec2(Math.Max(Max.X, other.Max.X), Math.Max(Max.Y, other.Max.Y)));

    /// <summary>Whether the rectangles overlap with positive area.</summary>
    public bool Overlaps(Rect2 other) =>
        Min.X < other.Max.X && other.Min.X < Max.X && Min.Y < other.Max.Y && other.Min.Y < Max.Y;

    /// <summary>Whether <paramref name="p"/> lies inside or on the edge (with a small tolerance).</summary>
    public bool Contains(Vec2 p, double tolerance = 1e-9) =>
        p.X >= Min.X - tolerance && p.X <= Max.X + tolerance && p.Y >= Min.Y - tolerance && p.Y <= Max.Y + tolerance;

    /// <summary>The rectangle with each edge moved outwards to a multiple of <paramref name="grid"/>.</summary>
    public Rect2 SnapOutward(double grid) => grid <= 0 ? this : new Rect2(
        new Vec2(Snap.Down(Min.X, grid), Snap.Down(Min.Y, grid)),
        new Vec2(Snap.Up(Max.X, grid), Snap.Up(Max.Y, grid)));
}
