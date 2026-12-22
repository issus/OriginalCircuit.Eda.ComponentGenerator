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
    /// Whether the outline is convex: every turn the same way (collinear corners allowed).
    /// </summary>
    /// <param name="points">The vertices of a simple polygon.</param>
    public static bool IsConvex(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        int n = points.Count, sign = 0;
        for (int i = 0; i < n; i++)
        {
            Vec2 a = points[i], b = points[(i + 1) % n], c = points[(i + 2) % n];
            double cross = ((b.X - a.X) * (c.Y - b.Y)) - ((b.Y - a.Y) * (c.X - b.X));
            if (Math.Abs(cross) < 1e-12)
            {
                continue;
            }

            int s = Math.Sign(cross);
            if (sign != 0 && s != sign)
            {
                return false;
            }

            sign = s;
        }

        return true;
    }

    /// <summary>
    /// A simple polygon cut into convex pieces: itself when it is convex, otherwise its triangles by
    /// ear clipping (a board cut-out shaped like a T; request 20261222-0846), so the tests that need
    /// convex outlines (<see cref="Overlaps"/>) can take each piece.
    /// </summary>
    /// <param name="points">The vertices of a simple polygon, either way round.</param>
    public static IReadOnlyList<IReadOnlyList<Vec2>> ConvexPieces(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (IsConvex(points))
        {
            return [points];
        }

        List<Vec2> ring = [.. points];
        if (SignedArea(ring) < 0)
        {
            ring.Reverse();
        }

        static double Cross(Vec2 a, Vec2 b, Vec2 c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
        var triangles = new List<IReadOnlyList<Vec2>>();
        int guard = ring.Count * ring.Count;
        while (ring.Count > 3 && guard-- > 0)
        {
            int n = ring.Count;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = ring[(i + n - 1) % n], b = ring[i], c = ring[(i + 1) % n];
                double turn = Cross(a, b, c);
                if (turn < -1e-12)
                {
                    continue;
                }

                if (Math.Abs(turn) <= 1e-12)
                {
                    // A straight corner adds nothing: drop it.
                    ring.RemoveAt(i);
                    break;
                }

                // An ear: no other corner inside or on the triangle.
                bool ear = true;
                for (int k = 0; k < n && ear; k++)
                {
                    Vec2 p = ring[k];
                    if (k == i || k == (i + n - 1) % n || k == (i + 1) % n)
                    {
                        continue;
                    }

                    ear = !(Cross(a, b, p) >= -1e-12 && Cross(b, c, p) >= -1e-12 && Cross(c, a, p) >= -1e-12);
                }

                if (ear)
                {
                    triangles.Add([a, b, c]);
                    ring.RemoveAt(i);
                    break;
                }
            }
        }

        if (ring.Count == 3)
        {
            triangles.Add([.. ring]);
        }

        return triangles;
    }
    /// <summary>
    /// Whether two convex outlines share some area (the separating-axis test): outlines that only
    /// touch, along an edge or at a point, do not.
    /// </summary>
    public static bool Overlaps(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        foreach (IReadOnlyList<Vec2> shape in new[] { a, b })
        {
            for (int k = 0; k < shape.Count; k++)
            {
                Vec2 edge = shape[(k + 1) % shape.Count] - shape[k];
                if (edge.Length < 1e-12)
                {
                    continue;
                }

                var axis = new Vec2(-edge.Y / edge.Length, edge.X / edge.Length);
                double aMin = a.Min(p => Vec2.Dot(axis, p)), aMax = a.Max(p => Vec2.Dot(axis, p));
                double bMin = b.Min(p => Vec2.Dot(axis, p)), bMax = b.Max(p => Vec2.Dot(axis, p));
                if (Math.Min(aMax, bMax) - Math.Max(aMin, bMin) <= 1e-9)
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

    /// <summary>
    /// The part of a convex polygon where <c>normal · p ≥ offset</c> (one Sutherland–Hodgman
    /// step against a half-plane), in the same winding; empty if none of it is there.
    /// </summary>
    /// <param name="points">The vertices.</param>
    /// <param name="normal">The half-plane's inward normal.</param>
    /// <param name="offset">Its boundary's distance along the normal (for a unit normal).</param>
    public static IReadOnlyList<Vec2> ClipHalfPlane(IReadOnlyList<Vec2> points, Vec2 normal, double offset)
    {
        ArgumentNullException.ThrowIfNull(points);
        var result = new List<Vec2>(points.Count + 1);
        for (int i = 0; i < points.Count; i++)
        {
            Vec2 a = points[i], b = points[(i + 1) % points.Count];
            double da = Vec2.Dot(normal, a) - offset, db = Vec2.Dot(normal, b) - offset;
            if (da >= 0)
            {
                result.Add(a);
            }

            if ((da >= 0) != (db >= 0) && Math.Abs(da - db) > 1e-15)
            {
                // The edge crosses the boundary where the signed distances interpolate to zero.
                result.Add(a + ((b - a) * (da / (da - db))));
            }
        }

        return result.Count >= 3 ? result : [];
    }

    /// <summary>The centroid of the polygon's area (the vertex mean if it has none).</summary>
    /// <param name="points">The vertices.</param>
    public static Vec2 Centroid(IReadOnlyList<Vec2> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        double area = SignedArea(points);
        if (Math.Abs(area) < 1e-15)
        {
            return new Vec2(points.Average(p => p.X), points.Average(p => p.Y));
        }

        double cx = 0, cy = 0;
        for (int i = 0; i < points.Count; i++)
        {
            Vec2 a = points[i], b = points[(i + 1) % points.Count];
            double cross = Cross(a, b);
            cx += (a.X + b.X) * cross;
            cy += (a.Y + b.Y) * cross;
        }

        return new Vec2(cx / (6 * area), cy / (6 * area));
    }

    private static double Cross(Vec2 a, Vec2 b) => (a.X * b.Y) - (a.Y * b.X);
}
