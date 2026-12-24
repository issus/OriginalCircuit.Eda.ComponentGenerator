using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;

/// <summary>A density level's lands for the pads of a custom part that give their feet.</summary>
/// <param name="Lands">Each land by its pad's place in the list, in the package's frame.</param>
/// <param name="Courtyard">The largest courtyard excess the lead types call for.</param>
/// <param name="Notes">How the lands were calculated, for the report.</param>
internal sealed record FootLands(IReadOnlyDictionary<int, Rect2> Lands, double Courtyard, IReadOnlyList<string> Notes);

/// <summary>
/// The IPC-7351 lands of feet given one by one (pads[].foot; request 20261223-0405), by the
/// equations and tables <see cref="IpcCalculator"/> uses for a family's rows.
/// </summary>
/// <remarks>
/// As there, each foot is calculated on its own, with L taken as twice its toe's distance from the
/// body centre along the toe's direction and S as twice its heel's, so two opposite rows get exactly
/// the standard's Z and G, and feet on one side only, or pointing the same way as the row behind
/// them, get the same goals, tolerances and rounding at each end.
/// </remarks>
internal static class FootCalculator
{
    /// <summary>One foot along its own direction: u runs toward the toe, v across it.</summary>
    private sealed record Foot(int Index, string Number, LeadType Type, Vec2 Out, Vec2 Across, double V, Dimension Toe, Dimension Heel, Dimension Width, double LengthSpread, bool Bottom)
    {
        /// <summary>Whether another foot lies along the same axis on the same side of the board, pointing the same way or the opposite.</summary>
        public bool Parallel(Foot other) => Bottom == other.Bottom && Math.Abs(Vec2.Dot(Out, other.Across)) < 0.5;

        /// <summary>A span along another foot's direction, in this one's.</summary>
        public (double Lo, double Hi) Turned(Foot other, double lo, double hi) => Vec2.Dot(Out, other.Out) > 0 ? (lo, hi) : (-hi, -lo);

        public double AcrossOf(Foot other) => Vec2.Dot(other.Across * other.V, Across);

        /// <summary>The middle of the nominal foot, from the body centre.</summary>
        public Vec2 Centre => (Out * ((Toe.Nominal + Heel.Nominal) / 2)) + (Across * V);
    }

    /// <summary>A foot's nominal rectangle on the board, in the drawing's frame.</summary>
    public static Rect2 Nominal(FootDefinition foot)
    {
        ArgumentNullException.ThrowIfNull(foot);
        Vec2 toe = Direction(foot);
        double length = foot.Length!.Value.Nominal, width = foot.Width!.Value.Nominal;
        var at = new Vec2(foot.X!.Value.Nominal, foot.Y!.Value.Nominal);
        Vec2 centre = foot.At == FootPoint.Toe ? at - (toe * (length / 2)) : at;
        return Math.Abs(toe.X) > 0.5 ? Rect2.Centred(centre, length, width) : Rect2.Centred(centre, width, length);
    }

