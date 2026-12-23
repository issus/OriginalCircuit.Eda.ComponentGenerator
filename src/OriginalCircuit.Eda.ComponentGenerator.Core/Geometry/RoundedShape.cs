namespace OriginalCircuit.Eda.ComponentGenerator.Geometry;

/// <summary>
/// The points within <paramref name="Radius"/> of a core: a point (a circle), a segment (a stadium)
/// or a simple polygon, its inside included. A rounded rectangle is its corners' inner rectangle
/// grown by their radius. Growing a shape by a clearance only adds to the radius, so a line kept out
/// of the grown shape is that far from the true shape everywhere, round its corners as well.
/// </summary>
/// <param name="Core">One point, two points (a segment), or a simple polygon's corners in order.</param>
/// <param name="Radius">How far the shape reaches past its core (0 for a sharp polygon).</param>
public sealed record RoundedShape(IReadOnlyList<Vec2> Core, double Radius)
{
    /// <summary>A circle.</summary>
    public static RoundedShape Circle(Vec2 centre, double radius) => new([centre], radius);

    /// <summary>A rectangle with rounded corners, as a stadium or circle where they meet.</summary>
    public static RoundedShape Rectangle(Rect2 rect, double cornerRadius)
    {
        double r = Math.Clamp(cornerRadius, 0, Math.Min(rect.Width, rect.Height) / 2);
        Rect2 inner = rect.Inflate(-r);
        bool flatX = inner.Width < 1e-9, flatY = inner.Height < 1e-9;
        IReadOnlyList<Vec2> core = flatX && flatY ? [rect.Centre]
            : flatX ? [new Vec2(rect.Centre.X, inner.Min.Y), new Vec2(rect.Centre.X, inner.Max.Y)]
            : flatY ? [new Vec2(inner.Min.X, rect.Centre.Y), new Vec2(inner.Max.X, rect.Centre.Y)]
            : inner.Corners;
        return new RoundedShape(core, r);
    }

    /// <summary>The shape reaching <paramref name="margin"/> further on every side.</summary>
    public RoundedShape Grown(double margin) => this with { Radius = Radius + margin };

    /// <summary>The shape's bounding rectangle.</summary>
    public Rect2 Bounds => Rect2.Bounding(Core).Inflate(Radius);

    /// <summary>The core's edges (one for a segment, none for a point).</summary>
    public IEnumerable<(Vec2 A, Vec2 B)> Edges =>
        Core.Count < 2 ? [] : Core.Count == 2 ? [(Core[0], Core[1])] : Enumerable.Range(0, Core.Count).Select(i => (Core[i], Core[(i + 1) % Core.Count]));

    /// <summary>Whether <paramref name="p"/> lies inside the shape; its edge doesn't count.</summary>
    public bool Contains(Vec2 p)
    {
        if (Core.Count >= 3 && Polygon2.ContainsStrictly(Core, p))
        {
            return true;
        }

        double distance = Core.Count == 1 ? (p - Core[0]).Length : Edges.Min(e => Polygon2.SegmentDistance(p, e.A, e.B));
        return distance < Radius - 1e-9;
    }

    /// <summary>
    /// The shape's edge as closed strokes, counter-clockwise: the core's edges moved out by the
    /// radius, joined by arcs about its corners. Where the radius is over zero the core must be a
    /// point, a segment or a convex polygon given counter-clockwise.
    /// </summary>
    public IReadOnlyList<Stroke> Boundary()
    {
        if (Core.Count == 1)
        {
            return [new ArcStroke(Core[0], Radius, 0, 360)];
        }

        IReadOnlyList<Vec2> loop = Core.Count == 2 ? [Core[0], Core[1]] : Core;
        var strokes = new List<Stroke>();
        for (int i = 0; i < loop.Count; i++)
        {
            Vec2 a = loop[i], b = loop[(i + 1) % loop.Count], c = loop[(i + 2) % loop.Count];
            Vec2 outward = Outward(a, b), next = Outward(b, c);
            strokes.Add(new LineStroke(a + (outward * Radius), b + (outward * Radius)));
            if (Radius > 0)
            {
                double start = Math.Atan2(outward.Y, outward.X) * 180 / Math.PI, end = Math.Atan2(next.Y, next.X) * 180 / Math.PI;
                double sweep = (((end - start) % 360) + 360) % 360;
                if (sweep > 1e-6)
                {
                    strokes.Add(new ArcStroke(b, Radius, (start + 360) % 360, sweep));
                }
            }
        }

        return strokes;
    }

