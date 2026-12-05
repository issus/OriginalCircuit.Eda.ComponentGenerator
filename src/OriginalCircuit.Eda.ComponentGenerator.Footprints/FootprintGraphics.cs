using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>
/// Draws a footprint's non-copper graphics from its package and pads, in IPC zero orientation:
/// silkscreen outline clear of the pads with a pin-1 dot, assembly outline with a pin-1 chamfer
/// and the reference designator, courtyard, component outline and component centre mark.
/// </summary>
public static class FootprintGraphics
{
    /// <summary>Draws the graphics.</summary>
    /// <param name="package">The package.</param>
    /// <param name="pads">The pads (silkscreen is kept clear of them; the courtyard encloses them).</param>
    /// <param name="courtyardExcess">The courtyard excess around the body and pads.</param>
    /// <param name="style">The footprint style.</param>
    public static IReadOnlyList<FootprintGraphic> Draw(PackageGeometry package, IReadOnlyList<Pad> pads, double courtyardExcess, FootprintStyle style)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
        ArgumentNullException.ThrowIfNull(style);
        var graphics = new List<FootprintGraphic>();
        graphics.AddRange(Silkscreen(package, pads, style));
        graphics.AddRange(Assembly(package, style));
        graphics.AddRange(Closed(FootprintLayer.TopCourtyard, CourtyardRect(package, pads, courtyardExcess, style).Corners, style.CourtyardLineWidth));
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
    /// The courtyard rectangle: the body and pads grown by the excess (IPC-7351 §3.1.5 courtyard
    /// excess) and moved out to the courtyard grid. Silkscreen is not part of the courtyard.
    /// </summary>
    public static Rect2 CourtyardRect(PackageGeometry package, IReadOnlyList<Pad> pads, double excess, FootprintStyle style)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
        ArgumentNullException.ThrowIfNull(style);
        Rect2 extent = pads.Aggregate(package.BodyMaxRect, (r, p) => r.Union(p.Bounds));
        return extent.Inflate(excess).SnapOutward(style.CourtyardGrid);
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

