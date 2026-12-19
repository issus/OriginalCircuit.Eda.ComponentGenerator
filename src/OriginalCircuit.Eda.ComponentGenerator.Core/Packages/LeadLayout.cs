using System.Globalization;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages;

/// <summary>A lead place before numbering: its side and its offset along the side.</summary>
/// <param name="Side">The side.</param>
/// <param name="Offset">Its offset along the side from the centre line.</param>
public readonly record struct LeadPlace(PackageSide Side, double Offset);

/// <summary>
/// Lead places in IPC-7351 order, matching the STEP component templates: down the left side
/// (pin 1 at the top), along the bottom, up the right and back along the top.
/// </summary>
public static class LeadLayout
{
    /// <summary>The offsets of <paramref name="count"/> leads along a side, in pin order.</summary>
    public static IEnumerable<double> Offsets(PackageSide side, int count, double pitch)
    {
        for (int j = 0; j < count; j++)
        {
            double up = (j - ((count - 1) / 2.0)) * pitch;
            yield return Math.Round(side is PackageSide.Left or PackageSide.Top ? -up : up, 9);
        }
    }

    /// <summary>Places for leads on the left and right: down the left, up the right.</summary>
    public static IReadOnlyList<LeadPlace> Dual(int perSide, double pitch) =>
        [.. Offsets(PackageSide.Left, perSide, pitch).Select(o => new LeadPlace(PackageSide.Left, o)),
         .. Offsets(PackageSide.Right, perSide, pitch).Select(o => new LeadPlace(PackageSide.Right, o))];

    /// <summary>Places round four sides: down the left, along the bottom, up the right, back along the top.</summary>
    public static IReadOnlyList<LeadPlace> Quad(int perLeftRight, int perTopBottom, double pitch) =>
        [.. Offsets(PackageSide.Left, perLeftRight, pitch).Select(o => new LeadPlace(PackageSide.Left, o)),
         .. Offsets(PackageSide.Bottom, perTopBottom, pitch).Select(o => new LeadPlace(PackageSide.Bottom, o)),
         .. Offsets(PackageSide.Right, perLeftRight, pitch).Select(o => new LeadPlace(PackageSide.Right, o)),
         .. Offsets(PackageSide.Top, perTopBottom, pitch).Select(o => new LeadPlace(PackageSide.Top, o))];

    /// <summary>
    /// Numbers places 1, 2, … in order, skipping omitted places (numbered as if every place were
    /// filled), and groups them by side. With <paramref name="byPlace"/> a lead keeps its place
    /// number instead, so an SO-16 without places 11 to 14 has leads 1 to 10, 15 and 16.
    /// </summary>
    public static Dictionary<PackageSide, List<Lead>> Number(IReadOnlyList<LeadPlace> places, IReadOnlyCollection<int> omit, bool byPlace = false)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(omit);
        var rows = new Dictionary<PackageSide, List<Lead>>();
        int pin = 0;
        for (int i = 0; i < places.Count; i++)
        {
            if (omit.Contains(i + 1))
            {
                continue;
            }

            pin = byPlace ? i + 1 : pin + 1;
            LeadPlace p = places[i];
            if (!rows.TryGetValue(p.Side, out List<Lead>? row))
            {
                rows[p.Side] = row = [];
            }

            row.Add(new Lead(pin.ToString(CultureInfo.InvariantCulture), p.Offset));
        }

        return rows;
    }
}
