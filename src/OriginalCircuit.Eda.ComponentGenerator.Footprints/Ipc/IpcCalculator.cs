using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;

/// <summary>The land calculated for one lead row.</summary>
/// <param name="Row">The row.</param>
/// <param name="Inner">The distance from the body centre to the lands' inner edge (G/2).</param>
/// <param name="Outer">The distance from the body centre to the lands' outer edge (Z/2).</param>
/// <param name="Widths">Each lead's land width (X), by designator.</param>
/// <param name="Data">The fillet goals used.</param>
/// <param name="Explanation">The calculation, for the report.</param>
public sealed record RowLand(LeadRow Row, double Inner, double Outer, IReadOnlyDictionary<string, double> Widths, IpcLeadTypeData Data, string Explanation)
{
    /// <summary>The land length, across the row (along the lead).</summary>
    public double Length => Outer - Inner;

    /// <summary>The distance from the body centre to the lands' centres.</summary>
    public double Centre => (Outer + Inner) / 2;

    /// <summary>
    /// How far each land's centre moves along the row from its lead (by designator): an end land
    /// wider than its pitch allows grows outward, away from its neighbour (request 20261214-1300).
    /// </summary>
    public IReadOnlyDictionary<string, double> Shifts { get; init; } = new Dictionary<string, double>();

    /// <summary>The lead as its land is placed: moved along the row by its <see cref="Shifts"/> entry.</summary>
    public Lead Placed(Lead lead)
    {
        ArgumentNullException.ThrowIfNull(lead);
        return Shifts.TryGetValue(lead.Designator, out double shift) ? lead with { Offset = lead.Offset + shift } : lead;
    }
}

/// <summary>A density level's land pattern for a package.</summary>
/// <param name="Variant">The density level.</param>
/// <param name="Rows">The lands, one entry per lead row.</param>
/// <param name="CourtyardExcess">The courtyard excess the lead types call for (the largest of the rows).</param>
public sealed record IpcLandPattern(FootprintVariant Variant, IReadOnlyList<RowLand> Rows, double CourtyardExcess)
{
    /// <summary>An area array's land, the same for every ball; null for a package with lead rows.</summary>
    public GridLand? Grid { get; init; }
}

/// <summary>An area array's land: one round land per ball.</summary>
/// <param name="Diameter">The land diameter.</param>
/// <param name="Explanation">How it was found, for the report.</param>
public sealed record GridLand(double Diameter, string Explanation);

/// <summary>
/// The IPC-7351 land pattern calculation (§3.1.5): from the package's toleranced dimensions and
/// a density level's solder fillet goals, the land's outer extent Z, inner extent G and width X.
/// </summary>
/// <remarks>
/// <para>For a row of leads the standard's equations are, with tolerances C = max − min:</para>
/// <code>
/// Zmax = Lmin + 2·JT + √(CL² + F² + P²)
/// Gmin = Smax − 2·JH − √(CS² + F² + P²)
/// Xmax = Wmin + 2·JS + √(CW² + F² + P²)
/// </code>
/// <para>where S, the distance between the terminals' inner edges, is toleranced by RMS
/// accumulation (§3.1.5, worked SOIC example): Smin = Lmin − 2·Tmax, Stol(RMS) = √(Ltol² + 2·Ttol²),
/// Smax(RMS) = Smin + Stol(RMS) and CS = Stol(RMS).</para>
/// <para>Each row is calculated on its own with L taken as twice the row's tip distance from the
/// body centre, so a symmetric package gets exactly the standard's result and an asymmetric one
/// (a SOT-23 or a part with different leads on each side) gets the right land on each side.</para>
/// <para>The tables give "a rounding up value for the final number" (§3.1.5). Z and X are rounded
/// up and G down to the table's increment, so the rounded land is never smaller than the goal.</para>
/// </remarks>
public static class IpcCalculator
{
    /// <summary>Calculates a density level's lands for every row of the package.</summary>
    public static IpcLandPattern Calculate(PackageGeometry package, FootprintVariant variant, FootprintStyle style, IpcDataSet data, IssueList issues)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(issues);
        int level = IpcDataSet.Index(variant);
        if (package.Grid is BallGrid grid)
        {
            double excess = style.AreaArrayCourtyard[level];
            return new IpcLandPattern(variant, [], excess) { Grid = Spaced(BallLand(grid, level, data, issues), package, style, variant, issues) };
        }

