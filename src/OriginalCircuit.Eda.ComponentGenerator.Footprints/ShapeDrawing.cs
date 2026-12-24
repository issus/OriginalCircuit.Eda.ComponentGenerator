using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>
/// Draws paths of lines and arcs clipped to the true shapes of what they keep clear of (round pads
/// and holes as circles, not their bounding boxes), and with them a package's inner outlines, the
/// actuators of switches (request 20261223-0305).
/// </summary>
internal static class ShapeDrawing
{
    /// <summary>
    /// A run of an inner outline shorter than this is a crumb that reads as no part of the shape, and
    /// is left off; on a shape too small for such a run, an eighth of the way round it.
    /// </summary>
    private const double ReadableRun = 0.5;

    /// <summary>The least part of an inner outline worth drawing: less leaves dashes beside the pads (NKK SS12SBP, its slot over its pads).</summary>
    private const double ReadableShare = 0.25;

    /// <summary>
    /// The shapes a silkscreen line <paramref name="lineWidth"/> wide keeps its centre out of: every
    /// pad's copper (and its mask opening, where the pad's own expansion reaches further), every
    /// non-plated hole (a pad of the hole's size), every board hole and every separate mask opening.
    /// </summary>
    public static List<RoundedShape> KeepClear(PackageGeometry package, IReadOnlyList<Pad> pads, IReadOnlyList<FootprintGraphic> openings, double clearance, double lineWidth) =>
    [
        .. pads.Select(p => Copper(p).Grown(Math.Max(clearance, p.SolderMaskExpansion ?? 0) + (lineWidth / 2))),
        .. package.BoardHoles.Select(h => new RoundedShape(h, clearance + (lineWidth / 2))),
        .. openings.OfType<FootprintPolygon>().Where(o => o.Layer == FootprintLayer.TopSolderMask).Select(o => new RoundedShape(o.Points, lineWidth / 2)),
        .. ClearAreas(package, lineWidth),
    ];

    /// <summary>The package's areas without silkscreen, as a line <paramref name="lineWidth"/> wide keeps its centre out of them.</summary>
    public static IEnumerable<RoundedShape> ClearAreas(PackageGeometry package, double lineWidth) => package.SilkscreenClearAreas.Select(a => new RoundedShape(a, lineWidth / 2));

    /// <summary>A silkscreen line or arc cut clear of <paramref name="areas"/>, in pieces no shorter than <paramref name="minLength"/>; a pin-1 or polarity mark, and anything clear of them already, as it is.</summary>
    public static IEnumerable<FootprintGraphic> Outside(FootprintGraphic graphic, IReadOnlyList<RoundedShape> areas, double width, double minLength)
    {
        Stroke? stroke = IsMark(graphic, width) ? null : graphic switch
        {
            FootprintLine line => new LineStroke(line.Start, line.End),
            FootprintArc arc => new ArcStroke(arc.Centre, arc.Radius, arc.StartAngle, arc.SweepAngle),
            _ => null,
        };
        return stroke is null || stroke.Pieces(areas, t => !areas.Any(a => a.Contains(stroke.At(t)))) is [(0, 1)]
            ? [graphic]
            : Runs([stroke], closed: stroke is ArcStroke { Sweep: >= 360 - 1e-6 }, areas, minLength, 0).SelectMany(r => Graphics(graphic.Layer, r, width));
    }

    /// <summary>Whether a silkscreen graphic is a pin-1 dot, chamfer or polarity bar, not one of the thin outline lines and arcs.</summary>
    public static bool IsMark(FootprintGraphic graphic, double thin) => Mark(graphic, thin) is not null;

    /// <summary>A pad's copper as its true shape, turned and placed.</summary>
    public static RoundedShape Copper(Pad pad)
    {
        if (pad.PlacedOutline is { } outline)
        {
            return new RoundedShape(outline, 0);
        }

        double shorter = Math.Min(pad.Width, pad.Height);
        double radius = pad.Shape switch
        {
            PadShape.RoundedRectangle => Math.Clamp(pad.CornerRatio, 0, 0.5) * shorter,
            PadShape.Obround or PadShape.Circle => shorter / 2,
            _ => 0,
        };
        RoundedShape shape = RoundedShape.Rectangle(Rect2.Centred(Vec2.Zero, pad.Width, pad.Height), radius);
        var turn = Rotation.FromDegrees(pad.Rotation);
        return shape with { Core = [.. shape.Core.Select(c => turn.Apply(c) + pad.Centre)] };
    }

