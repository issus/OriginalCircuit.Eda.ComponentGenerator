using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>
/// Draws a footprint's non-copper graphics from its package and pads, in IPC zero orientation:
/// silkscreen on the body outline, broken clear of the pads, with a solid pin-1 triangle (or a bold
/// polarity bar on a polarised two-terminal part); assembly outline with a pin-1 chamfer; the
/// reference designator on the designator layer; courtyard, component outline and centre mark.
/// </summary>
public static class FootprintGraphics
{
    /// <summary>Draws the graphics.</summary>
    /// <param name="package">The package.</param>
    /// <param name="pads">The pads (silkscreen is kept clear of them; the courtyard encloses them).</param>
    /// <param name="courtyardExcess">The courtyard excess around the body and pads.</param>
    /// <param name="style">The footprint style.</param>
    /// <param name="snapCourtyard">Whether the courtyard's edges move out to the courtyard grid (the IPC levels); the manufacturer pattern's courtyard sits exactly at the excess.</param>
    public static IReadOnlyList<FootprintGraphic> Draw(PackageGeometry package, IReadOnlyList<Pad> pads, double courtyardExcess, FootprintStyle style, bool snapCourtyard = true)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
        ArgumentNullException.ThrowIfNull(style);
        var graphics = new List<FootprintGraphic>();
        graphics.AddRange(Silkscreen(package, pads, style));
        graphics.AddRange(Assembly(package, style));
        graphics.AddRange(Closed(FootprintLayer.TopCourtyard, CourtyardRect(package, pads, courtyardExcess, style, snapCourtyard).Corners, style.CourtyardLineWidth));
        graphics.AddRange(package.Round
            ? [Circle(FootprintLayer.TopComponentOutline, package.BodyRect.Width / 2, style.ComponentOutlineLineWidth)]
            : Closed(FootprintLayer.TopComponentOutline, BodyOutline(package), style.ComponentOutlineLineWidth));
        graphics.AddRange(Centroid(package, style));
        return graphics;
    }

    /// <summary>The body outline seen from above (nominal).</summary>
    public static IReadOnlyList<Vec2> BodyOutline(PackageGeometry package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Outline ?? package.BodyRect.Corners;
    }

    /// <summary>
    /// The courtyard rectangle: the largest body and every pad's bounding box grown by the excess
    /// (IPC-7351 §3.1.5 courtyard excess), moved out to the courtyard grid when <paramref name="snap"/>
    /// is set. Silkscreen is not part of the courtyard.
    /// </summary>
    public static Rect2 CourtyardRect(PackageGeometry package, IReadOnlyList<Pad> pads, double excess, FootprintStyle style, bool snap = true)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
        ArgumentNullException.ThrowIfNull(style);
        Rect2 extent = pads.Aggregate(package.BodyMaxRect, (r, p) => r.Union(p.Bounds)).Inflate(excess);
        return snap ? extent.SnapOutward(style.CourtyardGrid) : extent;
    }

    private static IEnumerable<FootprintGraphic> Centroid(PackageGeometry package, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        double half = Snap.Clean(Math.Min(style.CentroidMaxHalfLength, Math.Min(body.Width, body.Height) / 4));
        double w = style.CentroidLineWidth;
        yield return new FootprintLine(FootprintLayer.TopComponentCenter, new Vec2(-half, 0), new Vec2(half, 0), w);
        yield return new FootprintLine(FootprintLayer.TopComponentCenter, new Vec2(0, -half), new Vec2(0, half), w);
    }

    private static IEnumerable<FootprintGraphic> Assembly(PackageGeometry package, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        IReadOnlyList<Vec2> outline = BodyOutline(package);
        if (package.Polarised && package.Outline is null && !package.Round)
        {
            // Pin 1 is at the top left in IPC zero orientation: chamfer that corner.
            double c = Snap.Clean(Math.Min(style.AssemblyPin1ChamferMax, style.AssemblyPin1ChamferRatio * Math.Min(body.Width, body.Height)));
            outline =
            [
                new Vec2(body.Min.X, body.Max.Y - c), body.Min, new Vec2(body.Max.X, body.Min.Y), body.Max, new Vec2(body.Min.X + c, body.Max.Y),
            ];
        }

        if (package.Round)
        {
            yield return Circle(FootprintLayer.TopAssembly, body.Width / 2, style.AssemblyLineWidth);
        }
        else
        {
            foreach (FootprintGraphic g in Closed(FootprintLayer.TopAssembly, outline, style.AssemblyLineWidth))
            {
                yield return g;
            }
        }

        // The reference designator goes on the designator layer pair, sized to the body: up to four
        // characters along its longer side.
        bool vertical = body.Height > body.Width * 1.2;
        double along = vertical ? body.Height : body.Width, across = vertical ? body.Width : body.Height;
        double height = Math.Min(across * 0.6, along / (4 * 0.75));
        height = Snap.Down(Math.Clamp(height, style.AssemblyTextMinHeight, style.AssemblyTextMaxHeight), 0.05);
        double stroke = Snap.Clean(Math.Max(0.05, Snap.Nearest(height * style.AssemblyTextStrokeRatio, 0.01)));
        yield return new FootprintText(FootprintLayer.TopDesignator, FootprintText.DesignatorText, Vec2.Zero, height, stroke)
        {
            Rotation = vertical ? 90 : 0,
        };
    }

    private static IEnumerable<FootprintGraphic> Silkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        double w = style.SilkscreenLineWidth;
        double clear = style.SilkscreenToPadClearance + (w / 2);
        List<Rect2> keepouts = pads.Select(p => p.Bounds.Inflate(clear)).ToList();
        Rect2 body = package.BodyRect;

        if (TwoEnded(package))
        {
            foreach (FootprintGraphic g in TwoEndedSilkscreen(package, pads, keepouts, style))
            {
                yield return g;
            }

            yield break;
        }

        // The silkscreen lies on the body outline (nominal), broken where it would come near a pad.
        if (package.Round && Clear(body.Width / 2, keepouts, w))
        {
            yield return Circle(FootprintLayer.TopSilkscreen, body.Width / 2, w);
        }
        else
        {
            IReadOnlyList<Vec2> outline = BodyOutline(package);
            for (int i = 0; i < outline.Count; i++)
            {
                foreach ((Vec2 a, Vec2 b) in Clip(outline[i], outline[(i + 1) % outline.Count], keepouts, style.SilkscreenMinSegment))
                {
                    yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
                }
            }
        }

        if (package.Polarised && Pin1Triangle(package, pads, style) is FootprintPolygon triangle)
        {
            yield return triangle;
        }
    }

    /// <summary>
    /// A two-terminal part's silkscreen, its terminals at the left and right ends: the body's long
    /// edges, or where the pads leave too little of them, lines just clear of the pads along the
    /// body's length; the body's ends where they are clear; and on a polarised part a bold bar across
    /// the pin-1 (left) end, on the body's end or, where pad 1 covers that, beyond pad 1.
    /// </summary>
    private static IEnumerable<FootprintGraphic> TwoEndedSilkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, List<Rect2> keepouts, FootprintStyle style)
    {
        double w = style.SilkscreenLineWidth, min = style.SilkscreenMinSegment;
        Rect2 body = package.BodyRect;
        double bold = Math.Max(w, style.SilkscreenPolarityLineWidth);

        // The long edges: on the body, or moved out clear of the pads when the pads leave less than
        // a quarter of them.
        double top = body.Max.Y, bottom = body.Min.Y;
        if (Length(Clip(new Vec2(body.Min.X, top), new Vec2(body.Max.X, top), keepouts, min)) < body.Width / 4)
        {
            top = keepouts.Where(k => k.Min.X < body.Max.X && k.Max.X > body.Min.X).Select(k => k.Max.Y).Append(top).Max();
            bottom = keepouts.Where(k => k.Min.X < body.Max.X && k.Max.X > body.Min.X).Select(k => k.Min.Y).Append(bottom).Min();
        }

        // The polarity bar, on the body's pin-1 end if it is clear there, else beyond pad 1.
        double left = body.Min.X;
        if (package.Polarised)
        {
            List<Rect2> boldKeepouts = pads.Select(p => p.Bounds.Inflate(style.SilkscreenToPadClearance + (bold / 2))).ToList();
            if (Length(Clip(new Vec2(left, bottom), new Vec2(left, top), boldKeepouts, min)) < (top - bottom) - 1e-9)
            {
                Pad pin1 = pads.Where(p => p.Designator == "1").DefaultIfEmpty(pads.OrderBy(p => p.Centre.X).First()).First();
                left = Math.Min(left, pin1.Bounds.Min.X - style.SilkscreenToPadClearance - (bold / 2));
            }

            yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(new Vec2(left, bottom)), Clean(new Vec2(left, top)), bold);
        }

        foreach (double y in new[] { top, bottom })
        {
            foreach ((Vec2 a, Vec2 b) in Clip(new Vec2(left, y), new Vec2(body.Max.X, y), keepouts, min))
            {
                yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
            }
        }

        // The body's ends (the pin-1 end only when the bar is not drawn on it).
        foreach (double x in package.Polarised ? new[] { body.Max.X } : new[] { body.Min.X, body.Max.X })
        {
            foreach ((Vec2 a, Vec2 b) in Clip(new Vec2(x, bottom), new Vec2(x, top), keepouts, min))
            {
                yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
            }
        }
    }

    private static double Length(IEnumerable<(Vec2 A, Vec2 B)> segments) => segments.Sum(s => (s.B - s.A).Length);

    /// <summary>
    /// A solid triangle pointing at pin 1. It goes under the body where it fits clear of every pad,
    /// so a neighbouring part cannot hide it; otherwise outside the body, beyond pin 1.
    /// </summary>
    private static FootprintPolygon? Pin1Triangle(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        Pad? pin1 = pads.FirstOrDefault(p => p.Designator == package.Pin1Designator) ?? pads.FirstOrDefault(p => p.Designator == "1");
        if (pin1 is null)
        {
            return null;
        }

        double gap = style.SilkscreenToPadClearance, w = style.SilkscreenLineWidth;
        List<Rect2> keepouts = pads.Select(p => p.Bounds.Inflate(gap)).ToList();
        Vec2 c = pin1.Centre;
        Rect2 b = pin1.Bounds;
        double Reach(Vec2 d) => Math.Abs(d.X) > 0 ? b.Width / 2 : b.Height / 2;

        // Under the body: next to pin 1 on its inward side (or, for pins at points, on any side not
        // facing away from the body's centre), pointing at it. It may slide sideways by up to half
        // its size to stay under the body, but never moves past another pad: it stays within one
        // triangle's length of pin 1's pad.
        LeadRow? row = package.AllLeads.Where(x => x.Lead.Designator == pin1.Designator).Select(x => x.Row).FirstOrDefault();
        IEnumerable<Vec2> inward = row is not null
            ? [-row.Side.Outward()]
            : new[] { new Vec2(1, 0), new Vec2(0, -1), new Vec2(-1, 0), new Vec2(0, 1) }
                .Select(d => (d, dot: (d.X * -c.X) + (d.Y * -c.Y)))
                .Where(x => x.dot > -1e-9)
                .OrderByDescending(x => x.dot)
                .Select(x => x.d);
        List<Vec2> directions = inward.ToList();
        for (double size = style.SilkscreenPin1TriangleSize; size >= style.SilkscreenPin1TriangleMinSize - 1e-9; size -= 0.05)
        {
            foreach (Vec2 d in directions)
            {
                var across = new Vec2(-d.Y, d.X);
                double towardCentre = ((across.X * -c.X) + (across.Y * -c.Y)) >= 0 ? 1 : -1;
                List<double> slides = [0];
                for (int k = 1; k * 0.05 <= (size / 2) + 1e-9; k++)
                {
                    slides.Add(towardCentre * k * 0.05);
                    slides.Add(-towardCentre * k * 0.05);
                }

                for (double t = Reach(d) + gap; t <= Reach(d) + gap + size + 1e-9; t += 0.05)
                {
                    foreach (double slide in slides)
                    {
                        IReadOnlyList<Vec2> tri = Triangle(c + (d * t) + (across * slide), d, size);
                        if (tri.All(p => UnderBody(package, p, w)) && Clear(tri, keepouts))
                        {
                            return new FootprintPolygon(FootprintLayer.TopSilkscreen, tri.Select(Clean).ToList());
                        }
                    }
                }
            }
        }

        // Outside: beyond pin 1's pad on its outward side (left of the body for area arrays and pin
        // fields), pointing back at it, clear of the body outline and every pad.
        double s = style.SilkscreenPin1TriangleSize;
        Vec2 outward = row?.Side.Outward() ?? new Vec2(-1, 0);
        Vec2 from = row is not null ? c + (outward * (Reach(outward) + gap)) : new Vec2(package.BodyRect.Min.X - w, c.Y);
        for (int i = 0; i < 200; i++)
        {
            IReadOnlyList<Vec2> tri = Triangle(from + (outward * (0.05 * i)), outward, s);
            if (Clear(tri, keepouts) && !tri.Any(p => UnderBody(package, p, -w)))
            {
                return new FootprintPolygon(FootprintLayer.TopSilkscreen, tri.Select(Clean).ToList());
            }
        }

        return null;
    }

    /// <summary>A triangle with its tip at <paramref name="tip"/>, its base <paramref name="size"/> back along <paramref name="back"/> and as wide, counter-clockwise.</summary>
    private static IReadOnlyList<Vec2> Triangle(Vec2 tip, Vec2 back, double size)
    {
        Vec2 baseCentre = tip + (back * size);
        var across = new Vec2(-back.Y, back.X);
        List<Vec2> points = [tip, baseCentre + (across * (size / 2)), baseCentre - (across * (size / 2))];
        double turn = ((points[1].X - points[0].X) * (points[2].Y - points[0].Y)) - ((points[1].Y - points[0].Y) * (points[2].X - points[0].X));
        return turn >= 0 ? points : [points[0], points[2], points[1]];
    }

    /// <summary>Whether a point lies under the body, at least <paramref name="margin"/> inside its outline (a negative margin reaches outside it).</summary>
    private static bool UnderBody(PackageGeometry package, Vec2 p, double margin)
    {
        if (package.Round)
        {
            return p.Length <= (package.BodyRect.Width / 2) - margin + 1e-9;
        }

        if (package.Outline is { } outline)
        {
            // Inside the polygon and not within the margin of any edge.
            bool inside = false;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Vec2 a = outline[i], q = outline[j];
                if ((a.Y > p.Y) != (q.Y > p.Y) && p.X < ((q.X - a.X) * (p.Y - a.Y) / (q.Y - a.Y)) + a.X)
                {
                    inside = !inside;
                }
            }

            return margin <= 0 ? inside || EdgeDistance(outline, p) <= -margin : inside && EdgeDistance(outline, p) >= margin;
        }

        return package.BodyRect.Inflate(-margin).Contains(p);
    }

    private static double EdgeDistance(IReadOnlyList<Vec2> outline, Vec2 p)
    {
        double best = double.MaxValue;
        for (int i = 0; i < outline.Count; i++)
        {
            Vec2 a = outline[i], d = outline[(i + 1) % outline.Count] - a;
            double len2 = (d.X * d.X) + (d.Y * d.Y);
            double t = len2 == 0 ? 0 : Math.Clamp((((p.X - a.X) * d.X) + ((p.Y - a.Y) * d.Y)) / len2, 0, 1);
            best = Math.Min(best, (p - (a + (d * t))).Length);
        }

        return best;
    }

    /// <summary>Whether a triangle misses every keepout rectangle (separating axes: the rectangle's two and the triangle's three).</summary>
    private static bool Clear(IReadOnlyList<Vec2> tri, IReadOnlyList<Rect2> keepouts) => keepouts.All(k =>
    {
        Rect2 tb = Rect2.Bounding(tri);
        if (!tb.Overlaps(k))
        {
            return true;
        }

        IReadOnlyList<Vec2> corners = k.Corners;
        for (int i = 0; i < 3; i++)
        {
            Vec2 a = tri[i], e = tri[(i + 1) % 3] - a;
            var n = new Vec2(e.Y, -e.X); // Outward for a counter-clockwise triangle.
            if (corners.All(q => ((q.X - a.X) * n.X) + ((q.Y - a.Y) * n.Y) >= -1e-9))
            {
                return true;
            }
        }

        return false;
    });

    /// <summary>
    /// Whether the package is a two-terminal part with its terminals at the left and right ends (lead
    /// rows, or two pins on the X axis such as an axial part).
    /// </summary>
    private static bool TwoEnded(PackageGeometry package) =>
        (package.Rows.Count == 2 && package.Rows.All(r => r.Leads.Count == 1) && package.ExposedPads.Count == 0
            && package.Rows.Select(r => r.Side).Order().SequenceEqual([PackageSide.Left, PackageSide.Right]))
        || (!package.Round && package.Rows.Count == 0 && package.Points.Count == 2 && package.Points.All(p => Math.Abs(p.Centre.Y) < 1e-9));


    /// <summary>A full circle about the origin.</summary>
    private static FootprintArc Circle(FootprintLayer layer, double radius, double width) =>
        new(layer, Vec2.Zero, Snap.Clean(radius), 0, 360, width);

    /// <summary>Whether a circle about the origin, drawn <paramref name="width"/> wide, misses every keepout.</summary>
    private static bool Clear(double radius, IReadOnlyList<Rect2> keepouts, double width) =>
        keepouts.All(k =>
        {
            // The nearest and farthest points of the rectangle from the origin.
            double nx = Math.Clamp(0, k.Min.X, k.Max.X), ny = Math.Clamp(0, k.Min.Y, k.Max.Y);
            double fx = Math.Max(Math.Abs(k.Min.X), Math.Abs(k.Max.X)), fy = Math.Max(Math.Abs(k.Min.Y), Math.Abs(k.Max.Y));
            double near = Math.Sqrt((nx * nx) + (ny * ny)), far = Math.Sqrt((fx * fx) + (fy * fy));
            return far < radius - (width / 2) || near > radius + (width / 2);
        });

    private static IEnumerable<FootprintGraphic> Closed(FootprintLayer layer, IReadOnlyList<Vec2> points, double width)
    {
        for (int i = 0; i < points.Count; i++)
        {
            yield return new FootprintLine(layer, Clean(points[i]), Clean(points[(i + 1) % points.Count]), width);
        }
    }

    /// <summary>The parts of segment a–b outside every keepout rectangle, at least <paramref name="minLength"/> long.</summary>
    public static IEnumerable<(Vec2 A, Vec2 B)> Clip(Vec2 a, Vec2 b, IReadOnlyList<Rect2> keepouts, double minLength)
    {
        ArgumentNullException.ThrowIfNull(keepouts);
        var free = new List<(double T0, double T1)> { (0, 1) };
        Vec2 d = b - a;
        foreach (Rect2 k in keepouts)
        {
            if (Inside(a, d, k) is not (double t0, double t1))
            {
                continue;
            }

            var next = new List<(double, double)>();
            foreach ((double f0, double f1) in free)
            {
                if (t1 <= f0 || t0 >= f1)
                {
                    next.Add((f0, f1));
                    continue;
                }

                if (t0 > f0)
                {
                    next.Add((f0, t0));
                }

                if (t1 < f1)
                {
                    next.Add((t1, f1));
                }
            }

            free = next;
        }

        double length = d.Length;
        foreach ((double t0, double t1) in free)
        {
            if ((t1 - t0) * length >= minLength - 1e-9)
            {
                yield return (a + (d * t0), a + (d * t1));
            }
        }
    }

    /// <summary>Liang–Barsky: the parameter range of a + t·d inside rectangle k, if any.</summary>
    private static (double, double)? Inside(Vec2 a, Vec2 d, Rect2 k)
    {
        double t0 = 0, t1 = 1;
        double[] p = [-d.X, d.X, -d.Y, d.Y];
        double[] q = [a.X - k.Min.X, k.Max.X - a.X, a.Y - k.Min.Y, k.Max.Y - a.Y];
        for (int i = 0; i < 4; i++)
        {
            if (Math.Abs(p[i]) < 1e-12)
            {
                if (q[i] <= 0)
                {
                    return null;
                }

                continue;
            }

            double t = q[i] / p[i];
            if (p[i] < 0)
            {
                t0 = Math.Max(t0, t);
            }
            else
            {
                t1 = Math.Min(t1, t);
            }
        }

        return t0 < t1 ? (t0, t1) : null;
    }

    private static Vec2 Clean(Vec2 v) => new(Snap.Clean(v.X), Snap.Clean(v.Y));
}