    /// <summary>The lands of every pad that gives its foot, at a density level.</summary>
    public static FootLands Calculate(PackageGeometry package, IReadOnlyList<ManufacturerPad> pads, Vec2 offset, FootprintVariant variant, FootprintStyle style, IpcDataSet data, IssueList issues)
    {
        int level = IpcDataSet.Index(variant);
        double f = style.FabricationTolerance, p = style.PlacementTolerance, spacing = style.MinPadSpacing;
        List<Foot> feet = [.. pads.Select((pad, i) => pad.Foot is null ? null : Read(pad, i, offset)).OfType<Foot>()];
        var lands = new List<(double Inner, double Outer, double Width, IpcLeadTypeData Goals, string Text)>();
        double courtyard = 0;
        var narrow = new List<string>();
        string? narrowTable = null;
        foreach (Foot foot in feet)
        {
            IReadOnlyList<Foot> row = [.. feet.Where(o => o != foot && foot.Parallel(o) && Beside(foot, o))];
            double? pitch = row.Where(o => o.Type == foot.Type && Vec2.Dot(o.Out, foot.Out) > 0).Select(o => (double?)Math.Abs(foot.AcrossOf(o) - foot.V)).Min();
            IpcLeadTypeData goals = data.For(foot.Type, pitch);
            courtyard = Math.Max(courtyard, goals.Courtyard[level]);
            double jt = goals.Outer[level], jh = goals.Inner[level], js = goals.Side[level];

            // Z/2 = Lmin/2 + JT + √(CL² + F² + P²)/2, L/2 being the toe's distance from the centre.
            double z = (2 * foot.Toe.Min) + (2 * jt) + Rss(2 * foot.Toe.Spread, f, p);
            double outer = Snap.Up(z, goals.Round.Outer) / 2;

            // Tables 3-2 and 3-3 note 1: smaller heel goals where the heel reaches under the body.
            double edge = Math.Abs(foot.Out.X) > 0.5 ? package.BodyLength.Max / 2 : package.BodyWidth.Max / 2;
            bool under = goals.InnerWhenLeadsUnderBody is not null && foot.LengthSpread <= 0.5 + 1e-9 && foot.Heel.Min <= edge + 1e-9;
            jh = under ? goals.InnerWhenLeadsUnderBody![level] : jh;
            double g = (2 * foot.Heel.Max) - (2 * jh) - Rss(2 * foot.Heel.Spread, f, p);
            double inner = Snap.Down(g, goals.Round.Inner) / 2;
            string clipped = "";
            double side = (Math.Abs(foot.Out.X) > 0.5 ? package.BodyLength.Min : package.BodyWidth.Min) / 2;
            if (foot.Type == LeadType.GullWing && foot.Heel.Nominal >= side - 1e-9 && inner < side - 1e-9)
            {
                // As the families do: a gull-wing foot outside the body takes no copper under it.
                clipped = $"; heel clipped at the body edge ({Fmt(side)} from the centre)";
                inner = side;
            }

            double Wide(double goal) => Snap.Up(foot.Width.Min + (2 * goal) + Rss(foot.Width.Spread, f, p), goals.Round.Side);
            double x = Wide(js), limit = double.PositiveInfinity;
            foreach (Foot o in row)
            {
                // Half the gap to the next foot is each land's own, less half the least copper gap.
                double w = foot.Width.Nominal, gap = Math.Abs(foot.AcrossOf(o) - foot.V) - (w / 2) - (o.Width.Nominal / 2);
                limit = Math.Min(limit, w + gap - spacing);
            }

            if (x > limit + 1e-9)
            {
                clipped += $"; {Fmt(x)} wide cut to {Fmt(Snap.Down(limit, 0.01))} to keep {Fmt(spacing)} from the next land";
                x = Snap.Down(limit, 0.01);
                if (x < Wide(goals.Side[0]) - 1e-9)
                {
                    narrow.Add(foot.Number);
                    narrowTable ??= goals.Table;
                }
            }

            lands.Add((inner, outer, Snap.Clean(x), goals,
                $"Table {goals.Table}: JT={Fmt(jt)} JH={Fmt(jh)}{(under ? " (heel under body)" : "")} JS={Fmt(js)}; foot {Fmt(foot.Toe.Nominal - foot.Heel.Nominal)} x {Fmt(foot.Width.Nominal)}, heel {Fmt(foot.Heel.Min)}..{Fmt(foot.Heel.Max)} and toe {Fmt(foot.Toe.Min)}..{Fmt(foot.Toe.Max)} from the centre toward {Fmt(Degrees(foot.Out))}°; land {{0}} long, from {{1}} to {{2}}, {Fmt(x)} wide{clipped}"));
        }

        if (narrow.Count > 0)
        {
            // Said once for the three levels.
            string close = $"The feet of pads {List(narrow)} are too close together for Table {narrowTable}'s side fillets, even the least level's: the lands are as wide as {Fmt(spacing)} mm between them allows. Check that this lead type suits them, or give the maker's land pattern.";
            if (!issues.All.Any(i => i.Message == close))
            {
                issues.Warning("landPatterns.manufacturer.pads", close);
            }
        }

        (double[] inners, double[] outers) = Parted(feet, lands.Select(l => (l.Inner, l.Outer, l.Width)).ToList(), spacing, variant, issues);
        var rects = new Dictionary<int, Rect2>();
        var texts = new List<(string Number, string Text)>();
        double board = BoardSide(package.BoardEdge, feet, issues);
        for (int i = 0; i < feet.Count; i++)
        {
            Foot foot = feet[i];
            double inner = Snap.Clean(inners[i]), outer = Snap.Clean(outers[i]), half = lands[i].Width / 2;
            Rect2 land = Rect2.Bounding([(foot.Out * inner) + (foot.Across * (foot.V - half)), (foot.Out * outer) + (foot.Across * (foot.V + half))]);
            string cut = "";
            if (package.BoardEdge is BoardEdge edge && (Past(edge, foot.Centre) * board) > 0 && OnBoard(land, edge, board) is Rect2 kept && kept != land)
            {
                // A fillet has no copper to stand on past the board (request 20261224-0607).
                cut = $"; cut at the board edge ({(edge.Vertical ? "x" : "y")} = {Fmt(edge.At)})";
                land = kept;
                double a = Vec2.Dot(land.Min, foot.Out), b = Vec2.Dot(land.Max, foot.Out);
                (inner, outer) = (Snap.Clean(Math.Min(a, b)), Snap.Clean(Math.Max(a, b)));
            }

            rects[foot.Index] = land;
            texts.Add((foot.Number, string.Format(System.Globalization.CultureInfo.InvariantCulture, lands[i].Text, Fmt(outer - inner), Fmt(inner), Fmt(outer)) + cut));
        }

        return new FootLands(rects, courtyard, [.. texts.GroupBy(t => t.Text).Select(t => $"{variant.Id()} {(t.Count() == 1 ? "pad" : "pads")} {List(t.Select(n => n.Number))}: {t.Key}")]);
    }