    /// <summary>
    /// A path's strokes clipped clear of <paramref name="keepClear"/>, as runs: pieces that follow on
    /// from each other round a corner are one run, kept or dropped together by its whole length.
    /// </summary>
    /// <param name="path">The strokes in order, each starting where the last ended.</param>
    /// <param name="closed">Whether the last stroke ends where the first starts.</param>
    /// <param name="keepClear">The shapes to stay out of.</param>
    /// <param name="minLength">The shortest run worth drawing.</param>
    /// <param name="stub">An end piece of a run shorter than this is cut off: the line's own width hides it.</param>
    /// <param name="cutBy">Further shapes the path is cut at, for <paramref name="keep"/> to judge.</param>
    /// <param name="keep">Whether to keep the piece about this point of the path, given with a normal to it.</param>
    public static IReadOnlyList<IReadOnlyList<Stroke>> Runs(IReadOnlyList<Stroke> path, bool closed, IReadOnlyList<RoundedShape> keepClear, double minLength, double stub, IReadOnlyList<RoundedShape>? cutBy = null, Func<Vec2, Vec2, bool>? keep = null)
    {
        var runs = new List<List<(int Stroke, double From, double To)>>();
        List<Stroke> strokes = [.. path.Where(s => s.Length > 1e-9)];
        for (int i = 0; i < strokes.Count; i++)
        {
            Stroke s = strokes[i];
            Rect2 near = s.Bounds.Inflate(1e-6);
            List<RoundedShape> close = [.. keepClear.Where(k => k.Bounds.Inflate(1e-6).Overlaps(near))];
            foreach ((double from, double to) in s.Pieces([.. close, .. cutBy ?? []], t => !close.Any(k => k.Contains(s.At(t))) && (keep?.Invoke(s.At(t), s.Normal(t)) ?? true)))
            {
                if (from == 0 && runs.Count > 0 && runs[^1][^1] is { To: 1 } last && last.Stroke == i - 1)
                {
                    runs[^1].Add((i, from, to));
                }
                else
                {
                    runs.Add([(i, from, to)]);
                }
            }
        }

        if (closed && runs.Count > 1 && runs[0][0] is { Stroke: 0, From: 0 } && runs[^1][^1] is { To: 1 } end && end.Stroke == strokes.Count - 1)
        {
            runs[0].InsertRange(0, runs[^1]);
            runs.RemoveAt(runs.Count - 1);
        }

        double Length((int Stroke, double From, double To) p) => strokes[p.Stroke].Length * (p.To - p.From);
        var result = new List<IReadOnlyList<Stroke>>();
        foreach (List<(int Stroke, double From, double To)> run in runs)
        {
            bool whole = closed && run.Count == strokes.Count && run.All(p => p is { From: 0, To: 1 });
            while (!whole && run.Count > 1 && Length(run[0]) < stub)
            {
                run.RemoveAt(0);
            }

            while (!whole && run.Count > 1 && Length(run[^1]) < stub)
            {
                run.RemoveAt(run.Count - 1);
            }

            if (run.Sum(Length) < minLength - 1e-9)
            {
                continue;
            }

            var pieces = new List<Stroke>();
            foreach ((int index, double from, double to) in run)
            {
                Stroke piece = strokes[index] switch
                {
                    ArcStroke arc => arc with { Start = arc.Start + (arc.Sweep * from), Sweep = arc.Sweep * (to - from) },
                    Stroke line => new LineStroke(line.At(from), line.At(to)),
                };
                if (piece is ArcStroke next && pieces.Count > 0 && pieces[^1] is ArcStroke before && before.Centre == next.Centre && before.Radius == next.Radius)
                {
                    // A circle's run across its start, or two quarters of a stadium's end: one arc.
                    pieces[^1] = before with { Sweep = Math.Min(360, before.Sweep + next.Sweep) };
                }
                else
                {
                    pieces.Add(piece);
                }
            }

            result.Add(pieces);
        }

        return result;
    }

    /// <summary>The strokes as graphics.</summary>
    public static IEnumerable<FootprintGraphic> Graphics(FootprintLayer layer, IEnumerable<Stroke> strokes, double width) => strokes.Select(s => (FootprintGraphic)(s switch
    {
        ArcStroke { Sweep: >= 360 - 1e-6 } circle => new FootprintArc(layer, Clean(circle.Centre), Snap.Clean(circle.Radius), 0, 360, width),
        ArcStroke arc => new FootprintArc(layer, Clean(arc.Centre), Snap.Clean(arc.Radius), Snap.Clean(arc.Start % 360), Snap.Clean(arc.Sweep), width),
        _ => new FootprintLine(layer, Clean(s.At(0)), Clean(s.At(1)), width),
    }));

