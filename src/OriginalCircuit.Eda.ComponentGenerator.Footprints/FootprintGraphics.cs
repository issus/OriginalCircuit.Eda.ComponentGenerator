using OriginalCircuit.Eda.ComponentGenerator.Definitions;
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
    /// <param name="pads">The pads (silkscreen is kept clear of those with copper on the top; the courtyard encloses them all).</param>
    /// <param name="courtyardExcess">The courtyard excess around the body and pads.</param>
    /// <param name="style">The footprint style.</param>
    /// <param name="snapCourtyard">Whether the courtyard's edges move out to the courtyard grid (the IPC levels); the manufacturer pattern's courtyard sits exactly at the excess.</param>
    /// <param name="openings">The land pattern's separate mask and paste openings; true-shape clipping keeps silkscreen out of the mask's.</param>
    /// <param name="notes">Collects notes for the report: how much of each inner outline silkscreen shows, and a pin-1 dot moved clear of the pads.</param>
    /// <param name="warn">Takes a warning about a pin-1 mark that can't go where the definition asks.</param>
    public static IReadOnlyList<FootprintGraphic> Draw(PackageGeometry package, IReadOnlyList<Pad> pads, double courtyardExcess, FootprintStyle style, bool snapCourtyard = true, IReadOnlyList<FootprintGraphic>? openings = null, ICollection<string>? notes = null, Action<string>? warn = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
        ArgumentNullException.ThrowIfNull(style);
        var graphics = new List<FootprintGraphic>();

        // Everything but the courtyard is drawn on the top: a pad on the bottom of the board neither
        // breaks the silkscreen nor carries its marks. The one courtyard takes in every pad.
        IReadOnlyList<Pad> all = pads;
        pads = [.. all.Where(p => !p.Bottom)];
        FootprintStyle silkscreenStyle = SilkscreenStyle(package, style);
        IReadOnlyList<RoundedShape> shapes = package.InnerOutlines.Count > 0 || package.ClipToShapes
            ? ShapeDrawing.KeepClear(package, pads, openings ?? [], silkscreenStyle.SilkscreenToPadClearance, silkscreenStyle.SilkscreenLineWidth)
            : [];
        List<FootprintGraphic> silkscreen = [.. Silkscreen(package, pads, silkscreenStyle, shapes, PlacedDot(package, pads, silkscreenStyle, openings ?? [], notes, warn), warn)];

        // Areas without silkscreen (request 20261224-0650): the true-shape clipping has kept out of them already.
        List<RoundedShape> clearAreas = package.ClipToShapes ? [] : [.. ShapeDrawing.ClearAreas(package, silkscreenStyle.SilkscreenLineWidth)];
        IEnumerable<FootprintGraphic> OutsideAreas(FootprintGraphic g) => clearAreas.Count == 0 ? [g] : ShapeDrawing.Outside(g, clearAreas, silkscreenStyle.SilkscreenLineWidth, silkscreenStyle.SilkscreenMinSegment);
        silkscreen = [.. silkscreen.SelectMany(OutsideAreas)];
        graphics.AddRange(silkscreen);
        graphics.AddRange(Assembly(package, pads, style));
        Rect2 courtyard = AroundPaste(CourtyardRect(package, all, courtyardExcess, style, snapCourtyard), openings ?? [], style, snapCourtyard, notes);
        if (silkscreen.Count > 0 && style.CourtyardSilkscreenFamilies.Contains(package.Family, StringComparer.Ordinal))
        {
            // The profile's families whose courtyard takes in the silkscreen too (a PLCC LED's cathode bar
            // beyond its cathode pad; request 20261214-0230).
            Rect2 marks = silkscreen.Select(g => g.Bounds).Aggregate((a, b) => a.Union(b));
            courtyard = snapCourtyard ? courtyard.Union(marks).SnapOutward(style.CourtyardGrid) : courtyard.Union(marks);
        }
        else if (silkscreen.Count > 0 && TwoEnded(package))
        {
            // A two-terminal part's polarity bar stays inside the courtyard: where it lies beyond pad
            // 1 it takes the courtyard out with it (request 20261217-0200 for dfn, 20261217-0300 for
            // sod, do-214, chip-diode and the other two-ended families). On a two-terminal no-lead part
            // (Comchip SOD-923F, SOD-523F, whose pads are wider than the body) the outline lines are
            // cut back to the courtyard too, or left off where nothing of them is left.
            double thin = style.SilkscreenLineWidth;
            Rect2[] marks = [.. silkscreen.Where(g => g is not FootprintLine { Width: var lw } || lw > thin + 1e-9).Select(g => g.Bounds)];
            if (marks.Length > 0 && marks.Any(b => !courtyard.Contains(b.Min, 1e-6) || !courtyard.Contains(b.Max, 1e-6)))
            {
                Rect2 grown = marks.Aggregate(courtyard, (a, b) => a.Union(b));
                courtyard = snapCourtyard ? grown.SnapOutward(style.CourtyardGrid) : grown;
            }

            if (package.Family == "dfn")
            {
                Rect2 inside = courtyard.Inflate(-thin / 2);
                var kept = new List<FootprintGraphic>();
                foreach (FootprintGraphic g in silkscreen)
                {
                    if (g is FootprintLine line && line.Width <= thin + 1e-9)
                    {
                        if (ClipToRect(line.Start, line.End, inside) is (Vec2 a, Vec2 b) && (b - a).Length >= style.SilkscreenMinSegment - 1e-9)
                        {
                            kept.Add(line with { Start = Clean(a), End = Clean(b) });
                        }
                    }
                    else
                    {
                        kept.Add(g);
                    }
                }

                graphics.RemoveRange(0, silkscreen.Count);
                graphics.InsertRange(0, kept);
            }
        }

        // A switch's actuator and other shapes inside the outline (request 20261223-0305).
        ShapeDrawing.AddInnerOutlines(package, graphics, shapes, silkscreenStyle, notes);

        graphics.AddRange(Closed(FootprintLayer.TopCourtyard, courtyard.Corners, style.CourtyardLineWidth));
        graphics.AddRange(package.Round
            ? [Circle(FootprintLayer.TopComponentOutline, package.BodyRect.Width / 2, style.ComponentOutlineLineWidth)]
            : Closed(FootprintLayer.TopComponentOutline, BodyOutline(package), style.ComponentOutlineLineWidth));
        graphics.AddRange(Centroid(package, style));
        foreach (IReadOnlyList<Vec2> hole in package.BoardHoles)
        {
            // The hole is cut through the board, and outlined on the assembly layer so it shows on
            // assembly drawings.
            graphics.Add(new FootprintPolygon(FootprintLayer.BoardCutout, hole));
            graphics.AddRange(Closed(FootprintLayer.TopAssembly, hole, style.AssemblyLineWidth));
        }

        // The maker's keep-out areas (requests 20261222-0846, 20261224-0558): keep-out regions, nothing else.
        graphics.AddRange(package.Keepouts.Select(k => new FootprintPolygon(k.Layer, k.Outline) { Bars = k.Bars }));

        if (package.BoardEdge is BoardEdge edge)
        {
            // The board edge across the part, as far as the courtyard reaches: on the assembly layer
            // whole, and on silkscreen where it is clear of the pads.
            (Vec2 a, Vec2 b) = edge.Vertical
                ? (new Vec2(edge.At, courtyard.Min.Y), new Vec2(edge.At, courtyard.Max.Y))
                : (new Vec2(courtyard.Min.X, edge.At), new Vec2(courtyard.Max.X, edge.At));
            graphics.Add(new FootprintLine(FootprintLayer.TopAssembly, Clean(a), Clean(b), style.AssemblyLineWidth));
            if (package.ClipToShapes)
            {
                graphics.AddRange(ShapeDrawing.Runs([new LineStroke(a, b)], closed: false, shapes, style.SilkscreenMinSegment, 0)
                    .SelectMany(r => ShapeDrawing.Graphics(FootprintLayer.TopSilkscreen, r, style.SilkscreenLineWidth)));
                return graphics;
            }

            double clear = style.SilkscreenToPadClearance + (style.SilkscreenLineWidth / 2);
            List<Rect2> padsOut = [.. pads.Select(p => p.Bounds.Inflate(clear)), .. package.BoardHoles.Select(h => Rect2.Bounding(h).Inflate(clear))];
            foreach ((Vec2 from, Vec2 to) in Clip(a, b, padsOut, style.SilkscreenMinSegment))
            {
                graphics.AddRange(OutsideAreas(new FootprintLine(FootprintLayer.TopSilkscreen, Clean(from), Clean(to), style.SilkscreenLineWidth)));
            }
        }

        return graphics;
    }

    /// <summary>The part of segment a–b inside <paramref name="r"/> (Liang–Barsky), or null when none of it is.</summary>
    private static (Vec2 A, Vec2 B)? ClipToRect(Vec2 a, Vec2 b, Rect2 r)
    {
        double t0 = 0, t1 = 1;
        Vec2 d = b - a;
        foreach ((double p, double q) in new[] { (-d.X, a.X - r.Min.X), (d.X, r.Max.X - a.X), (-d.Y, a.Y - r.Min.Y), (d.Y, r.Max.Y - a.Y) })
        {
            if (Math.Abs(p) < 1e-12)
            {
                if (q < -1e-9)
                {
                    return null;
                }

                continue;
            }

            double t = q / p;
            if (p < 0)
            {
                t0 = Math.Max(t0, t);
            }
            else
            {
                t1 = Math.Min(t1, t);
            }
        }

        return t0 <= t1 + 1e-12 ? (a + (d * t0), a + (d * t1)) : null;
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
        Rect2 extent = pads.Aggregate(package.Extent is Rect2 reach ? package.BodyMaxRect.Union(reach) : package.BodyMaxRect, (r, p) => r.Union(p.Bounds));
        extent = package.BoardHoles.Aggregate(extent, (r, h) => r.Union(Rect2.Bounding(h))).Inflate(excess);
        return snap ? extent.SnapOutward(style.CourtyardGrid) : extent;
    }

    /// <summary>
    /// The courtyard taken out to the paste openings that reach past it, on either side of the board,
    /// so that no neighbouring part is placed on printed paste (request 20261224-0820: Samtec ERF8's
    /// overprint round its plated holes). It ends at the opening, with no excess of its own: a
    /// courtyard that holds the openings already stays as it is.
    /// </summary>
    private static Rect2 AroundPaste(Rect2 courtyard, IReadOnlyList<FootprintGraphic> openings, FootprintStyle style, bool snap, ICollection<string>? notes)
    {
        Rect2 grown = openings.Where(g => g.Layer is FootprintLayer.TopPaste or FootprintLayer.BottomPaste)
            .Select(g => g.Bounds).Where(b => !courtyard.Contains(b.Min, 1e-6) || !courtyard.Contains(b.Max, 1e-6))
            .Aggregate(courtyard, (r, b) => r.Union(b));
        if (grown == courtyard)
        {
            return courtyard;
        }

        double past = new[] { courtyard.Min.X - grown.Min.X, courtyard.Min.Y - grown.Min.Y, grown.Max.X - courtyard.Max.X, grown.Max.Y - courtyard.Max.Y }.Max();
        notes?.Add(FormattableString.Invariant($"courtyard taken out to hold the paste openings, which would reach up to {Snap.Clean(past)} mm past it."));
        return snap ? grown.SnapOutward(style.CourtyardGrid) : grown;
    }

    private static IEnumerable<FootprintGraphic> Centroid(PackageGeometry package, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        double half = Snap.Clean(Math.Min(style.CentroidMaxHalfLength, Math.Min(body.Width, body.Height) / 4));
        double w = style.CentroidLineWidth;
        yield return new FootprintLine(FootprintLayer.TopComponentCenter, new Vec2(-half, 0), new Vec2(half, 0), w);
        yield return new FootprintLine(FootprintLayer.TopComponentCenter, new Vec2(0, -half), new Vec2(0, half), w);
    }

    private static IEnumerable<FootprintGraphic> Assembly(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        IReadOnlyList<Vec2> outline = BodyOutline(package);
        if (package.Polarised && package.Outline is null && !package.Round)
        {
            // Chamfer the corner at pin 1: the top left in IPC zero orientation, unless pad 1 is elsewhere.
            double c = Snap.Clean(Math.Min(style.AssemblyPin1ChamferMax, style.AssemblyPin1ChamferRatio * Math.Min(body.Width, body.Height)));
            outline =
            [
                new Vec2(body.Min.X, body.Max.Y - c), body.Min, new Vec2(body.Max.X, body.Min.Y), body.Max, new Vec2(body.Min.X + c, body.Max.Y),
            ];
            if (TwoEnded(package))
            {
                if (MarkOnRight(package))
                {
                    // The cathode of an LED numbered anode first is at the right: chamfer that end.
                    outline = [.. outline.Select(v => new Vec2(-v.X, v.Y)).Reverse()];
                }
            }
            else if (MarkedPad(package, pads) is Pad pin1)
            {
                if (MidEdge(package, pads.Count, pin1) is Vec2 notchSide)
                {
                    // Pad 1 in the middle of an edge (Susumu PS power dividers' In; request
                    // 20261219-1600 item 4): a V notch in that edge over it, not a corner chamfer.
                    outline = Notched(body, notchSide, notchSide.X != 0 ? pin1.Centre.Y : pin1.Centre.X, c);
                }
                else
                {
                    // The corner nearest pad 1 (or the cathode's pad, below), as the silkscreen chamfer takes
                    // it: pin 1 need not be at the top left (Diodes PowerDI5's cathode tab; request 20261212-2230).
                    Vec2 corner = body.Corners.OrderBy(k => (k - pin1.Centre).Length).ThenBy(k => k.X).ThenByDescending(k => k.Y).First();
                    if (corner.X > body.Centre.X)
                    {
                        outline = [.. outline.Select(v => new Vec2((2 * body.Centre.X) - v.X, v.Y)).Reverse()];
                    }

                    if (corner.Y < body.Centre.Y)
                    {
                        outline = [.. outline.Select(v => new Vec2(v.X, (2 * body.Centre.Y) - v.Y)).Reverse()];
                    }
                }
            }
        }

        if (package.CanDiameter is double canDiameter)
        {
            // A V-chip's can, inside its seat plate's outline (both positive corners chamfered).
            yield return Circle(FootprintLayer.TopAssembly, canDiameter / 2, style.AssemblyLineWidth);
        }

        if (package.Round)
        {
            yield return Circle(FootprintLayer.TopAssembly, body.Width / 2, style.AssemblyLineWidth);
            if (CathodeChord(package, pads, style) is (Vec2 toward, double distance))
            {
                // The silkscreen's cathode chord, so the assembly drawing shows the polarity too.
                IReadOnlyList<Vec2> segment = CircularSegment(body.Width / 2, toward, distance);
                yield return new FootprintLine(FootprintLayer.TopAssembly, segment[0], segment[^1], style.AssemblyLineWidth);
            }
        }
        else
        {
            foreach (FootprintGraphic g in Closed(FootprintLayer.TopAssembly, outline, style.AssemblyLineWidth))
            {
                yield return g;
            }
        }

        foreach (IReadOnlyList<Vec2> lead in package.LeadOutlines)
        {
            for (int i = 0; i + 1 < lead.Count; i++)
            {
                yield return new FootprintLine(FootprintLayer.TopAssembly, Clean(lead[i]), Clean(lead[i + 1]), style.AssemblyLineWidth);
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

    /// <summary>
    /// The style the silkscreen is drawn with: the profile's, with the small-part pad clearance on a
    /// part whose body is no longer than the profile's small-part length (EIA 0201 and smaller;
    /// request 20261212-2100), wherever silkscreen keeps clear of the pads.
    /// </summary>
    private static FootprintStyle SilkscreenStyle(PackageGeometry package, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        if (Math.Max(body.Width, body.Height) > style.SilkscreenSmallPartMaxLength + 1e-9)
        {
            return style;
        }

        FootprintStyle small = style.Copy();
        small.SilkscreenToPadClearance = Math.Min(style.SilkscreenToPadClearance, style.SilkscreenSmallPartPadClearance);
        return small;
    }

    private static IEnumerable<FootprintGraphic> Silkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style, IReadOnlyList<RoundedShape> shapes, Vec2? placedDot, Action<string>? warn)
    {
        double w = style.SilkscreenLineWidth;
        double clear = style.SilkscreenToPadClearance + (w / 2);
        List<Rect2> keepouts = [.. pads.Select(p => p.Bounds.Inflate(clear)), .. package.BoardHoles.Select(h => Rect2.Bounding(h).Inflate(clear))];
        Rect2 body = package.BodyRect;

        // A V-chip: its seat plate, the can on it and the can's negative mark (request 20261213-2100).
        if (package.CanDiameter is double can)
        {
            foreach (FootprintGraphic g in CanSilkscreen(package, pads, keepouts, style, can))
            {
                yield return g;
            }

            yield break;
        }

        if (TwoEnded(package))
        {
            // The polarity bar goes at the cathode's end: pin 1's, unless the part is numbered
            // anode first. It is drawn at the left, then mirrored for a mark at the right.
            bool right = MarkOnRight(package);
            Vec2 Flip(Vec2 v) => right ? new Vec2(-v.X, v.Y) : v;
            IReadOnlyList<Pad> drawn = right ? [.. pads.Select(p => p with { Centre = Flip(p.Centre), Rotation = -p.Rotation, Outline = p.Outline?.Select(v => new Vec2(-v.X, v.Y)).ToArray() })] : pads;
            List<Rect2> flipped = right ? [.. keepouts.Select(k => Rect2.Bounding([Flip(k.Min), Flip(k.Max)]))] : keepouts;
            foreach (FootprintGraphic g in TwoEndedSilkscreen(package, drawn, flipped, style, package.PolarityDesignator ?? "1"))
            {
                if (!package.SilkscreenOutline && !ShapeDrawing.IsMark(g, w))
                {
                    continue;
                }

                yield return g is FootprintLine line ? line with { Start = Flip(line.Start), End = Flip(line.End) } : g;
            }

            yield break;
        }

        // The silkscreen lies on the body outline (nominal), broken where it would come near a pad:
        // a round body's circle into arcs clear of them. The definition may leave it off.
        if (package.SilkscreenOutline && package.Round)
        {
            double r = body.Width / 2;
            foreach ((double start, double sweep) in FreeArcs(r, keepouts, style.SilkscreenMinSegment))
            {
                yield return sweep >= 360 ? Circle(FootprintLayer.TopSilkscreen, r, w) : new FootprintArc(FootprintLayer.TopSilkscreen, Vec2.Zero, Snap.Clean(r), Snap.Clean(start), Snap.Clean(sweep), w);
            }
        }
        else if (package.SilkscreenOutline && package.ClipToShapes)
        {
            // Clipped to the pads' and holes' true shapes (request 20261223-0335 item 2: the round peg
            // holes just inside C&K PTS820J's outline).
            IReadOnlyList<Vec2> corners = BodyOutline(package);
            List<Stroke> path = [.. corners.Select((c, i) => new LineStroke(c, corners[(i + 1) % corners.Count]))];
            foreach (FootprintGraphic g in ShapeDrawing.Runs(path, closed: true, shapes, style.SilkscreenMinSegment, 0).SelectMany(r => ShapeDrawing.Graphics(FootprintLayer.TopSilkscreen, r, w)))
            {
                yield return g;
            }
        }
        else if (package.SilkscreenOutline)
        {
            IReadOnlyList<Vec2> outline = BodyOutline(package);
            for (int i = 0; i < outline.Count; i++)
            {
                Vec2 start = outline[i], end = outline[(i + 1) % outline.Count];
                List<(Vec2 A, Vec2 B)> segments = Clip(start, end, keepouts, style.SilkscreenMinSegment).ToList();

                // An edge the pads all but cover (a small no-lead part's, under its corner pads and
                // exposed pad) moves out just clear of them, if that is near, so the body stays outlined.
                if (package.Outline is null && Length(segments) < (end - start).Length / 4
                    && MovedClear(start, end, keepouts, style.SilkscreenMaxOutlineShift) is (Vec2 movedStart, Vec2 movedEnd))
                {
                    segments = Clip(movedStart, movedEnd, keepouts, style.SilkscreenMinSegment).ToList();
                }

                foreach ((Vec2 a, Vec2 b) in segments)
                {
                    yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
                }
            }
        }

        // The leads over the board outside the body (a right-angle header's posts), clear of the pads.
        foreach (IReadOnlyList<Vec2> lead in package.LeadOutlines)
        {
            if (package.ClipToShapes)
            {
                List<Stroke> path = [.. lead.Zip(lead.Skip(1), (a, b) => new LineStroke(a, b))];
                foreach (FootprintGraphic g in ShapeDrawing.Runs(path, closed: false, shapes, style.SilkscreenMinSegment, 0).SelectMany(r => ShapeDrawing.Graphics(FootprintLayer.TopSilkscreen, r, w)))
                {
                    yield return g;
                }

                continue;
            }

            for (int i = 0; i + 1 < lead.Count; i++)
            {
                foreach ((Vec2 a, Vec2 b) in Clip(lead[i], lead[i + 1], keepouts, style.SilkscreenMinSegment))
                {
                    yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
                }
            }
        }

        // A polarised round body (a radial can): a filled segment on the cathode side, under the body,
        // as the stripe sits on the sleeve, in place of the pin-1 dot (request 20261212-2330).
        if (CathodeChord(package, pads, style) is (Vec2 toward, double distance))
        {
            yield return new FootprintPolygon(FootprintLayer.TopSilkscreen, CircularSegment(body.Width / 2, toward, distance));
            yield break;
        }

        // Where the segment doesn't fit (a small can on formed leads), the dot goes inside the
        // outline beside the cathode's pad, or is left off: a dot beyond the pad fell outside the
        // can and its courtyard (request 20261216-2300).
        if (package.Round && package.Polarised && MarkedPad(package, pads) is Pad marked)
        {
            if (InsideDot(package, marked, keepouts, style) is FootprintArc inside)
            {
                yield return inside;
            }

            yield break;
        }

        // Pin 1: a dot outside the body, and a filled chamfer under it where one fits clear of the pads.
        if (package.Polarised && package.PolarityBar && MarkedPad(package, pads) is Pad cathode)
        {
            foreach (FootprintLine bar in CathodeBar(package, cathode, pads, style))
            {
                yield return bar;
            }

            yield break;
        }

        if (package.Polarised && MarkedPad(package, pads) is Pad pin1)
        {
            yield return placedDot is Vec2 at ? Dot(at, style) : Pin1Dot(package, pin1, keepouts, style);
            if (package.SilkscreenPin1Triangle == SilkscreenTriangle.None)
            {
                yield break;
            }

            if (Pin1Chamfer(package, pads, pin1, style) is FootprintPolygon chamfer)
            {
                yield return chamfer;
            }
            else if (package.SilkscreenPin1Triangle is not null)
            {
                warn?.Invoke("the pin-1 triangle doesn't fit at the corner given (package.silkscreenPin1Triangle), clear of the pads and inside the body, so it is left off.");
            }
        }
    }

    /// <summary>
    /// A two-terminal part's silkscreen, its terminals at the left and right ends: the body's long
    /// edges, or where the pads leave too little of them, lines just clear of the pads along the
    /// body's length; the body's ends where they are clear; and on a polarised part a bold bar across
    /// the pin-1 (left) end, on the body's end or, where pad 1 covers that, beyond pad 1.
    /// A chip resistor's or MLCC's long-edge bars move in to the pad clearance from the pads where
    /// the body edge is further out (the profile's pad-gap families).
    /// </summary>
    private static IEnumerable<FootprintGraphic> TwoEndedSilkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, List<Rect2> keepouts, FootprintStyle style, string mark)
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

        // A chip resistor's or MLCC's bars sit at the pad clearance from the pads where the body edge
        // is further out, inside the body if need be (the house rule; request 20261212-2100).
        if (style.SilkscreenPadGapFamilies.Contains(package.Family, StringComparer.Ordinal) && pads.All(p => p.Drill is null))
        {
            double gap = style.SilkscreenToPadClearance + (w / 2), atTop = pads.Max(p => p.Bounds.Max.Y) + gap, atBottom = pads.Min(p => p.Bounds.Min.Y) - gap;
            if (top > atTop && top - atTop <= style.SilkscreenPadGapMaxInset + 1e-9)
            {
                top = atTop;
            }

            if (bottom < atBottom && atBottom - bottom <= style.SilkscreenPadGapMaxInset + 1e-9)
            {
                bottom = atBottom;
            }
        }

        // The polarity bar, on the body's pin-1 end if it is clear there, else beyond pad 1.
        double left = body.Min.X;
        if (package.Polarised)
        {
            List<Rect2> boldKeepouts = pads.Select(p => p.Bounds.Inflate(style.SilkscreenToPadClearance + (bold / 2))).ToList();
            if (Length(Clip(new Vec2(left, bottom), new Vec2(left, top), boldKeepouts, min)) < (top - bottom) - 1e-9)
            {
                Pad pin1 = pads.Where(p => p.Designator == mark).DefaultIfEmpty(pads.OrderBy(p => p.Centre.X).First()).First();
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

    /// <summary>
    /// A V-chip's silkscreen (aluminium electrolytic; request 20261213-2100): the seat plate's outline,
    /// its positive corners chamfered, and the can's circle inside it, each line centred on the body's
    /// edge and broken clear of the pads; and the negative mark, a filled segment of the can beyond a
    /// chord on the negative (+X) side where the 3D body prints the can's top dark (from a tenth of the
    /// radius out), cut back to the pad clearance where it would reach a pad. No separate bar.
    /// </summary>
    private static IEnumerable<FootprintGraphic> CanSilkscreen(PackageGeometry package, IReadOnlyList<Pad> pads, List<Rect2> keepouts, FootprintStyle style, double can)
    {
        double w = style.SilkscreenLineWidth, min = style.SilkscreenMinSegment;
        IReadOnlyList<Vec2> outline = BodyOutline(package);
        for (int i = 0; i < outline.Count; i++)
        {
            foreach ((Vec2 a, Vec2 b) in Clip(outline[i], outline[(i + 1) % outline.Count], keepouts, min))
            {
                yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(a), Clean(b), w);
            }
        }

        double r = can / 2;
        foreach ((double start, double sweep) in FreeArcs(r, keepouts, min))
        {
            yield return sweep >= 360 ? Circle(FootprintLayer.TopSilkscreen, r, w) : new FootprintArc(FootprintLayer.TopSilkscreen, Vec2.Zero, Snap.Clean(r), Snap.Clean(start), Snap.Clean(sweep), w);
        }

        // A filled shape has no line width: it keeps the clearance from the pads itself.
        List<Rect2> fillKeepouts = [.. pads.Select(p => p.Bounds.Inflate(style.SilkscreenToPadClearance))];
        foreach (IReadOnlyList<Vec2> piece in Subtract(CircularSegment(r, new Vec2(1, 0), CanMarkChord * r), fillKeepouts))
        {
            Rect2 bounds = Rect2.Bounding(piece);
            if (bounds.Width >= w - 1e-9 && bounds.Height >= w - 1e-9 && Area(piece) >= w * w)
            {
                yield return new FootprintPolygon(FootprintLayer.TopSilkscreen, [.. piece.Select(Clean)]);
            }
        }
    }

    /// <summary>Where a V-chip's negative mark starts, as a fraction of the can's radius from its centre: the 3D template's (OriginalCircuit.Mech.STEP AluminiumElectrolytic).</summary>
    private const double CanMarkChord = 0.1;

    /// <summary>
    /// A convex polygon less the rectangles, as convex pieces: the parts of the polygon left, right,
    /// below and above each rectangle in turn (Sutherland-Hodgman clipping against half-planes).
    /// </summary>
    private static List<IReadOnlyList<Vec2>> Subtract(IReadOnlyList<Vec2> polygon, IReadOnlyList<Rect2> rects)
    {
        List<IReadOnlyList<Vec2>> pieces = [polygon];
        foreach (Rect2 k in rects)
        {
            var next = new List<IReadOnlyList<Vec2>>();
            foreach (IReadOnlyList<Vec2> piece in pieces)
            {
                Rect2 b = Rect2.Bounding(piece);
                if (b.Max.X <= k.Min.X || b.Min.X >= k.Max.X || b.Max.Y <= k.Min.Y || b.Min.Y >= k.Max.Y)
                {
                    next.Add(piece);
                    continue;
                }

                IReadOnlyList<Vec2> middle = HalfPlane(HalfPlane(piece, new Vec2(1, 0), k.Min.X), new Vec2(-1, 0), -k.Max.X);
                next.AddRange(new[]
                {
                    HalfPlane(piece, new Vec2(-1, 0), -k.Min.X),
                    HalfPlane(piece, new Vec2(1, 0), k.Max.X),
                    HalfPlane(middle, new Vec2(0, -1), -k.Min.Y),
                    HalfPlane(middle, new Vec2(0, 1), k.Max.Y),
                }.Where(p => p.Count >= 3));
            }

            pieces = next;
        }

        return pieces;
    }

    /// <summary>The part of a convex polygon where the dot product with <paramref name="normal"/> is at least <paramref name="offset"/>.</summary>
    private static IReadOnlyList<Vec2> HalfPlane(IReadOnlyList<Vec2> polygon, Vec2 normal, double offset)
    {
        var result = new List<Vec2>();
        for (int i = 0; i < polygon.Count; i++)
        {
            Vec2 a = polygon[i], b = polygon[(i + 1) % polygon.Count];
            double da = Vec2.Dot(a, normal) - offset, db = Vec2.Dot(b, normal) - offset;
            if (da >= 0)
            {
                result.Add(a);
            }

            if ((da >= 0) != (db >= 0))
            {
                result.Add(a + ((b - a) * (da / (da - db))));
            }
        }

        return result;
    }

    private static double Area(IReadOnlyList<Vec2> polygon) =>
        Math.Abs(Enumerable.Range(0, polygon.Count).Sum(i => (polygon[i].X * polygon[(i + 1) % polygon.Count].Y) - (polygon[(i + 1) % polygon.Count].X * polygon[i].Y))) / 2;

    private static double Length(IEnumerable<(Vec2 A, Vec2 B)> segments) => segments.Sum(s => (s.B - s.A).Length);

    /// <summary>
    /// A body-rectangle edge moved straight out, away from the body centre, just past every keepout
    /// along its length (to the next 0.01 mm), or null when that is further than <paramref name="limit"/>
    /// (an edge under a row of leads, whose toes reach well beyond it).
    /// </summary>
    private static (Vec2 A, Vec2 B)? MovedClear(Vec2 a, Vec2 b, IReadOnlyList<Rect2> keepouts, double limit)
    {
        bool horizontal = Math.Abs(a.Y - b.Y) < 1e-9;
        double at = horizontal ? a.Y : a.X;
        double sign = at >= 0 ? 1 : -1;
        double lo = horizontal ? Math.Min(a.X, b.X) : Math.Min(a.Y, b.Y), hi = horizontal ? Math.Max(a.X, b.X) : Math.Max(a.Y, b.Y);
        double shift = 0;
        foreach (Rect2 k in keepouts)
        {
            double kLo = horizontal ? k.Min.X : k.Min.Y, kHi = horizontal ? k.Max.X : k.Max.Y;
            if (kHi <= lo || kLo >= hi)
            {
                continue;
            }

            double reach = sign > 0 ? (horizontal ? k.Max.Y : k.Max.X) - at : at - (horizontal ? k.Min.Y : k.Min.X);
            shift = Math.Max(shift, reach);
        }

        shift = Math.Ceiling((shift / 0.01) - 1e-6) * 0.01;
        if (shift <= 0 || shift > limit + 1e-9)
        {
            return null;
        }

        Vec2 offset = horizontal ? new Vec2(0, sign * shift) : new Vec2(sign * shift, 0);
        return (a + offset, b + offset);
    }

    /// <summary>
    /// The filled pin-1 chamfer, as the v2 library draws it: a right triangle under the body whose
    /// right angle sits on the body outline at the corner nearest pin 1, its legs running along the
    /// two edges that meet there. Under the body, a neighbouring part cannot hide it. Where pin 1's
    /// pad covers the corner, the triangle moves along an edge until it clears every pad, first along
    /// the edge away from pin 1's row, no further than just past pin 1's pad and within two thirds of
    /// that edge from the corner, and shrinks only if it
    /// still does not fit. Null when none fits (pins under the whole body, as a BGA's), leaving the dot.
    /// </summary>
    private static FootprintPolygon? Pin1Chamfer(PackageGeometry package, IReadOnlyList<Pad> pads, Pad pin1, FootprintStyle style)
    {
        SilkscreenTriangle? asked = package.SilkscreenPin1Triangle;
        if (package.Round || (asked is null && MidEdge(package, pads.Count, pin1) is not null))
        {
            return null;
        }

        Rect2 body = package.BodyRect;
        List<Rect2> keepouts = pads.Select(p => p.Bounds.Inflate(style.SilkscreenToPadClearance)).ToList();
        Vec2 corner = asked is { } at
            ? new Vec2(at is SilkscreenTriangle.TopLeft or SilkscreenTriangle.BottomLeft ? body.Min.X : body.Max.X, at is SilkscreenTriangle.TopLeft or SilkscreenTriangle.TopRight ? body.Max.Y : body.Min.Y)
            : body.Corners.OrderBy(c => (c - pin1.Centre).Length).ThenBy(c => c.X).ThenByDescending(c => c.Y).First();
        var alongX = new Vec2(corner.X < 0 ? 1 : -1, 0);
        var alongY = new Vec2(0, corner.Y < 0 ? 1 : -1);

        // Move first along the edge that leads away from pin 1's row (along the top edge for a left
        // row), then along the row's own edge.
        LeadRow? row = package.AllLeads.Where(x => x.Lead.Designator == pin1.Designator).Select(x => x.Row).FirstOrDefault();
        bool rowAlongY = row?.Side is PackageSide.Left or PackageSide.Right || (row is null && body.Width <= body.Height);
        (Vec2 first, double firstLength, Vec2 second, double secondLength) = rowAlongY
            ? (alongX, body.Width, alongY, body.Height)
            : (alongY, body.Height, alongX, body.Width);

        // A triangle at a corner the definition gives stays in that corner's half of the edge.
        double share = asked is null ? 2.0 / 3 : 0.5;

        // It never moves past pin 1's own pad, so no other pin sits between it and pin 1.
        Rect2 own = pin1.Bounds.Inflate(style.SilkscreenToPadClearance);
        double Reach(Vec2 along) => Math.Max(0, along.X > 0 ? own.Max.X - corner.X : along.X < 0 ? corner.X - own.Min.X : along.Y > 0 ? own.Max.Y - corner.Y : corner.Y - own.Min.Y);

        double largest = Math.Min(style.SilkscreenPin1ChamferSize, style.SilkscreenPin1ChamferBodyFraction * Math.Min(body.Width, body.Height));
        for (double size = Snap.Nearest(largest, 0.05); size >= style.SilkscreenPin1ChamferMinSize - 1e-9; size -= 0.05)
        {
            foreach ((Vec2 along, double length) in new[] { (first, firstLength), (second, secondLength) })
            {
                // Steps of 0.05 up to just past pin 1's pad, and that position itself.
                double reach = Reach(along);
                IEnumerable<double> offsets = Enumerable.Range(0, (int)Math.Floor((reach / 0.05) + 1e-9) + 1).Select(i => i * 0.05).Append(Snap.Clean(reach)).Distinct();
                foreach (double offset in offsets.Where(o => o + size <= (length * share) + 1e-9))
                {
                    Vec2 right = corner + (along * offset);
                    IReadOnlyList<Vec2> tri = CounterClockwise([right, right + (alongX * size), right + (alongY * size)]);
                    if (tri.All(p => UnderBody(package, p, -1e-6)) && Clear(tri, keepouts))
                    {
                        return new FootprintPolygon(FootprintLayer.TopSilkscreen, tri.Select(Clean).ToList());
                    }
                }
            }
        }

        return null;
    }

    /// <summary>
    /// A round body's polarity dot inside its outline (request 20261216-2300): beside the marked
    /// pad, across the line through the leads, as near the pad as its keepout allows, and wholly
    /// inside the outline's line; else between the pads on the marked pad's side. Null where no
    /// such place is clear.
    /// </summary>
    private static FootprintArc? InsideDot(PackageGeometry package, Pad marked, IReadOnlyList<Rect2> keepouts, FootprintStyle style)
    {
        double r = style.SilkscreenPin1DotDiameter / 2, w = style.SilkscreenLineWidth;
        double radius = (package.BodyRect.Width / 2) - (w / 2) - r;
        Vec2 c = marked.Centre;
        Vec2 axis = c.Length > 1e-6 ? c * (1 / c.Length) : new Vec2(1, 0);
        var across = new Vec2(-axis.Y, axis.X);
        foreach (double side in new[] { 1.0, -1.0 })
        {
            for (int i = 0; i < 400; i++)
            {
                Vec2 p = c + (across * (side * i * 0.01));
                if (p.Length > radius + 1e-9)
                {
                    break;
                }

                if (!keepouts.Any(k => k.Inflate(r).Contains(p)))
                {
                    return new FootprintArc(FootprintLayer.TopSilkscreen, Clean(p), Snap.Clean(r / 2), 0, 360, Snap.Clean(r));
                }
            }
        }

        // Else between the pads, on the line through the leads, still on the marked pad's side
        // (formed leads standing out at the can's edge).
        for (int i = 0; i < 400; i++)
        {
            Vec2 p = c - (axis * (i * 0.01));
            if (Vec2.Dot(p, axis) < r + w - 1e-9)
            {
                break;
            }

            if (p.Length <= radius + 1e-9 && !keepouts.Any(k => k.Inflate(r).Contains(p)))
            {
                return new FootprintArc(FootprintLayer.TopSilkscreen, Clean(p), Snap.Clean(r / 2), 0, 360, Snap.Clean(r));
            }
        }

        return null;
    }

    /// <summary>
    /// The pin-1 dot, outside the body: beyond pin 1's pad on its outward side, or for pins under
    /// the body (area arrays, pin fields) left of the body level with pin 1, clear of every pad. A dot
    /// is an arc of half its radius drawn with a stroke as wide as its radius.
    /// </summary>
    private static FootprintArc Pin1Dot(PackageGeometry package, Pad pin1, IReadOnlyList<Rect2> keepouts, FootprintStyle style)
    {
        double r = style.SilkscreenPin1DotDiameter / 2;
        double w = style.SilkscreenLineWidth;
        LeadRow? row = package.AllLeads.Where(x => x.Lead.Designator == pin1.Designator).Select(x => x.Row).FirstOrDefault();
        // Without a lead row (pins as points, or only the manufacturer's pads) the dot goes beyond the
        // body's end on the marked pad's side: the left, or the right for a pad there (a right-angle
        // chip LED's cathode numbered 2; request 20261214-0200).
        // A pad 1 in the middle of the top or bottom edge has its dot beyond it, off that edge
        // (Susumu PS; request 20261219-1600 item 4).
        Vec2? mid = MidEdge(package, keepouts.Count, pin1);
        bool rightEnd = row is null && pin1.Centre.X > 1e-6;
        Vec2 outward = row?.Side.Outward() ?? (mid is { X: 0 } vertical ? vertical : new Vec2(rightEnd ? 1 : -1, 0));
        Rect2 b = pin1.Bounds;
        double reach = Math.Abs(outward.X) > 0 ? b.Width / 2 : b.Height / 2;
        Vec2 centre = row is not null
            ? pin1.Centre + (outward * (reach + style.SilkscreenToPadClearance + r))
            : mid is { X: 0 }
                ? new Vec2(pin1.Centre.X, outward.Y > 0 ? Math.Max(package.BodyRect.Max.Y, b.Max.Y + style.SilkscreenToPadClearance) + w + r : Math.Min(package.BodyRect.Min.Y, b.Min.Y - style.SilkscreenToPadClearance) - w - r)
            : rightEnd
                ? new Vec2(Math.Max(package.BodyRect.Max.X, b.Max.X + style.SilkscreenToPadClearance) + w + r, pin1.Centre.Y)
                : new Vec2(Math.Min(package.BodyRect.Min.X, b.Min.X - style.SilkscreenToPadClearance) - w - r, pin1.Centre.Y);

        // Keep moving outward while a pad's keepout still covers the dot.
        for (int i = 0; i < 200 && keepouts.Any(k => k.Inflate(r).Contains(centre)); i++)
        {
            centre += outward * 0.05;
        }

        return Dot(centre, style);
    }

    /// <summary>A pin-1 dot: an arc of half its radius drawn with a stroke as wide as its radius.</summary>
    private static FootprintArc Dot(Vec2 centre, FootprintStyle style)
    {
        double r = style.SilkscreenPin1DotDiameter / 2;
        return new FootprintArc(FootprintLayer.TopSilkscreen, Clean(centre), Snap.Clean(r / 2), 0, 360, Snap.Clean(r));
    }

    /// <summary>How far a dot the definition places may move to stay clear of the pads.</summary>
    private const double DotReach = 1.0;

    /// <summary>
    /// The pin-1 dot where the definition puts it (package.silkscreenPin1Dot; requests 20261224-0716
    /// and 0722), or, where a pad, hole or mask opening comes nearer than the silkscreen clearance on
    /// this footprint (the IPC levels' lands grow from L to M), the nearest clear place, looking
    /// first along the axis that leads away from the marked pad. Null, with a warning, where there is none within
    /// <see cref="DotReach"/>: the dot then goes to the usual spot.
    /// </summary>
    private static Vec2? PlacedDot(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style, IReadOnlyList<FootprintGraphic> openings, ICollection<string>? notes, Action<string>? warn)
    {
        if (package.SilkscreenPin1Dot is not Vec2 asked || MarkedPad(package, pads) is not Pad marked)
        {
            return null;
        }

        // The areas kept clear of lines don't move the mark.
        List<RoundedShape> blocked = ShapeDrawing.KeepClear(package with { SilkscreenClearAreas = [] }, pads, openings, style.SilkscreenToPadClearance, style.SilkscreenPin1DotDiameter);
        bool Free(Vec2 p) => !blocked.Any(b => b.Contains(p));
        if (Free(asked))
        {
            return asked;
        }

        const int Steps = 36;
        Vec2 away = asked - marked.Centre;
        double start = Math.Round(Math.Atan2(away.Y, away.X) / (Math.PI / 2)) * (Math.PI / 2);
        for (int ring = 1; ring * 0.05 <= DotReach + 1e-9; ring++)
        {
            for (int i = 0; i < Steps; i++)
            {
                double angle = start + ((i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * 2 * Math.PI / Steps), d = ring * 0.05;
                var p = new Vec2(Snap.Nearest(asked.X + (d * Math.Cos(angle)), 0.01), Snap.Nearest(asked.Y + (d * Math.Sin(angle)), 0.01));
                if (Free(p))
                {
                    notes?.Add(FormattableString.Invariant($"silkscreen: the pin-1 dot is {Math.Round(d, 2)} mm from where package.silkscreenPin1Dot puts it, at ({p.X}, {p.Y}), to stay {style.SilkscreenToPadClearance} mm clear of the pads and holes"));
                    return p;
                }
            }
        }

        warn?.Invoke(FormattableString.Invariant($"the pin-1 dot can't go at ({asked.X}, {asked.Y}) (package.silkscreenPin1Dot): pads or holes leave no clear place within {DotReach} mm, so it is at its usual spot."));
        return null;
    }

    /// <summary>
    /// The outward direction of the body edge whose middle pad 1 sits on, for a part of more than two
    /// pads whose pin 1 has no lead row (manufacturer-only pads, as on Susumu PS power dividers, where
    /// In is the middle of the top edge; request 20261219-1600 item 4); null otherwise. A corner
    /// chamfer would point at a corner pin there.
    /// </summary>
    private static Vec2? MidEdge(PackageGeometry package, int padCount, Pad pin1)
    {
        if (padCount <= 2 || package.Round || package.Outline is not null || package.AllLeads.Any(x => x.Lead.Designator == pin1.Designator))
        {
            return null;
        }

        Rect2 body = package.BodyRect;
        double nx = (pin1.Centre.X - body.Centre.X) / (body.Width / 2), ny = (pin1.Centre.Y - body.Centre.Y) / (body.Height / 2);
        return Math.Abs(nx) < 0.2 && Math.Abs(ny) > 0.5 ? new Vec2(0, Math.Sign(ny))
            : Math.Abs(ny) < 0.2 && Math.Abs(nx) > 0.5 ? new Vec2(Math.Sign(nx), 0)
            : null;
    }

    /// <summary>
    /// The body rectangle, counter-clockwise from its bottom-left corner, with a V notch <paramref name="c"/>
    /// deep in the edge facing <paramref name="side"/>, centred at <paramref name="at"/> along that edge
    /// (kept within it).
    /// </summary>
    private static IReadOnlyList<Vec2> Notched(Rect2 body, Vec2 side, double at, double c)
    {
        Vec2 bl = body.Min, br = new(body.Max.X, body.Min.Y), tr = body.Max, tl = new(body.Min.X, body.Max.Y);
        if (side.Y > 0)
        {
            double x = Math.Clamp(at, body.Min.X + c, body.Max.X - c);
            return [bl, br, tr, new Vec2(x + c, tr.Y), new Vec2(x, tr.Y - c), new Vec2(x - c, tr.Y), tl];
        }

        if (side.Y < 0)
        {
            double x = Math.Clamp(at, body.Min.X + c, body.Max.X - c);
            return [bl, new Vec2(x - c, bl.Y), new Vec2(x, bl.Y + c), new Vec2(x + c, bl.Y), br, tr, tl];
        }

        double y = Math.Clamp(at, body.Min.Y + c, body.Max.Y - c);
        return side.X > 0
            ? [bl, br, new Vec2(br.X, y - c), new Vec2(br.X - c, y), new Vec2(br.X, y + c), tr, tl]
            : [bl, br, tr, tl, new Vec2(tl.X, y + c), new Vec2(tl.X + c, y), new Vec2(tl.X, y - c)];
    }


    /// <summary>
    /// The chord that bounds a polarised round body's cathode segment (request 20261212-2330): the
    /// direction from the body's centre towards the cathode pad, and the chord's distance from the
    /// centre along it. The chord is perpendicular to the line through the leads, at the silkscreen
    /// clearance (plus half the line width) beyond every pad's farthest reach that way. Null when the
    /// part isn't a polarised round body, or the segment would be shallower than the profile's
    /// minimum depth; the pin-1 dot marks it then.
    /// </summary>
    private static (Vec2 Toward, double Distance)? CathodeChord(PackageGeometry package, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        if (!package.Round || !package.Polarised || pads.FirstOrDefault(p => p.Designator == (package.PolarityDesignator ?? "1")) is not Pad cathode || cathode.Centre.Length < 1e-6)
        {
            return null;
        }

        Vec2 toward = cathode.Centre * (1 / cathode.Centre.Length);
        double reach = pads.SelectMany(p => p.Bounds.Corners).Max(c => Vec2.Dot(c, toward));
        double distance = Snap.Clean(reach + style.SilkscreenToPadClearance + (style.SilkscreenLineWidth / 2));
        double depth = (package.BodyRect.Width / 2) - distance;
        return depth < style.SilkscreenCathodeSegmentMinDepth - 1e-9 ? null : (toward, distance);
    }

    /// <summary>
    /// A circular segment of a circle of <paramref name="radius"/> about the origin: the arc beyond a
    /// chord <paramref name="distance"/> from the centre towards <paramref name="toward"/>, as points
    /// from one end of the chord round to the other, no more than 0.005 mm off the arc.
    /// </summary>
    private static IReadOnlyList<Vec2> CircularSegment(double radius, Vec2 toward, double distance)
    {
        double centre = Math.Atan2(toward.Y, toward.X), half = Math.Acos(Math.Clamp(distance / radius, -1, 1));
        double step = 2 * Math.Acos(1 - Math.Min(0.005 / radius, 1));
        int n = Math.Max(8, (int)Math.Ceiling(2 * half / step));
        n += n % 2; // even, so a point lies on the lead line
        return [.. Enumerable.Range(0, n + 1).Select(i => centre - half + (2 * half * i / n)).Select(a => Clean(new Vec2(radius * Math.Cos(a), radius * Math.Sin(a))))];
    }
    private static IReadOnlyList<Vec2> CounterClockwise(IReadOnlyList<Vec2> p)
    {
        double turn = ((p[1].X - p[0].X) * (p[2].Y - p[0].Y)) - ((p[1].Y - p[0].Y) * (p[2].X - p[0].X));
        return turn >= 0 ? p : [p[0], p[2], p[1]];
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
    /// <summary>
    /// The pad a polarised part's pin-1 dot and chamfer mark: its cathode's where the package names
    /// one (<see cref="PackageGeometry.PolarityDesignator"/>: a right-angle chip LED numbered anode
    /// first marks its cathode end, as a top-mount one does; request 20261214-0200), else pin 1's.
    /// </summary>
    /// <summary>
    /// A cathode bar (custom outlines; request 20261214-2140): a bold line across the body's end
    /// that faces the marked pad, on the body's edge where that is clear of the pads, else just
    /// beyond the marked pad, broken where it would come near any pad.
    /// </summary>
    private static IEnumerable<FootprintLine> CathodeBar(PackageGeometry package, Pad mark, IReadOnlyList<Pad> pads, FootprintStyle style)
    {
        Rect2 body = package.BodyRect;
        double bold = Math.Max(style.SilkscreenLineWidth, style.SilkscreenPolarityLineWidth), min = style.SilkscreenMinSegment;
        List<Rect2> keepouts = [.. pads.Select(p => p.Bounds.Inflate(style.SilkscreenToPadClearance + (bold / 2)))];
        Vec2 c = mark.Centre;
        bool alongX = Math.Abs(c.X) / (body.Width / 2) >= Math.Abs(c.Y) / (body.Height / 2);
        double sign = (alongX ? c.X : c.Y) >= 0 ? 1 : -1;
        (Vec2, Vec2) Across(double at) => alongX ? (new Vec2(at, body.Min.Y), new Vec2(at, body.Max.Y)) : (new Vec2(body.Min.X, at), new Vec2(body.Max.X, at));
        double edge = sign * (alongX ? body.Width : body.Height) / 2;
        (Vec2 a, Vec2 b) = Across(edge);
        if (Length(Clip(a, b, keepouts, min)) < (b - a).Length - 1e-9)
        {
            double outer = alongX ? (sign > 0 ? mark.Bounds.Max.X : mark.Bounds.Min.X) : (sign > 0 ? mark.Bounds.Max.Y : mark.Bounds.Min.Y);
            double beyond = outer + (sign * (style.SilkscreenToPadClearance + (bold / 2)));
            (a, b) = Across(sign > 0 ? Math.Max(edge, beyond) : Math.Min(edge, beyond));
        }

        foreach ((Vec2 s, Vec2 e) in Clip(a, b, keepouts, min))
        {
            yield return new FootprintLine(FootprintLayer.TopSilkscreen, Clean(s), Clean(e), bold);
        }
    }

    private static Pad? MarkedPad(PackageGeometry package, IReadOnlyList<Pad> pads) =>
        pads.FirstOrDefault(p => p.Designator == (package.PolarityDesignator ?? package.Pin1Designator))
        ?? pads.FirstOrDefault(p => p.Designator == package.Pin1Designator)
        ?? pads.FirstOrDefault(p => p.Designator == "1");

    /// <summary>Whether a polarised part's polarity mark goes at the right-hand end (an LED numbered anode first).</summary>
    private static bool MarkOnRight(PackageGeometry package) =>
        package.PolarityDesignator is string mark
        && (package.AllLeads.Any(x => x.Lead.Designator == mark && x.Row.Side == PackageSide.Right)
            || package.Points.Any(p => p.Designator == mark && p.Centre.X > 0));

    // A pin header with two contacts, or any part with a drawn outline, is not a two-ended chip:
    // it keeps its outline and pin-1 dot, not a polarity bar (request 20261222-0300 item 3:
    // Sullins 1X2-VWTC).
    private static bool TwoEnded(PackageGeometry package) =>
        package.Outline is null && package.Family != "pin-header" && TwoTerminals(package);

    private static bool TwoTerminals(PackageGeometry package) =>
        (package.Rows.Count == 2 && package.Rows.All(r => r.Leads.Count == 1)
            && package.ExposedPads.Where(ep => !ep.Widening).All(ep => Math.Abs(ep.Centre.X) + (ep.Width.Max / 2) < package.BodyRect.Width / 2 && Math.Abs(ep.Centre.Y) + (ep.Height.Max / 2) < package.BodyRect.Height / 2)
            && package.Rows.Select(r => r.Side).Order().SequenceEqual([PackageSide.Left, PackageSide.Right]))
        || (!package.Round && package.Rows.Count == 0 && package.Points.Count == 2 && package.Points.All(p => Math.Abs(p.Centre.Y) < 1e-9));



    /// <summary>
    /// The arcs of a circle about the origin that lie outside every keepout, at least
    /// <paramref name="minLength"/> long, as (start, sweep) in degrees counter-clockwise from +X:
    /// the circle is cut where it crosses a keepout's edges. The whole circle when it crosses none.
    /// </summary>
    private static IEnumerable<(double Start, double Sweep)> FreeArcs(double radius, IReadOnlyList<Rect2> keepouts, double minLength)
    {
        bool Blocked(double degrees)
        {
            double a = degrees * Math.PI / 180;
            var p = new Vec2(radius * Math.Cos(a), radius * Math.Sin(a));
            return keepouts.Any(k => p.X > k.Min.X && p.X < k.Max.X && p.Y > k.Min.Y && p.Y < k.Max.Y);
        }

        double Degrees(double y, double x) => ((Math.Atan2(y, x) * 180 / Math.PI) + 360) % 360;
        var cuts = new List<double>();
        foreach (Rect2 k in keepouts)
        {
            foreach (double x in new[] { k.Min.X, k.Max.X })
            {
                if (Math.Abs(x) < radius)
                {
                    double y = Math.Sqrt((radius * radius) - (x * x));
                    cuts.AddRange(new[] { y, -y }.Where(v => v >= k.Min.Y && v <= k.Max.Y).Select(v => Degrees(v, x)));
                }
            }

            foreach (double y in new[] { k.Min.Y, k.Max.Y })
            {
                if (Math.Abs(y) < radius)
                {
                    double x = Math.Sqrt((radius * radius) - (y * y));
                    cuts.AddRange(new[] { x, -x }.Where(v => v >= k.Min.X && v <= k.Max.X).Select(v => Degrees(y, v)));
                }
            }
        }

        cuts = [.. cuts.Order().Distinct()];
        if (cuts.Count == 0)
        {
            if (!Blocked(0))
            {
                yield return (0, 360);
            }

            yield break;
        }

        // The free stretches between neighbouring cuts, joined where they meet (across 0° too).
        var free = new List<(double A, double B)>();
        for (int i = 0; i < cuts.Count; i++)
        {
            double a = cuts[i], b = i + 1 < cuts.Count ? cuts[i + 1] : cuts[0] + 360;
            if (b - a > 1e-9 && !Blocked((a + b) / 2))
            {
                if (free.Count > 0 && Math.Abs(free[^1].B - a) < 1e-9)
                {
                    free[^1] = (free[^1].A, b);
                }
                else
                {
                    free.Add((a, b));
                }
            }
        }

        if (free.Count > 1 && Math.Abs(free[^1].B - (free[0].A + 360)) < 1e-9)
        {
            free[0] = (free[^1].A, free[0].B + 360);
            free.RemoveAt(free.Count - 1);
        }

        foreach ((double a, double b) in free.Where(s => (s.B - s.A) * Math.PI / 180 * radius >= minLength - 1e-9))
        {
            yield return (a % 360, Math.Min(360, b - a));
        }
    }

    /// <summary>A full circle about the origin.</summary>
    private static FootprintArc Circle(FootprintLayer layer, double radius, double width) =>
        new(layer, Vec2.Zero, Snap.Clean(radius), 0, 360, width);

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
