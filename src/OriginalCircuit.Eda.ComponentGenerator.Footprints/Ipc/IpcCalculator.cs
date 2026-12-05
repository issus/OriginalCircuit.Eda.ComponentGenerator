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
}

/// <summary>A density level's land pattern for a package.</summary>
/// <param name="Variant">The density level.</param>
/// <param name="Rows">The lands, one entry per lead row.</param>
/// <param name="CourtyardExcess">The courtyard excess the lead types call for (the largest of the rows).</param>
public sealed record IpcLandPattern(FootprintVariant Variant, IReadOnlyList<RowLand> Rows, double CourtyardExcess);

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
        if (gr < style.MinPadSpacing - 1e-9 && !row.IsTab)
        {
            raised = $" (G raised to the {Fmt(style.MinPadSpacing)} minimum pad spacing)";
            gr = Snap.Up(style.MinPadSpacing, 0.01);
        }

        double pitch = row.Pitch ?? double.PositiveInfinity;
        var widths = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (Lead lead in row.Leads)
        {
            Dimension w = lead.Width ?? row.TerminalWidth;
            double x = Snap.Up(w.Min + (2 * js) + Rss(w.Spread, f, p), goals.Round.Side);
            double limit = pitch - style.MinPadSpacing;
            if (x > limit)
            {
                // The goal would leave less than the minimum copper gap between neighbours.
                x = Snap.Down(limit, 0.01);
            }

            widths[lead.Designator] = Snap.Clean(x);
        }

        string explanation =
            $"Table {goals.Table}: JT={Fmt(jt)} JH={Fmt(jh)}{(underBody ? " (heel under body)" : "")} JS={Fmt(js)}; " +
            $"L={Fmt(l.Min)}..{Fmt(l.Max)} T={Fmt(t.Min)}..{Fmt(t.Max)} Smin={Fmt(sMin)} Stol(RMS)={Fmt(sTolRms)}; " +
            $"Z={Fmt(z)}→{Fmt(zr)} G={Fmt(g)}→{Fmt(gr)}{raised}";
        return new RowLand(row, Snap.Clean(gr / 2), Snap.Clean(zr / 2), widths, goals, explanation);
    }

    private static double Rss(double c, double f, double p) => Math.Sqrt((c * c) + (f * f) + (p * p));

    private static string Fmt(double v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
}
