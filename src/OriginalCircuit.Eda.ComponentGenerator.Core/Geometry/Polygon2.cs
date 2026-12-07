namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>
/// Plane geometry on simple polygons given as their vertices in order (either winding, the last
/// vertex joined back to the first): area, containment, self-intersection and distance, for pads
/// whose copper is a custom outline.
/// </summary>
public static class Polygon2
{
    /// <summary>The signed area: positive when the vertices run counter-clockwise.</summary>
    /// <param name="points">The vertices.</param>
    public static double SignedArea(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        double sum = 0;
        for (int i = 0; i < points.Count; i++)
        {
            Vec2 a = points[i], b = points[(i + 1) % points.Count];
            sum += (a.X * b.Y) - (b.X * a.Y);
        }

        return sum / 2;
    }

    /// <summary>Whether <paramref name="p"/> lies inside the polygon, by more than <paramref name="margin"/> from every edge.</summary>
    /// <param name="points">The vertices.</param>
    /// <param name="p">The point.</param>
    /// <param name="margin">How far inside the point must be.</param>
    public static bool ContainsStrictly(IReadOnlyList<Vec2> points, Vec2 p, double margin = 1e-9)
    {
        ArgumentNullException.ThrowIfNull(points);
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            Vec2 a = points[i], b = points[j];
            if (SegmentDistance(p, a, b) <= margin)
            {
                return false;
            }

            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    /// <summary>
    /// Whether the polygon is simple: no two edges cross or touch, other than neighbours meeting at
    /// their shared vertex, and no edge has zero length.
    /// </summary>
    /// <param name="points">The vertices.</param>
    public static bool IsSimple(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        int n = points.Count;
        for (int i = 0; i < n; i++)
        {
            if ((points[(i + 1) % n] - points[i]).Length < 1e-9)
            {
                return false;
            }
        }

        for (int i = 0; i < n; i++)
        {
            for (int j = i + 1; j < n; j++)
            {
                bool neighbours = j == i + 1 || (i == 0 && j == n - 1);
                Vec2 a = points[i], b = points[(i + 1) % n], c = points[j], d = points[(j + 1) % n];
                if (neighbours)
                {
                    // Neighbours share one vertex: they must not fold back along each other.
                    Vec2 shared = j == i + 1 ? b : a, far1 = j == i + 1 ? a : b, far2 = j == i + 1 ? d : c;
                    if (SegmentDistance(far1, shared, far2) < 1e-9 || SegmentDistance(far2, shared, far1) < 1e-9)
                    {
                        return false;
                    }
                }
                else if (SegmentsDistance(a, b, c, d) < 1e-9)
                {
                    return false;
                }
            }
        }

        return true;
    }

    /// <summary>
    /// The gap between two polygons: the distance between their nearest points, or zero when they
    /// overlap or one lies inside the other.
    /// </summary>
    /// <param name="a">One polygon's vertices.</param>
    /// <param name="b">The other's.</param>
    public static double Distance(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        ArgumentNullException.ThrowIfNull(a);
        ArgumentNullException.ThrowIfNull(b);
        if (Contains(a, b[0]) || Contains(b, a[0]))
        {
            return 0;
        }

        double best = double.PositiveInfinity;
        for (int i = 0; i < a.Count; i++)
        {
            for (int j = 0; j < b.Count; j++)
            {
                best = Math.Min(best, SegmentsDistance(a[i], a[(i + 1) % a.Count], b[j], b[(j + 1) % b.Count]));
            }
        }

        return best;
    }

    /// <summary>The distance from <paramref name="p"/> to the segment <paramref name="a"/>–<paramref name="b"/>.</summary>
    /// <param name="p">The point.</param>
    /// <param name="a">The segment's start.</param>
    /// <param name="b">The segment's end.</param>
    public static double SegmentDistance(Vec2 p, Vec2 a, Vec2 b)
    {
        Vec2 ab = b - a;
        double len2 = Vec2.Dot(ab, ab);
        double t = len2 <= 0 ? 0 : Math.Clamp(Vec2.Dot(p - a, ab) / len2, 0, 1);
        return (p - (a + (ab * t))).Length;
    }

    /// <summary>The distance between segments <paramref name="a"/>–<paramref name="b"/> and <paramref name="c"/>–<paramref name="d"/>; zero when they cross.</summary>
    /// <param name="a">The first segment's start.</param>
    /// <param name="b">The first segment's end.</param>
    /// <param name="c">The second segment's start.</param>
    /// <param name="d">The second segment's end.</param>
    public static double SegmentsDistance(Vec2 a, Vec2 b, Vec2 c, Vec2 d)
    {
        double d1 = Cross(b - a, c - a), d2 = Cross(b - a, d - a), d3 = Cross(d - c, a - c), d4 = Cross(d - c, b - c);
        if (((d1 > 0 && d2 < 0) || (d1 < 0 && d2 > 0)) && ((d3 > 0 && d4 < 0) || (d3 < 0 && d4 > 0)))
        {
            return 0;
        }

        return Math.Min(Math.Min(SegmentDistance(a, c, d), SegmentDistance(b, c, d)), Math.Min(SegmentDistance(c, a, b), SegmentDistance(d, a, b)));
    }

    private static bool Contains(IReadOnlyList<Vec2> points, Vec2 p)
    {
        bool inside = false;
        for (int i = 0, j = points.Count - 1; i < points.Count; j = i++)
        {
            Vec2 a = points[i], b = points[j];
            if ((a.Y > p.Y) != (b.Y > p.Y) && p.X < ((b.X - a.X) * (p.Y - a.Y) / (b.Y - a.Y)) + a.X)
            {
                inside = !inside;
            }
        }

        return inside;
    }

    private static double Cross(Vec2 a, Vec2 b) => (a.X * b.Y) - (a.Y * b.X);
}
