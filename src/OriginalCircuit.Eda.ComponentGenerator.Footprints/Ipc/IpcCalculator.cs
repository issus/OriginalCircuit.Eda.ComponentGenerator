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
            return new IpcLandPattern(variant, [], excess) { Grid = BallLand(grid, level, data, issues) };
        }

        double f = style.FabricationTolerance, p = style.PlacementTolerance;
        var rows = new List<RowLand>();
        double courtyard = 0;
        foreach (LeadRow row in package.Rows)
        {
            IpcLeadTypeData goals = data.For(row.LeadType, row.Pitch);
            rows.Add(CalculateRow(package, row, goals, level, f, p, style, issues));
            courtyard = Math.Max(courtyard, goals.Courtyard[level]);
        }

        return new IpcLandPattern(variant, rows, courtyard);
    }

    private static RowLand CalculateRow(PackageGeometry package, LeadRow row, IpcLeadTypeData goals, int level, double f, double p, FootprintStyle style, IssueList issues)
    {
        Dimension l = row.TipDistance.Scale(2), t = row.TerminalLength;
        double jt = goals.Outer[level], jh = goals.Inner[level], js = goals.Side[level];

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

        double z = l.Min + (2 * jt) + Rss(l.Spread, f, p);
        double g = sMax - (2 * jh) - Rss(sTolRms, f, p);
        double zr = Snap.Up(z, goals.Round.Outer);
        double gr = Snap.Down(g, goals.Round.Inner);
        // Opposite lands must keep the minimum copper gap across the centre (tabs may cross it).
        string raised = "";
        bool floored = false;
        if (gr < style.MinPadSpacing - 1e-9 && !row.IsTab)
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
        // terminations, whose lands are under the body by design.
        double ipcGap = gr;
        string clipped = "";
        if (row.LeadType == LeadType.GullWing && !row.IsTab)
        {
            double edge = row.Side is PackageSide.Left or PackageSide.Right ? package.BodyLength.Min : package.BodyWidth.Min;
            if (gr < edge - 1e-9 && edge < zr - 1e-9)
            {
                clipped = $"; heel clipped at the body edge (body {Fmt(edge)} min): G {Fmt(gr)}→{Fmt(edge)}, land {Fmt((zr - gr) / 2)}→{Fmt((zr - edge) / 2)} long";
                gr = edge;
            }
        }

        // A row whose heel stays within the terminals' smallest gap (a wound inductor's bottom-only
        // terminals): the lands' inner edges stop at Smin, rounded down, rather than run further in
        // than the terminals can reach. A departure from the plain IPC-7351 calculation, so the
        // explanation and an information note say so (request 20261214-1810).
        if (row.HeelWithinTerminalGap && !row.IsTab)
        {
            double within = Snap.Down(sMin, goals.Round.Inner);
            string source = stated.Length > 0 ? ", the drawing's G min" : ", L min − 2 × T max";
            if (gr < within - 1e-9)
            {
                clipped += $"; heel stopped at the terminals' smallest gap (Smin {Fmt(sMin)}{source}): G {Fmt(gr)}→{Fmt(within)}";
                const string Head = "The IPC lands' heels are stopped at the terminals' smallest gap";
                if (!issues.All.Any(i => i.Message.StartsWith(Head, StringComparison.Ordinal)))
                {
                    issues.Info("package", $"{Head} (Smin {Fmt(sMin)} mm{source}): the bottom-only heel goals would bring the lands to {Fmt(gr)} mm apart, inside the terminals' own gap, so they are set {Fmt(within)} mm apart.");
                }

                gr = within;
            }
        }

        WarnClosedGap(package, row, level, l, t, sMin, g, gr, floored, style, issues);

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