    /// <summary>
    /// The lands' ends with every two in line (a toe facing the heel of the row before it, or two
    /// heels) kept the least copper gap apart: what they lack is taken from both, but never from
    /// over a foot.
    /// </summary>
    private static (double[] Inner, double[] Outer) Parted(List<Foot> feet, List<(double Inner, double Outer, double Width)> lands, double spacing, FootprintVariant variant, IssueList issues)
    {
        double[] inner = [.. lands.Select(l => l.Inner)], outer = [.. lands.Select(l => l.Outer)];
        var cut = new List<string>();
        for (int i = 0; i < feet.Count; i++)
        {
            Foot a = feet[i];
            for (int j = 0; j < feet.Count; j++)
            {
                Foot b = feet[j];
                if (i == j || !a.Parallel(b) || Math.Abs(a.AcrossOf(b) - a.V) - ((lands[i].Width + lands[j].Width) / 2) >= spacing - 1e-9)
                {
                    continue;
                }

                // b ahead of a, along a's direction: a's toe end meets b's near end.
                (double footLo, double footHi) = a.Turned(b, b.Heel.Nominal, b.Toe.Nominal);
                (double landLo, double landHi) = a.Turned(b, lands[j].Inner, lands[j].Outer);
                if (footLo >= a.Toe.Nominal - 1e-9)
                {
                    outer[i] = Math.Min(outer[i], lands[i].Outer - Share(landLo - lands[i].Outer, lands[i].Outer - a.Toe.Nominal, footLo - landLo));
                }
                else if (footHi <= a.Heel.Nominal + 1e-9)
                {
                    inner[i] = Math.Max(inner[i], lands[i].Inner + Share(lands[i].Inner - landHi, a.Heel.Nominal - lands[i].Inner, landHi - footHi));
                }
            }

            if (inner[i] > lands[i].Inner + 1e-9 || outer[i] < lands[i].Outer - 1e-9)
            {
                cut.Add(a.Number);
            }
        }

        if (cut.Count > 0)
        {
            issues.Info("landPatterns.manufacturer.pads", $"{variant.Id()}: the lands of pads {List(cut)} are cut back to keep {Fmt(spacing)} mm from the lands in line with them, no further than their feet.");
        }

        return (inner, outer);

        // What one land gives up: half of what the gap lacks, or more where the other has less to give.
        double Share(double gap, double own, double others)
        {
            double lacks = spacing - gap;
            own = Math.Max(own, 0);
            return lacks <= 1e-9 ? 0 : Math.Min(own, Math.Max(lacks / 2, lacks - Math.Max(others, 0)));
        }
    }

    /// <summary>How far a point is past the board edge, positive toward larger x or y.</summary>
    private static double Past(BoardEdge edge, Vec2 point) => (edge.Vertical ? point.X : point.Y) - edge.At;