        double f = style.FabricationTolerance, p = style.PlacementTolerance;
        bool unequal = UnequalPair(package);
        var rows = new List<RowLand>();
        double courtyard = 0;
        foreach (LeadRow row in package.Rows)
        {
            IpcLeadTypeData goals = data.For(row.LeadType, row.Pitch);
            rows.Add(package.LandsAtTerminals ? AtTerminals(row, goals) : CalculateRow(package, row, goals, level, f, p, style, issues, unequal));
            courtyard = Math.Max(courtyard, goals.Courtyard[level]);
        }

        if (unequal && !package.LandsAtTerminals)
        {
            rows = Balance(package, rows, level, style, issues);
        }

        return new IpcLandPattern(variant, rows, courtyard);
    }

    /// <summary>
    /// A row's lands as its terminals at their nominal size (pullBackLands: pad; request
    /// 20261222-0100 item 2: Bourns' TBU packages, "land no larger than the pad"): IPC-7351 (2005)
    /// gives no goals for pulled-back terminals. The levels keep their own courtyards.
    /// </summary>
    private static RowLand AtTerminals(LeadRow row, IpcLeadTypeData goals)
    {
        double outer = row.TipDistance.Nominal, inner = outer - row.TerminalLength.Nominal;
        var widths = row.Leads.ToDictionary(l => l.Designator, l => (l.Width ?? row.TerminalWidth).Nominal, StringComparer.Ordinal);
        string explanation = FormattableString.Invariant($"Lands at the pulled-back terminals' nominal size (pullBackLands: pad; IPC-7351 gives no goals for pulled-back terminals): {Fmt(row.TerminalLength.Nominal)} long, from {Fmt(inner)} to {Fmt(outer)} from the centre");
        return new RowLand(row, inner, outer, widths, goals, explanation);
    }

    private static RowLand CalculateRow(PackageGeometry package, LeadRow row, IpcLeadTypeData goals, int level, double f, double p, FootprintStyle style, IssueList issues, bool unequal = false)
    {
        Dimension l = row.TipDistance.Scale(2), t = row.TerminalLength;
        double jt = goals.Outer[level], jh = goals.Inner[level], js = goals.Side[level];

        (double sMin, double sMax, double sTolRms, string stated, double jhUsed, bool underBody, double g, double gr) = Gap(package, row, goals, level, f, p);
        jh = jhUsed;
        double z = l.Min + (2 * jt) + Rss(l.Spread, f, p);
        double zr = Snap.Up(z, goals.Round.Outer);
        // Opposite lands must keep the minimum copper gap across the centre (tabs may cross it).
        string raised = "";
        bool floored = false;
        if (gr < style.MinPadSpacing - 1e-9 && !row.IsTab && !unequal && !row.Staggered)
        {
            // But not past the terminations' nominal inner edges (L − 2T nominal): on the smallest
            // chips (Murata GRM011, 008004) the minimum spacing exceeds the space between the
            // terminations, and raising G to it would leave them off the lands.
            double inner = Snap.Down(l.Nominal - (2 * t.Nominal), 0.01);
            if (inner < style.MinPadSpacing - 1e-9)
            {
                if (inner > gr + 1e-9)
                {
                    raised = $" (G raised to {Fmt(inner)}, the terminations' nominal inner gap, not to the {Fmt(style.MinPadSpacing)} minimum pad spacing, which would leave them off the lands)";
                    gr = inner;
                }
                else
                {
                    raised = $" (G kept under the {Fmt(style.MinPadSpacing)} minimum pad spacing: the terminations are only {Fmt(inner)} apart)";
                }

                if (level == 1 && ReferenceEquals(row, package.Rows[0]))
                {
                    issues.Warning("package", $"The lands are {Fmt(gr)} mm apart, under the profile's {Fmt(style.MinPadSpacing)} mm minimum pad spacing: the terminations are only {Fmt(inner)} mm apart (L − 2 × T nominal), and a wider gap would leave them off the lands. Check the spacing against your fabricator's limits.");
                }
            }
            else
            {
                raised = $" (G raised to the {Fmt(style.MinPadSpacing)} minimum pad spacing)";
                gr = Snap.Up(style.MinPadSpacing, 0.01);
                floored = true;
            }
        }

        // A gull-wing lead leaves the body at its side, so its heel is never inside the body
        // outline. The IPC heel goal, set from Smin = Lmin − 2·Tmax, can put the land's inner edge
        // under the body when the foot length tolerance is wide; that copper only collects paste
        // that balls under the part. Clip the inner edge at the body's smallest width (E1 min, or
        // D1 min across the top and bottom rows), keeping the toe. A departure from the plain
        // IPC-7351 calculation, so the explanation says so. Not for J-leads, tabs or bottom
        // terminations, whose lands are under the body by design, nor for feet that start under it
        // (a surface-mount pin header's).
        double ipcGap = gr;
        string clipped = "";
        if (row.LeadType == LeadType.GullWing && !row.IsTab && !row.FeetUnderBody)
        {
            double edge = row.Side is PackageSide.Left or PackageSide.Right ? package.BodyLength.Min : package.BodyWidth.Min;
            if (gr < edge - 1e-9 && edge < zr - 1e-9)
            {
                clipped = $"; heel clipped at the body edge (body {Fmt(edge)} min): G {Fmt(gr)}→{Fmt(edge)}, land {Fmt((zr - gr) / 2)}→{Fmt((zr - edge) / 2)} long";
                gr = edge;
            }
        }

        // A row whose heel stays within the terminals' smallest gap: always for a wound inductor's
        // bottom-only terminals (request 20261214-1810), and for a micro SOD's flat leads where the
        // heel goals would close the lands under 0.3 mm at any density level, so the levels stay in
        // order, L ≥ N ≥ M (requests 20261214-2000 and 2130). The lands' inner
        // edges stop at Smin, rounded down, rather than run further in than the terminals reach. A
        // departure from the plain IPC-7351 calculation, so the explanation and a note say so.
        if (!row.IsTab && (row.HeelStop == HeelStop.Always || (row.HeelStop == HeelStop.WhenClosed && ClosesAtAnyLevel(package, row, goals, f, p))))
        {
            double within = Snap.Down(sMin, goals.Round.Inner);
            string source = stated.Length > 0 ? ", the drawing's G min" : ", L min − 2 × T max";
            if (gr < within - 1e-9)
            {
                clipped += $"; heel stopped at the terminals' smallest gap (Smin {Fmt(sMin)}{source}): G {Fmt(gr)}→{Fmt(within)}";
                const string Head = "The IPC lands' heels are stopped at the terminals' smallest gap";
                if (!issues.All.Any(i => i.Message.StartsWith(Head, StringComparison.Ordinal)))
                {
                    issues.Info("package", $"{Head} (Smin {Fmt(sMin)} mm{source}): the heel goals would bring the lands to {Fmt(floored ? g : gr)} mm apart, inside the terminals' own gap, so they are set {Fmt(within)} mm apart.");
                }

                gr = within;
            }
        }

        // A dfn whose drawing gives the gap between its terminals: the heels stop at the terminals' own
        // inner ends (request 20261224-0710), unrounded, so the lands are that gap apart. A departure
        // from the plain IPC-7351 calculation, so the explanation says so.
        if (row.HeelStop == HeelStop.AtStatedGap && row.InnerGap is { } between && gr < between.Nominal - 1e-9)
        {
            clipped += $"; heel stopped at the terminal's inner end, from the drawing's gap (dims.G): G {Fmt(gr)}→{Fmt(between.Nominal)}";
            gr = Snap.Clean(between.Nominal);
            floored = false;
        }

        if (!unequal)
        {
            WarnClosedGap(package, row, level, l, t, sMin, g, gr, floored, style, issues);
        }

        double pitch = row.Pitch ?? double.PositiveInfinity;
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        var shifts = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (Lead lead in row.Leads)
        {
            Dimension w = lead.Width ?? row.TerminalWidth;
            double x = Snap.Up(w.Min + (2 * js) + Rss(w.Spread, f, p), goals.Round.Side);
            double limit = row.Placed ? 2 * PlacedHalfWidthLimit(package, row, lead, style.MinPadSpacing) : pitch - style.MinPadSpacing;
            if (row.IsTab)
            {
                // A tab between leads on its own side (SOT-89-5's leads 4 and 5) keeps the minimum
                // gap from their lands, sized here as their own rows size them.
                foreach (LeadRow other in package.Rows.Where(r => r != row && r.Side == row.Side && !r.IsTab))
                {
                    foreach (Lead beside in other.Leads)
                    {
                        Dimension bw = beside.Width ?? other.TerminalWidth;
                        double half = Snap.Up(bw.Min + (2 * js) + Rss(bw.Spread, f, p), goals.Round.Side) / 2;
                        limit = Math.Min(limit, 2 * (Math.Abs(beside.Offset - lead.Offset) - half - style.MinPadSpacing));
                    }
                }
            }

            if (x > limit)
            {
                // The goal would leave less than the minimum copper gap between neighbours.
                double goal = x;
                x = Snap.Down(limit, 0.01);

                // An end lead with a width of its own (a chip array's wider end terminations, b1)
                // keeps the gap to its neighbour and grows outward, where it has none in its row,
                // to its goal (request 20261214-1300).
                double first = row.Leads.Min(l => l.Offset), last = row.Leads.Max(l => l.Offset);
                if (lead.Width is not null && !row.Placed && !row.IsTab && row.Leads.Count > 1 && (lead.Offset == first || lead.Offset == last))
                {
                    double grow = Snap.Clean(goal - x);
                    shifts[lead.Designator] = Snap.Clean((lead.Offset == last ? 1 : -1) * grow / 2);
                    x += grow;
                }
            }

            widths[lead.Designator] = Snap.Clean(x);
        }

        string explanation =
            $"Table {goals.Table}: JT={Fmt(jt)} JH={Fmt(jh)}{(underBody ? " (heel under body)" : "")} JS={Fmt(js)}; " +
            $"L={Fmt(l.Min)}..{Fmt(l.Max)} T={Fmt(t.Min)}..{Fmt(t.Max)} Smin={Fmt(sMin)} Stol(RMS)={Fmt(sTolRms)}{stated}; " +
            $"Z={Fmt(z)}→{Fmt(zr)} G={Fmt(g)}→{Fmt(ipcGap)}{raised}{clipped}";
        return new RowLand(row, Snap.Clean(gr / 2), Snap.Clean(zr / 2), widths, goals, explanation) { Shifts = shifts };
    }

    /// <summary>
    /// Keeps a ball land the profile's minimum pad spacing from its nearest neighbour: Table 14-3's
    /// lands leave too little copper gap for a 0.26 mm ball at 0.4 mm pitch (NXP 98ASA00676D: 0.21
    /// lands 0.19 apart; request 20261219-2345 item 2), so the land is cut down to fit, and the
    /// report says so, as the lead lands are.
    /// </summary>
    private static GridLand Spaced(GridLand land, PackageGeometry package, FootprintStyle style, FootprintVariant variant, IssueList issues)
    {
        IReadOnlyList<PointTerminal> balls = package.Points;
        double nearest = double.PositiveInfinity;
        for (int i = 0; i < balls.Count; i++)
        {
            for (int j = i + 1; j < balls.Count; j++)
            {
                nearest = Math.Min(nearest, (balls[i].Centre - balls[j].Centre).Length);
            }
        }

        double limit = Snap.Down(nearest - style.MinPadSpacing + 1e-9, 0.01);
        if (!double.IsFinite(nearest) || land.Diameter <= limit + 1e-9 || !(limit > 0))
        {
            return land;
        }

        issues.Info("package.dims.b", FormattableString.Invariant($"{variant}: the {Fmt(land.Diameter)} mm ball land is cut to {Fmt(limit)} to keep {Fmt(style.MinPadSpacing)} mm between lands at {Fmt(nearest)} mm."));
        return new GridLand(limit, $"{land.Explanation}; cut to {Fmt(limit)} to keep {Fmt(style.MinPadSpacing)} mm from the next land at {Fmt(nearest)} mm");
    }

    /// <summary>
    /// An area array's land from the nominal ball diameter (IPC-7351 (2005) §14.4): Table 14-3's
    /// nominal land at the nominal density level, Table 14-5's land at maximum and least material
    /// condition at the most and least levels. A ball the tables do not list takes the reduction of
    /// the nearest listed ball, and that ball's spread from MMC to LMC.
    /// </summary>
    private static GridLand BallLand(BallGrid grid, int level, IpcDataSet data, IssueList issues)
    {
        double ball = grid.BallDiameter.Nominal;
        IpcBallLand row = data.BallLands.MinBy(r => Math.Abs(r.Ball - ball))
            ?? throw new InvalidOperationException($"{data.Id} has no ball grid land data.");
        string[] levels = ["least (LMC)", "nominal", "most (MMC)"];
        if (Math.Abs(row.Ball - ball) < 0.005)
        {
            double land = level switch { 0 => row.LandLmc, 1 => row.Land, _ => row.LandMmc };
            return new GridLand(land, $"Tables 14-3/14-5: {Fmt(ball)} mm ball, {Fmt(row.Reduction * 100)}% reduction; {levels[level]} land {Fmt(land)}");
        }

        // The nearest listed ball's own spread about its nominal land (Table 14-3's land variation,
        // Table 14-5's MMC and LMC): §14.4.1's 0.1 mm allowance holds for the larger balls, but the
        // 0.30 mm ball and below keep their MMC land at the nominal and come down 0.02-0.05 at LMC.
        // Adding the full ±0.05 to a 0.264 mm ball (EPC, library parts 1482 and 1471; request
        // 20261214-1000) made its most-material land 0.26, 0.19 apart at 0.45 pitch.
        double nominal = Snap.Nearest(ball * (1 - row.Reduction), 0.01);
        double sized = Snap.Clean(nominal + level switch { 0 => row.LandLmc - row.Land, 1 => 0, _ => row.LandMmc - row.Land });
        if (level == 1)
        {
            issues.Info("package.dims.b", $"IPC-7351 lists no {Fmt(ball)} mm ball: the lands use the {Fmt(row.Reduction * 100)}% reduction of the nearest listed ball ({Fmt(row.Ball)} mm). Check them against the manufacturer's recommendation.");
        }

        return new GridLand(sized, $"{Fmt(ball)} mm ball not in Tables 14-3/14-5: {Fmt(row.Reduction * 100)}% reduction (as {Fmt(row.Ball)} mm) = {Fmt(nominal)}, {levels[level]} land {Fmt(sized)} (the {Fmt(row.Ball)} mm ball's spread, {Fmt(row.LandMmc)}-{Fmt(row.LandLmc)} about {Fmt(row.Land)})");
    }

    /// <summary>
    /// How far a placed terminal's land may reach either side of its centre along its edge: up to
    /// the middle of the gap to each neighbouring terminal on the same edge (in any placed row),
    /// less half the minimum copper gap. Terminals of one width at one pitch give the uniform rule,
    /// (pitch − gap) / 2; a small terminal beside a large one gets its share of the gap between
    /// their edges rather than of the distance between their centres.
    /// </summary>
    private static double PlacedHalfWidthLimit(PackageGeometry package, LeadRow row, Lead lead, double spacing)
    {
        double half = double.PositiveInfinity;
        double o = lead.Offset, w = (lead.Width ?? row.TerminalWidth).Nominal;
        foreach (LeadRow other in package.Rows.Where(r => r.Side == row.Side && r.Placed))
        {
            foreach (Lead n in other.Leads.Where(n => !ReferenceEquals(n, lead)))
            {
                double nw = (n.Width ?? other.TerminalWidth).Nominal;
                double gap = Math.Abs(n.Offset - o) - (w / 2) - (nw / 2);
                half = Math.Min(half, (w / 2) + (gap / 2) - (spacing / 2));
            }
        }

        return half;
    }

    private static double Rss(double c, double f, double p) => Math.Sqrt((c * c) + (f * f) + (p * p));


    /// <summary>
    /// A row's terminal gap S and its IPC inner land gap G at a density level, before the minimum
    /// spacing and the clips: Smin = L min − 2 × T max (or the drawing's stated gap where larger),
    /// G = Smax − 2 × JH − the tolerance allowance, rounded down.
    /// </summary>
    private static (double SMin, double SMax, double STolRms, string Stated, double Jh, bool UnderBody, double G, double Gr) Gap(PackageGeometry package, LeadRow row, IpcLeadTypeData goals, int level, double f, double p)
    {
        Dimension l = row.TipDistance.Scale(2), t = row.TerminalLength;
        double jh = goals.Inner[level];
        double sMin = l.Min - (2 * t.Max);
        double sTolRms = Math.Sqrt((l.Spread * l.Spread) + (2 * t.Spread * t.Spread));
        double sMax = sMin + sTolRms;

        // A stated terminal gap (the drawing's S min, and S max if it gives one) is known better than
        // the stack of L and T tolerances: it replaces Smin when larger, and bounds Smax. A departure
        // from the plain IPC-7351 calculation (which derives S), so the explanation says so.
        string stated = "";
        if (row.InnerGap is { } gap && gap.Min > sMin + 1e-9)
        {
            sMin = gap.Min;
            sMax = Math.Max(sMin, gap.GivenMax is double givenMax ? Math.Min(sMax, givenMax) : sMax);
            sTolRms = sMax - sMin;
            stated = " (S from the drawing)";
        }

        // Tables 3-2 and 3-3 note 1: gull-wing leads whose heels reach under the body (Smin ≤ Amax)
        // use smaller heel goals, unless the terminal tolerance exceeds 0.5 mm.
        bool underBody = false;
        if (goals.InnerWhenLeadsUnderBody is { } reduced && t.Spread <= 0.5 + 1e-9)
        {
            double aMax = row.Side is PackageSide.Left or PackageSide.Right ? package.BodyLength.Max : package.BodyWidth.Max;
            if (sMin <= aMax + 1e-9)
            {
                jh = reduced[level];
                underBody = true;
            }
        }

        double g = sMax - (2 * jh) - Rss(sTolRms, f, p);
        double gr = Snap.Down(g, goals.Round.Inner);
        return (sMin, sMax, sTolRms, stated, jh, underBody, g, gr);
    }

    /// <summary>
    /// Whether a row's IPC heels would close its lands under <see cref="ClosedGapLimit"/> at any of
    /// the three density levels: a <see cref="HeelStop.WhenClosed"/> row then stops its heels at Smin
    /// on every level, so a level whose own heels would leave room doesn't come out closer or
    /// longer than a denser one (request 20261214-2130).
    /// </summary>
    private static bool ClosesAtAnyLevel(PackageGeometry package, LeadRow row, IpcLeadTypeData goals, double f, double p) =>
        Enumerable.Range(0, 3).Any(level => Gap(package, row, goals, level, f, p).Gr < ClosedGapLimit - 1e-9);
    /// <summary>
    /// Whether the package is two opposite rows of unequal terminals (a MicroSMP's long cathode
    /// pad against its short anode, as placed dfn or flat-lead terminals; TI RLT0007A's four short
    /// terminals against three long ones, request 20261222-0230 item 4): each land's heel already
    /// comes from its own terminal, but the minimum gap and the closed-gap warning must look at the
    /// pair, E − T1 − T2, not one terminal's E − 2 × T (request 20261214-1910).
    /// </summary>
    private static bool UnequalPair(PackageGeometry package)
    {
        if (package.Rows.Count != 2 || package.Rows.Any(r => r.IsTab || r.Leads.Count == 0 || r.Origin != default))
        {
            return false;
        }

        LeadRow a = package.Rows[0], b = package.Rows[1];
        return a.Side.Opposite() == b.Side
            && a.LeadType == b.LeadType
            && Math.Abs(a.TipDistance.Nominal - b.TipDistance.Nominal) < 1e-9
            && (Math.Abs(a.TerminalLength.Nominal - b.TerminalLength.Nominal) > 1e-9 || Math.Abs(a.TerminalLength.Max - b.TerminalLength.Max) > 1e-9);
    }

    /// <summary>
    /// The lands of an unequal pair (<see cref="UnequalPair"/>) kept the minimum pad spacing apart.
    /// Each row's inner edge (its distance from the centre on its own side, negative past it) is its
    /// own IPC heel; where the two come closer than the spacing, the gap between them is set to the
    /// spacing, centred in the terminals' nominal gap (E − T1 − T2), or, where that gap is smaller,
    /// to the terminals' own inner edges. Lands under 0.3 mm apart though the terminals are 0.3 mm
    /// further apart are warned about, as <see cref="WarnClosedGap"/> does for a matched pair.
    /// </summary>
    private static List<RowLand> Balance(PackageGeometry package, List<RowLand> rows, int level, FootprintStyle style, IssueList issues)
    {
        RowLand a = rows[0], b = rows[1];
        double e = a.Row.TipDistance.Nominal * 2;
        double ta = a.Row.TerminalLength.Nominal, tb = b.Row.TerminalLength.Nominal;
        double terminals = Snap.Clean(e - ta - tb);
        double da = (e / 2) - ta, db = (e / 2) - tb;
        double gap = a.Inner + b.Inner;
        string name = level switch { 0 => "IPC least (L)", 1 => "IPC nominal (N)", _ => "IPC most (M)" };
        if (gap < style.MinPadSpacing - 1e-9)
        {
            double ia, ib;
            string why;
            if (terminals >= style.MinPadSpacing - 1e-9)
            {
                double back = (terminals - style.MinPadSpacing) / 2;
                ia = Snap.Clean(da - back);
                ib = Snap.Clean(db - back);
                why = $" (the pair's lands {Fmt(gap)} apart, set {Fmt(style.MinPadSpacing)} apart, the minimum pad spacing, centred in the terminals' {Fmt(terminals)} gap, E − T1 − T2)";
            }
            else
            {
                ia = Snap.Clean(da);
                ib = Snap.Clean(db);
                why = $" (the pair's lands {Fmt(gap)} apart, set to the terminals' own inner edges, {Fmt(terminals)} apart, E − T1 − T2: the minimum pad spacing would leave them off the lands)";
                if (level == 1)
                {
                    issues.Warning("package", $"The lands are {Fmt(terminals)} mm apart, under the profile's {Fmt(style.MinPadSpacing)} mm minimum pad spacing: the terminals are only {Fmt(terminals)} mm apart (E − T1 − T2 nominal), and a wider gap would leave them off the lands. Check the spacing against your fabricator's limits.");
                }
            }

            a = a with { Inner = ia, Explanation = a.Explanation + why };
            b = b with { Inner = ib, Explanation = b.Explanation + why };
            gap = Snap.Clean(ia + ib);
        }

        if (gap < ClosedGapLimit - 1e-9 && terminals - gap >= ClosedGapMargin - 1e-9)
        {
            string message = $"The {name} lands are {Fmt(gap)} mm apart, under {Fmt(ClosedGapLimit)} mm though the terminals are {Fmt(terminals)} mm apart (E − T1 − T2): IPC-7351 runs each land's heel in from its own terminal's inner end, and the heel goals and tolerances close the gap. Check T1, T2 and their tolerances, or prefer the manufacturer's land pattern where it leaves more room.";
            if (!issues.All.Any(i => i.Message == message))
            {
                issues.Warning("package", message);
            }
        }

        return [a, b];
    }

    /// <summary>
    /// Warns when a level's lands come out under <see cref="ClosedGapLimit"/> apart (raised to the
    /// minimum pad spacing, or just above it) though the terminations are further apart (the
    /// drawing's G, else L − 2 × T nominal) by at least <see cref="ClosedGapMargin"/>, on a two-terminal part (a tab crosses the centre anyway,
    /// and a chip array's IPC lands keep a small gap by design). IPC sets the inner edge from Smin = L min − 2 × T max, so a wide T
    /// tolerance (a chip inductor's T 0.5 ± 0.3) or the bottom-only heel goals close the gap toward
    /// a bridging risk the report should show (request 20261214-0100). Rows alike warn once.
    /// </summary>
    /// <summary>How much closer than the terminations the lands must come before the gap is reported: small parts (a 1005 LED's 0.2 mm lands on 0.42 mm terminations) are left alone.</summary>
    private const double ClosedGapMargin = 0.3;

    /// <summary>The lands' gap under which they are reported: the 0.2 mm floor and the round-down step above it (request 20261214-0100 suggested 0.3 mm).</summary>
    private const double ClosedGapLimit = 0.3;

    private static void WarnClosedGap(PackageGeometry package, LeadRow row, int level, Dimension l, Dimension t, double sMin, double g, double gr, bool floored, FootprintStyle style, IssueList issues)
    {
        double nominal = row.InnerGap?.Nominal ?? (l.Nominal - (2 * t.Nominal));
        if (package.Rows.Count != 2 || package.Rows.Any(r => r.IsTab || r.Leads.Count != 1) || !(gr < ClosedGapLimit - 1e-9 && nominal - gr >= ClosedGapMargin - 1e-9))
        {
            return;
        }

        string name = level switch { 0 => "IPC least (L)", 1 => "IPC nominal (N)", _ => "IPC most (M)" };
        string computed = floored ? $" (computed {Fmt(g)}, raised to the {Fmt(style.MinPadSpacing)} mm minimum pad spacing)" : "";
        // Ends measured from an off-centre gap (a PLCC LED's unequal pads) see the real gap between two
        // different terminals: L1 − T1 − T2 rather than L − 2 × T.
        bool unequal = row.Origin != default;
        string head = $"The {name} lands are {Fmt(gr)} mm apart{computed}, under {Fmt(ClosedGapLimit)} mm though the terminations are {Fmt(nominal)} mm apart{(row.InnerGap is not null ? " (G)" : unequal ? " (L1 − T1 − T2)" : " (L − 2 × T)")}: ";

        // With the drawing's G in place of the L and T stack, T's tolerance is out of it: the heel goals
        // and the tolerance allowance alone close the gap (request 20261214-0400, from #998).
        string message = row.InnerGap is { } gap && Math.Abs(sMin - gap.Min) < 1e-9
            ? head + $"IPC-7351 sets the lands' inner edges from Smin, here the drawing's G min = {Fmt(sMin)} mm, less the heel goals and the tolerance allowance ({Fmt(sMin - g)} mm in all), so these alone close the gap. Check your fabricator holds it, or prefer the manufacturer's land pattern where it leaves more room."
            : head + (unequal
                ? $"IPC-7351 sets the lands' inner edges from Smin = L1 min − T1 max − T2 max = {Fmt(sMin)} mm, less the heel goals, so the pads' tolerances and the heel goals close the gap. Check T1, T2 and their tolerances, or give the drawing's gap as G."
                : $"IPC-7351 sets the lands' inner edges from Smin = L min − 2 × T max = {Fmt(sMin)} mm, less the heel goals, so a wide T tolerance closes the gap. Check T and its tolerance, or give the drawing's terminal gap as G.");
        if (!issues.All.Any(i => i.Message == message))
        {
            issues.Warning("package", message);
        }
    }

    private static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