    /// <summary>The unit normal to the right of a–b: outward for a counter-clockwise loop.</summary>
    private static Vec2 Outward(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        return new Vec2(d.Y, -d.X) * (1 / d.Length);
    }
}

/// <summary>One piece of a drawn path, a line or an arc, with its points at 0 to 1 along it.</summary>
public abstract record Stroke
{
    /// <summary>The stroke's length.</summary>
    public abstract double Length { get; }

    /// <summary>The point <paramref name="t"/> of the way along (0 to 1).</summary>
    public abstract Vec2 At(double t);

    /// <summary>A unit normal to the stroke there.</summary>
    public abstract Vec2 Normal(double t);

    /// <summary>The stroke's bounding rectangle (a whole circle's for an arc).</summary>
    public abstract Rect2 Bounds { get; }

    /// <summary>Where the stroke may cross a circle.</summary>
    protected abstract IEnumerable<double> CircleCuts(Vec2 centre, double radius);

    /// <summary>Where the stroke may cross a segment.</summary>
    protected abstract IEnumerable<double> SegmentCuts(Vec2 a, Vec2 b);

    /// <summary>
    /// Everywhere the stroke may pass into or out of <paramref name="shape"/> (0 to 1, in no order):
    /// between two neighbouring cuts it is wholly inside or wholly outside, so one point there tells which.
    /// </summary>
    public IEnumerable<double> Cuts(RoundedShape shape)
    {
        ArgumentNullException.ThrowIfNull(shape);
        IEnumerable<double> cuts = shape.Core.SelectMany(c => CircleCuts(c, shape.Radius));
        foreach ((Vec2 a, Vec2 b) in shape.Edges)
        {
            Vec2 d = b - a;
            Vec2 offset = new Vec2(d.Y, -d.X) * (shape.Radius / d.Length);
            cuts = cuts.Concat(SegmentCuts(a + offset, b + offset));
            if (shape.Radius > 0)
            {
                cuts = cuts.Concat(SegmentCuts(a - offset, b - offset));
            }
        }

        return cuts.Where(t => t is > 1e-9 and < 1 - 1e-9);
    }

    /// <summary>
    /// The stretches of the stroke, as (from, to), whose middle passes <paramref name="keep"/>, the
    /// stroke being cut where it may cross any of <paramref name="shapes"/>. Neighbours are joined.
    /// </summary>
    public IReadOnlyList<(double From, double To)> Pieces(IEnumerable<RoundedShape> shapes, Func<double, bool> keep)
    {
        ArgumentNullException.ThrowIfNull(shapes);
        ArgumentNullException.ThrowIfNull(keep);
        List<double> cuts = [0, .. shapes.SelectMany(Cuts).Order(), 1];
        var pieces = new List<(double From, double To)>();
        for (int i = 0; i + 1 < cuts.Count; i++)
        {
            (double from, double to) = (cuts[i], cuts[i + 1]);
            if (to - from < 1e-9 || !keep((from + to) / 2))
            {
                continue;
            }

            if (pieces.Count > 0 && from - pieces[^1].To < 1e-8)
            {
                pieces[^1] = (pieces[^1].From, to);
            }
            else
            {
                pieces.Add((from, to));
            }
        }

        // Rounding at the ends would otherwise leave a stroke that runs to its corner short of it.
        return [.. pieces.Select(p => (p.From < 1e-8 ? 0 : p.From, p.To > 1 - 1e-8 ? 1 : p.To))];
    }
}

/// <summary>A straight stroke.</summary>
/// <param name="A">Its start.</param>
/// <param name="B">Its end.</param>
public sealed record LineStroke(Vec2 A, Vec2 B) : Stroke
{
    /// <inheritdoc/>
    public override double Length => (B - A).Length;

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Bounding([A, B]);