    /// <summary>
    /// The side of package.boardEdge the board is on, 1 or -1 toward larger or smaller x or y: the one
    /// most of the feet stand on. A foot on the other side is warned about, and its land left whole.
    /// </summary>
    private static double BoardSide(BoardEdge? given, List<Foot> feet, IssueList issues)
    {
        if (given is not { } edge || feet.Count == 0)
        {
            return 0;
        }

        double side = feet.Sum(foot => Math.Sign(Past(edge, foot.Centre))) >= 0 ? 1 : -1;
        List<string> off = [.. feet.Where(foot => Past(edge, foot.Centre) * side <= 0).Select(foot => foot.Number)];
        if (off.Count > 0)
        {
            // Said once for the three levels.
            string message = $"The feet of pads {List(off)} are not on the same side of the board edge ({(edge.Vertical ? "x" : "y")} = {Fmt(edge.At)}) as most of the feet: check package.boardEdge and where those feet are. Their lands are not cut at the edge.";
            if (!issues.All.Any(i => i.Message == message))
            {
                issues.Warning("package.boardEdge", message);
            }
        }

        return side;
    }

    /// <summary>The part of a land on the board.</summary>
    private static Rect2 OnBoard(Rect2 land, BoardEdge edge, double side)
    {
        double Kept(double v) => side > 0 ? Math.Max(v, edge.At) : Math.Min(v, edge.At);
        return edge.Vertical
            ? new Rect2(land.Min with { X = Kept(land.Min.X) }, land.Max with { X = Kept(land.Max.X) })
            : new Rect2(land.Min with { Y = Kept(land.Min.Y) }, land.Max with { Y = Kept(land.Max.Y) });
    }

    private static Foot Read(ManufacturerPad pad, int index, Vec2 offset)
    {
        FootDefinition d = pad.Foot!;
        Vec2 toe = Direction(d), across = new(Math.Abs(toe.Y), Math.Abs(toe.X));
        bool alongX = Math.Abs(toe.X) > 0.5;
        Dimension at = (alongX ? d.X : d.Y)!.Value.Shift(alongX ? offset.X : offset.Y), length = d.Length!.Value;
        if (toe.X + toe.Y < 0)
        {
            at = new Dimension(-at.Max, -at.Nominal, -at.Min);
        }

        double v = alongX ? d.Y!.Value.Nominal + offset.Y : d.X!.Value.Nominal + offset.X;
        Dimension tip, heel;
        if (d.At == FootPoint.Toe)
        {
            // The heel from the toe and the length, accumulated as §3.1.5 does: Smin = Lmin − 2·Tmax,
            // CS = √(CL² + 2·CT²), each here halved.
            tip = at;
            double min = at.Min - length.Max;
            heel = new Dimension(min, at.Nominal - length.Nominal, min + (Math.Sqrt((4 * at.Spread * at.Spread) + (2 * length.Spread * length.Spread)) / 2));
        }
        else
        {
            tip = new Dimension(at.Min + (length.Min / 2), at.Nominal + (length.Nominal / 2), at.Max + (length.Max / 2));
            heel = new Dimension(at.Min - (length.Max / 2), at.Nominal - (length.Nominal / 2), at.Max - (length.Min / 2));
        }

        return new Foot(index, pad.Numbers?.FirstOrDefault() ?? pad.Number, (LeadType)d.LeadType!.Value, toe, across, v, tip, heel, d.Width!.Value, length.Spread, pad.Side == PadSide.Bottom);
    }

    /// <summary>Whether two feet lie side by side: their nominal lengths overlap, and they aren't in line.</summary>
    private static bool Beside(Foot a, Foot b)
    {
        (double lo, double hi) = a.Turned(b, b.Heel.Nominal, b.Toe.Nominal);
        return Math.Abs(a.AcrossOf(b) - a.V) > 1e-6 && Math.Min(hi, a.Toe.Nominal) - Math.Max(lo, a.Heel.Nominal) > 1e-6;
    }

    private static Vec2 Direction(FootDefinition foot) => (int)Math.Round(foot.Toe!.Value) switch
    {
        0 => new Vec2(1, 0),
        90 => new Vec2(0, 1),
        180 => new Vec2(-1, 0),
        _ => new Vec2(0, -1),
    };

    private static double Degrees(Vec2 v) => v.X > 0.5 ? 0 : v.Y > 0.5 ? 90 : v.X < -0.5 ? 180 : 270;

    private static double Rss(double c, double f, double p) => Math.Sqrt((c * c) + (f * f) + (p * p));

    private static string List(IEnumerable<string> numbers)
    {
        List<string> all = [.. numbers.Distinct(StringComparer.Ordinal)];
        return all.Count <= 24 ? string.Join(", ", all) : $"{string.Join(", ", all.Take(12))} ... {all[^1]} ({all.Count} in all)";
    }

    private static string Fmt(double v) => (v == 0 ? 0 : v).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