    /// <summary>
    /// Adds the package's inner outlines to its silkscreen and assembly graphics. Each is drawn whole
    /// on the assembly layer, and on silkscreen (unless it is for the assembly layer only) clear of
    /// <paramref name="keepClear"/> and of the pin-1 or polarity mark. A shape standing out past the
    /// body is one with it: the body's outline is opened where the shape leaves it, and the shape's
    /// edge along the body's outline isn't drawn.
    /// </summary>
    public static void AddInnerOutlines(PackageGeometry package, List<FootprintGraphic> graphics, IReadOnlyList<RoundedShape> keepClear, FootprintStyle style, ICollection<string>? notes)
    {
        if (package.InnerOutlines.Count == 0)
        {
            return;
        }

        double w = style.SilkscreenLineWidth;
        RoundedShape body = package.Round ? RoundedShape.Circle(Vec2.Zero, package.BodyRect.Width / 2) : new RoundedShape(FootprintGraphics.BodyOutline(package), 0);
        List<RoundedShape> marks = [.. graphics.Where(g => g.Layer == FootprintLayer.TopSilkscreen).Select(g => Mark(g, w)).OfType<RoundedShape>().Select(m => m.Grown(style.SilkscreenToPadClearance + (w / 2)))];
        OpenRoots(graphics, FootprintLayer.TopAssembly, style.AssemblyLineWidth, body, [.. package.InnerOutlines.Select(o => o.Shape)], 0);

        var shown = new List<RoundedShape>();

        // An edge running along the body's outline is the outline's to draw.
        bool Own(Vec2 p, Vec2 normal) => body.Contains(p + (normal * Beside)) == body.Contains(p - (normal * Beside));
        for (int i = 0; i < package.InnerOutlines.Count; i++)
        {
            InnerOutline inner = package.InnerOutlines[i];
            IReadOnlyList<Stroke> edge = inner.Shape.Boundary();
            IReadOnlyList<IReadOnlyList<Stroke>> whole = Runs(edge, closed: true, [], 0, 0, [body], Own);
            graphics.AddRange(Graphics(FootprintLayer.TopAssembly, whole.SelectMany(r => r), style.AssemblyLineWidth));
            if (!inner.Silkscreen)
            {
                continue;
            }

            double around = edge.Sum(s => s.Length);
            double readable = Math.Clamp(around / 8, style.SilkscreenMinSegment, Math.Max(style.SilkscreenMinSegment, ReadableRun));
            IReadOnlyList<IReadOnlyList<Stroke>> drawn = Runs(edge, closed: true, [.. keepClear, .. marks], readable, w, [body], Own);
            double full = whole.Sum(r => r.Sum(s => s.Length)), share = full > 0 ? drawn.Sum(r => r.Sum(s => s.Length)) / full : 1;
            bool recognisable = share >= ReadableShare;
            if (recognisable && drawn.Count > 0)
            {
                graphics.AddRange(Graphics(FootprintLayer.TopSilkscreen, drawn.SelectMany(r => r), w));
                shown.Add(inner.Shape);
            }

            if (share < 1 - 1e-6)
            {
                notes?.Add(FormattableString.Invariant($"package.innerOutlines[{i}]: {Math.Round(share * 100)}% of the shape is clear of the pads, holes, mask openings and pin-1 mark, ")
                    + (recognisable ? "and on silkscreen" : "too little to read as the shape: it is left off silkscreen") + "; it is whole on the assembly layer.");
            }
        }

        OpenRoots(graphics, FootprintLayer.TopSilkscreen, w, body, shown, style.SilkscreenMinSegment);
    }

    /// <summary>
    /// How far to either side of a line its neighbours are looked at. A lever whose root is rounded to
    /// within this of the body's edge counts as on it.
    /// </summary>
    private const double Beside = 0.025;

    /// <summary>A pin-1 dot, chamfer or polarity bar as a shape; null for the thin outline lines and arcs.</summary>
    private static RoundedShape? Mark(FootprintGraphic graphic, double thin) => graphic switch
    {
        FootprintPolygon polygon => new RoundedShape(polygon.Points, 0),
        FootprintArc arc when arc.Width >= arc.Radius => RoundedShape.Circle(arc.Centre, arc.Radius + (arc.Width / 2)),
        FootprintLine line when line.Width > thin + 1e-9 && line.Start != line.End => new RoundedShape([line.Start, line.End], line.Width / 2),
        _ => null,
    };

    /// <summary>
    /// Cuts the layer's lines on the body's outline where a shape carries on across them to the
    /// outside, so a lever and the body it leaves are drawn as one silhouette.
    /// </summary>
    private static void OpenRoots(List<FootprintGraphic> graphics, FootprintLayer layer, double width, RoundedShape body, IReadOnlyList<RoundedShape> shapes, double minLength)
    {
        bool Opened(Vec2 inside, Vec2 outside) => body.Contains(inside) && !body.Contains(outside) && shapes.Any(s => s.Contains(outside));
        for (int i = 0; i < graphics.Count; i++)
        {
            if (graphics[i] is not FootprintLine line || line.Layer != layer || Math.Abs(line.Width - width) > 1e-9 || line.Start == line.End)
            {
                continue;
            }

            var stroke = new LineStroke(line.Start, line.End);
            IReadOnlyList<(double From, double To)> kept = stroke.Pieces([.. shapes, body], t =>
            {
                Vec2 p = stroke.At(t), beside = stroke.Normal(t) * Beside;
                return !Opened(p + beside, p - beside) && !Opened(p - beside, p + beside);
            });
            if (kept is [(0, 1)])
            {
                continue;
            }

            graphics.RemoveAt(i);
            List<FootprintGraphic> pieces = [.. kept.Where(k => (k.To - k.From) * stroke.Length >= minLength - 1e-9).Select(k => line with { Start = Clean(stroke.At(k.From)), End = Clean(stroke.At(k.To)) })];
            graphics.InsertRange(i, pieces);
            i += pieces.Count - 1;
        }
    }

    private static Vec2 Clean(Vec2 v) => new(Snap.Clean(v.X), Snap.Clean(v.Y));
}