    /// <inheritdoc/>
    public override Vec2 At(double t) => A + ((B - A) * t);

    /// <inheritdoc/>
    public override Vec2 Normal(double t) => new Vec2(B.Y - A.Y, A.X - B.X) * (1 / Length);

    /// <inheritdoc/>
    protected override IEnumerable<double> CircleCuts(Vec2 centre, double radius)
    {
        Vec2 d = B - A;
        double along = Vec2.Dot(centre - A, d) / Vec2.Dot(d, d);
        double off = (centre - At(along)).Length;
        if (off > radius)
        {
            // Beside the circle: still a cut level with it, so a shape whose edge runs along the line, or
            // just beside it, and stops there cuts the line at its corner.
            return [along];
        }

        double half = Math.Sqrt((radius * radius) - (off * off)) / Length;
        return [along - half, along, along + half];
    }

    /// <inheritdoc/>
    protected override IEnumerable<double> SegmentCuts(Vec2 a, Vec2 b)
    {
        Vec2 d = B - A, e = b - a, f = a - A;
        double cross = (d.X * e.Y) - (d.Y * e.X);
        if (Math.Abs(cross) < 1e-12)
        {
            return [];
        }

        double t = ((f.X * e.Y) - (f.Y * e.X)) / cross, u = ((f.X * d.Y) - (f.Y * d.X)) / cross;
        return u is >= -1e-6 and <= 1 + 1e-6 ? [t] : [];
    }
}

/// <summary>An arc, or a whole circle.</summary>
/// <param name="Centre">Its centre.</param>
/// <param name="Radius">Its radius.</param>
/// <param name="Start">Its start, degrees counter-clockwise from +X.</param>
/// <param name="Sweep">How far it runs, degrees counter-clockwise (up to 360).</param>
public sealed record ArcStroke(Vec2 Centre, double Radius, double Start, double Sweep) : Stroke
{
    /// <inheritdoc/>
    public override double Length => Radius * Sweep * Math.PI / 180;

    /// <inheritdoc/>
    public override Rect2 Bounds => Rect2.Centred(Centre, 2 * Radius, 2 * Radius);

    /// <inheritdoc/>
    public override Vec2 At(double t) => Centre + (Normal(t) * Radius);

    /// <inheritdoc/>
    public override Vec2 Normal(double t)
    {
        double a = (Start + (Sweep * t)) * Math.PI / 180;
        return new Vec2(Math.Cos(a), Math.Sin(a));
    }

    /// <inheritdoc/>
    protected override IEnumerable<double> CircleCuts(Vec2 centre, double radius)
    {
        Vec2 d = centre - Centre;
        double apart = d.Length;
        if (apart < 1e-9 || apart > Radius + radius || apart < Math.Abs(Radius - radius))
        {
            return [];
        }

        double towards = Math.Atan2(d.Y, d.X);
        double half = Math.Acos(Math.Clamp(((apart * apart) + (Radius * Radius) - (radius * radius)) / (2 * apart * Radius), -1, 1));
        return [Along(towards - half), Along(towards + half)];
    }

    /// <inheritdoc/>
    protected override IEnumerable<double> SegmentCuts(Vec2 a, Vec2 b)
    {
        Vec2 d = b - a;
        double along = Vec2.Dot(Centre - a, d) / Vec2.Dot(d, d);
        Vec2 foot = a + (d * along);
        double off = (foot - Centre).Length;
        if (off > Radius)
        {
            return [];
        }

        double half = Math.Sqrt((Radius * Radius) - (off * off)) / d.Length;
        return new[] { along - half, along + half }
            .Where(u => u is >= -1e-6 and <= 1 + 1e-6)
            .Select(u => a + (d * u) - Centre)
            .Select(v => Along(Math.Atan2(v.Y, v.X)));
    }

    /// <summary>How far along the arc the angle (radians) lies: over 1 when it is off the arc.</summary>
    private double Along(double angle)
    {
        double from = ((((angle * 180 / Math.PI) - Start) % 360) + 360) % 360;
        return from / Sweep;
    }
}