        // Size the designator to the body: up to four characters along its longer side.
        bool vertical = body.Height > body.Width * 1.2;
        double along = vertical ? body.Height : body.Width, across = vertical ? body.Width : body.Height;
        double height = Math.Min(across * 0.6, along / (4 * 0.75));
        height = Snap.Down(Math.Clamp(height, style.AssemblyTextMinHeight, style.AssemblyTextMaxHeight), 0.05);
        double stroke = Snap.Clean(Math.Max(0.05, Snap.Nearest(height * style.AssemblyTextStrokeRatio, 0.01)));
        yield return new FootprintText(FootprintLayer.TopAssembly, FootprintText.DesignatorText, Vec2.Zero, height, stroke)
        {
            Rotation = vertical ? 90 : 0,
        };
    }

    private static IEnumerable<FootprintGraphic> Silkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        double w = style.SilkscreenLineWidth;
        double clear = style.SilkscreenToPadClearance + (w / 2);
        List<Rect2> keepouts = pads.Select(p => p.Bounds.Inflate(clear)).ToList();

        if (IsTwoTerminal(package))
        {
            // Two-terminal parts (as v2 draws them): an outline round the body and both pads, open
            // across each pad's end so the toe fillets stay visible. A polarised part closes the
            // outline across the pin-1 end (on the left in IPC zero orientation) instead of a dot.
            Rect2 enclosure = pads.Aggregate(package.BodyMaxRect, (r, p) => r.Union(p.Bounds)).Inflate(clear);
            double far = enclosure.Width + enclosure.Height;
            List<Rect2> ends = pads.Select(p => p.Bounds.Inflate(clear)).Select(k => k.Inflate(far, 0)).ToList();
            IReadOnlyList<Vec2> c = enclosure.Corners;
            for (int i = 0; i < c.Count; i++)
            {
                Vec2 a = c[i], b = c[(i + 1) % c.Count];
                bool alongTerminals = Math.Abs(a.Y - b.Y) < 1e-9;
                bool pin1End = package.Polarised && !alongTerminals && Math.Abs(a.X - enclosure.Min.X) < 1e-9;
                foreach ((Vec2 s, Vec2 e) in Clip(a, b, alongTerminals || pin1End ? [] : ends, style.SilkscreenMinSegment))
                {
                    yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(s), Clean(e), w);
                }
            }
        }
        else if (package.Round && Clear(package.BodyMaxRect.Width / 2 + (w / 2), keepouts, w))
        {
            // A radial part: a circle just outside the body, when no pad crosses it.
            yield return Circle(FootprintLayer.TopSilkscreen, package.BodyMaxRect.Width / 2 + (w / 2), w);
        }
        else
        {
            // Draw just outside the largest body so the ink does not sit on the part, clear of the pads.
            IReadOnlyList<Vec2> corners = package.BodyMaxRect.Inflate(w / 2).Corners;
            for (int i = 0; i < corners.Count; i++)
            {
                foreach ((Vec2 a, Vec2 b) in Clip(corners[i], corners[(i + 1) % corners.Count], keepouts, style.SilkscreenMinSegment))
                {
                    yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
                }
            }
        }

        if (package.Rows.Count == 0 && package.Points.Count > 0 && package.Polarised)
        {
            // Pin 1 of an area array or a pin field is under the body: mark it outside the outline's
            // left side, level with pin 1 (row A of a BGA). Where a pad lies there (an axial part's
            // pin 1), it goes beyond that pad instead.
            double r = style.SilkscreenPin1DotDiameter / 2;
            Rect2 body = package.BodyMaxRect;
            var centre = new Vec2(body.Min.X - w - style.SilkscreenToPadClearance - r, package.Pin1Position.Y);
            for (int i = 0; i < keepouts.Count && keepouts.Where(k => k.Inflate(r).Contains(centre)).Select(k => (Rect2?)k).FirstOrDefault() is { } k; i++)
            {
                centre = new Vec2(k.Min.X - r, centre.Y);
            }

            yield return new FootprintArc(FootprintLayer.TopSilkscreen, Clean(centre), Snap.Clean(r / 2), 0, 360, Snap.Clean(r));
        }
        else if (package.Polarised && !IsTwoTerminal(package) && pads.FirstOrDefault(p => p.Designator == "1") is Pad pin1)
        {
            yield return Pin1Dot(package, pin1, keepouts, style);
        }
    }

    /// <summary>
    /// The pin-1 dot: beyond pin 1's pad, on the pad's outward side, clear of every pad. A dot is
    /// an arc of half its radius drawn with a stroke as wide as its radius.
    /// </summary>
    private static FootprintArc Pin1Dot(PackageGeometry package, Pad pin1, IReadOnlyList<Rect2> keepouts, FootprintStyle style)
    {
        double r = style.SilkscreenPin1DotDiameter / 2;
        LeadRow? row = package.AllLeads.Where(x => x.Lead.Designator == "1").Select(x => x.Row).FirstOrDefault();
        Vec2 outward = row?.Side.Outward() ?? new Vec2(-1, 0);
        Rect2 b = pin1.Bounds;
        double reach = Math.Abs(outward.X) > 0 ? b.Width / 2 : b.Height / 2;
        Vec2 centre = pin1.Centre + (outward * (reach + style.SilkscreenToPadClearance + r));

        // Keep moving outward if a neighbouring keepout still covers the dot.
        for (int i = 0; i < 20 && keepouts.Any(k => k.Inflate(r).Contains(centre)); i++)
        {
            centre += outward * 0.05;
        }

        return new FootprintArc(FootprintLayer.TopSilkscreen, Clean(centre), Snap.Clean(r / 2), 0, 360, Snap.Clean(r));
    }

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

    /// <summary>Whether the package is a two-terminal part with its terminals at the left and right ends.</summary>
    private static bool IsTwoTerminal(PackageGeometry package) =>
        package.Rows.Count == 2 && package.Rows.All(r => r.Leads.Count == 1) && package.ExposedPads.Count == 0
        && package.Rows.Select(r => r.Side).Order().SequenceEqual([PackageSide.Left, PackageSide.Right]);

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
