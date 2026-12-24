using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;

namespace OriginalCircuit.Eda.ComponentGenerator;

/// <summary>
/// One pad per land (the profile's <see cref="Profile.FootprintStyle.OnePadPerLand"/>; request
/// 20261214-2200, the library's rule #1229): where several pin numbers share one piece of copper,
/// the footprint has one pad, numbered with the lowest of them, and the symbol one pin for it.
/// Pads of different numbers are never stacked on one land. The shared numbers come from a
/// manufacturer land's <c>numbers</c>, a fused terminal's numbers, and an exposed pad with the
/// leads it joins.
/// </summary>
internal static class JoinedPads
{
    /// <summary>Each number folded into another, mapped to the one it becomes (the lowest of its group).</summary>
    public static Dictionary<string, string> Aliases(ComponentDefinition definition, PackageGeometry geometry)
    {
        var groups = new List<IReadOnlyList<string>>();
        foreach (ManufacturerPad pad in definition.LandPatterns?.Manufacturer?.Pads ?? [])
        {
            if (pad.Numbers is { Count: > 1 } numbers)
            {
                groups.Add(numbers);
            }
        }

        foreach ((string first, IReadOnlyList<string> more) in geometry.SharedNumbers)
        {
            groups.Add([first, .. more]);
        }

        foreach (ExposedPad ep in geometry.ExposedPads)
        {
            if (ep.Joins.Count > 0)
            {
                groups.Add([ep.Designator, .. ep.Joins]);
            }
        }

        // Union the groups (a land may share a number with an exposed pad's join).
        var parent = new Dictionary<string, string>(StringComparer.Ordinal);
        string Find(string x)
        {
            while (parent.TryGetValue(x, out string? up) && up != x)
            {
                x = up;
            }

            return x;
        }

        foreach (IReadOnlyList<string> group in groups)
        {
            var numbers = group.Select(n => n.Trim()).Where(n => n.Length > 0 && n != PackageGeometry.MechanicalDesignator).Distinct(StringComparer.Ordinal).ToList();
            foreach (string n in numbers)
            {
                parent.TryAdd(n, n);
            }

            for (int i = 1; i < numbers.Count; i++)
            {
                string a = Find(numbers[0]), b = Find(numbers[i]);
                if (a != b)
                {
                    // The lower number stays the root.
                    (string keep, string fold) = NaturalComparer.Instance.Compare(a, b) <= 0 ? (a, b) : (b, a);
                    parent[fold] = keep;
                }
            }
        }

        return parent.Keys.Where(n => Find(n) != n).ToDictionary(n => n, Find, StringComparer.Ordinal);
    }

    /// <summary>
    /// The footprint with each folded number's pads renamed to the number they become, and a pad that
    /// only repeated another's land on the same spot (a stacked copy) dropped. The copy that keeps
    /// the paste opening is kept.
    /// </summary>
    public static Footprint Merge(Footprint footprint, IReadOnlyDictionary<string, string> aliases)
    {
        if (aliases.Count == 0)
        {
            return footprint;
        }

        var kept = new List<Pad>();
        foreach (Pad pad in footprint.Pads)
        {
            Pad renamed = aliases.TryGetValue(pad.Designator, out string? to) ? pad with { Designator = to } : pad;
            int same = kept.FindIndex(k => k.Designator == renamed.Designator && SameLand(k, renamed));
            if (same < 0)
            {
                kept.Add(renamed);
            }
            else if (renamed.PasteEnabled && !kept[same].PasteEnabled)
            {
                kept[same] = renamed;
            }
        }

        return footprint with { Pads = kept };
    }

    /// <summary>
    /// The pinout with folded numbers' entries dropped where they name their pad alike. An entry
    /// that names it otherwise is an error: one pad can't take two names.
    /// </summary>
    public static Dictionary<string, string>? Pinout(Dictionary<string, string>? pinout, IReadOnlyDictionary<string, string> aliases, Validation.IssueList issues)
    {
        if (pinout is null || aliases.Count == 0)
        {
            return pinout;
        }

        var result = new Dictionary<string, string>(pinout, StringComparer.Ordinal);
        foreach ((string fold, string keep) in aliases)
        {
            if (!result.TryGetValue(fold, out string? name))
            {
                continue;
            }

            if (result.TryGetValue(keep, out string? kept) && !string.Equals(kept.Trim(), name.Trim(), StringComparison.Ordinal))
            {
                issues.Error($"package.pinout.{fold}", $"Pad {fold} is one land with pad {keep}, so they are one pad numbered {keep}: name them alike in package.pinout (here {kept.Trim()} and {name.Trim()}).");
                return null;
            }

            result[keep] = name;
            result.Remove(fold);
        }

        return result;
    }

    /// <summary>
    /// The footprint with each number's rectangular pads that touch or overlap along an edge
    /// (an exposed pad and its tabs: TI's routable lead frame's fingered pads and L corner leads,
    /// EPC's bars and their necks; request 20261215-0100; IPC lead lands run in to an exposed pad,
    /// request 20261215-0200) made one square-cornered polygon pad of their outline. Pads
    /// that differ in role or mask, touch only at a corner, or would enclose a hole stay apart. The
    /// paste is kept as it was.
    /// </summary>
    public static Footprint Unite(Footprint footprint)
    {
        var pads = footprint.Pads.ToList();
        var graphics = footprint.Graphics.ToList();
        bool changed = false;
        foreach ((string number, bool bottom) in pads.Select(p => (p.Designator, p.Bottom)).Distinct().ToList())
        {
            // Pads on opposite sides of the board are separate copper, wherever they lie.
            List<int> pieces = [.. Enumerable.Range(0, pads.Count).Where(i => pads[i].Designator == number && pads[i].Bottom == bottom && Plain(pads[i]))];
            foreach (List<int> group in Touching(pads, pieces).Where(g => g.Count > 1))
            {
                Pad first = pads[group[0]];
                if (group.Any(i => !Alike(first, pads[i])) || Outline([.. group.Select(i => pads[i].Bounds)]) is not { } outline)
                {
                    continue;
                }

                // The anchor is the largest piece's centre (Altium anchors a custom pad inside its copper).
                Pad largest = group.Select(i => pads[i]).MaxBy(p => p.Width * p.Height)!;

                // The paste stays as it was: the pad's own opening where every piece used its own
                // alike, else separate openings for the pieces that did (a tab beside a pad with
                // its own windows).
                bool ownPaste = group.All(i => pads[i].PasteEnabled && pads[i].PasteExpansion == largest.PasteExpansion);
                if (!ownPaste)
                {
                    graphics.AddRange(group.Select(i => pads[i]).Where(p => p.PasteEnabled)
                        .Select(p => new FootprintPolygon(bottom ? FootprintLayer.BottomPaste : FootprintLayer.TopPaste, p.Bounds.Inflate(p.PasteExpansion ?? 0).Corners)));
                }

                Pad united = Pad.Polygon(number, largest.Centre, [.. outline.Select(v => new Vec2(Snap.Clean(v.X - largest.Centre.X), Snap.Clean(v.Y - largest.Centre.Y)))]) with
                {
                    Role = largest.Role,
                    Bottom = bottom,
                    SolderMaskExpansion = largest.SolderMaskExpansion,
                    PasteExpansion = ownPaste ? largest.PasteExpansion : null,
                    PasteEnabled = ownPaste,
                };
                pads[group[0]] = united;
                foreach (int i in group.Skip(1))
                {
                    pads[i] = null!;
                }

                changed = true;
            }

            pads.RemoveAll(p => p is null);
        }

        return changed ? footprint with { Pads = pads, Graphics = graphics } : footprint;
    }

    /// <summary>
    /// A rectangle square to the axes, with no hole. A rounded one counts too: an IPC lead land that
    /// runs in to join its exposed pad (a dfn's drain leads; request 20261215-0200) is one land with
    /// it, and the united outline takes square corners.
    /// </summary>
    private static bool Plain(Pad p) =>
        p.Shape is PadShape.Rectangle or PadShape.RoundedRectangle && p.Drill is null && p.Outline is null && Math.Abs(Math.IEEERemainder(p.Rotation, 90)) < 1e-6;

    /// <summary>
    /// Pieces that may be one pad: the same mask, and a mechanical pad never with a lead or exposed
    /// pad. A lead land and its exposed pad are alike (the run-in join).
    /// </summary>
    private static bool Alike(Pad a, Pad b) =>
        (a.Role == PadRole.Mechanical) == (b.Role == PadRole.Mechanical) && a.SolderMaskExpansion == b.SolderMaskExpansion;

    /// <summary>The pieces in groups that touch along an edge (a shared length, not just a corner), each group in list order.</summary>
    private static List<List<int>> Touching(List<Pad> pads, List<int> pieces)
    {
        var groups = new List<List<int>>();
        var seen = new HashSet<int>();
        foreach (int start in pieces)
        {
            if (!seen.Add(start))
            {
                continue;
            }

            var group = new List<int> { start };
            for (int k = 0; k < group.Count; k++)
            {
                Rect2 a = pads[group[k]].Bounds;
                foreach (int other in pieces.Where(o => !seen.Contains(o)))
                {
                    Rect2 b = pads[other].Bounds;
                    double overlapX = Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X);
                    double overlapY = Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y);
                    if (overlapX > -1e-6 && overlapY > -1e-6 && Math.Max(overlapX, overlapY) > 1e-6)
                    {
                        seen.Add(other);
                        group.Add(other);
                    }
                }
            }

            group.Sort();
            groups.Add(group);
        }

        return groups;
    }

    /// <summary>
    /// The outline of a union of rectangles, anticlockwise without repeated or collinear points; null
    /// when it isn't one simple outline (a hole, or pieces meeting only at a corner).
    /// </summary>
    internal static IReadOnlyList<Vec2>? Outline(IReadOnlyList<Rect2> rects)
    {
        double[] xs = Edges(rects.SelectMany(r => new[] { r.Min.X, r.Max.X }));
        double[] ys = Edges(rects.SelectMany(r => new[] { r.Min.Y, r.Max.Y }));
        int nx = xs.Length - 1, ny = ys.Length - 1;
        bool Filled(int i, int j) => i >= 0 && j >= 0 && i < nx && j < ny
            && rects.Any(r => r.Contains(new Vec2((xs[i] + xs[i + 1]) / 2, (ys[j] + ys[j + 1]) / 2), 1e-9));

        // Each filled cell's sides that face an empty one, anticlockwise round the filled region,
        // from one grid corner (i, j) to the next.
        var next = new Dictionary<(int, int), (int, int)>();
        for (int i = 0; i < nx; i++)
        {
            for (int j = 0; j < ny; j++)
            {
                if (!Filled(i, j))
                {
                    continue;
                }

                foreach (((int, int) from, (int, int) to, bool open) in new[]
                {
                    ((i, j), (i + 1, j), !Filled(i, j - 1)),
                    ((i + 1, j), (i + 1, j + 1), !Filled(i + 1, j)),
                    ((i + 1, j + 1), (i, j + 1), !Filled(i, j + 1)),
                    ((i, j + 1), (i, j), !Filled(i - 1, j)),
                })
                {
                    if (open && !next.TryAdd(from, to))
                    {
                        return null; // two edges leave one corner: pieces meet only there
                    }
                }
            }
        }

        if (next.Count == 0)
        {
            return null;
        }

        var loop = new List<(int I, int J)>();
        (int, int) at = next.Keys.Min();
        do
        {
            loop.Add(at);
            at = next[at];
        }
        while (at != loop[0] && loop.Count <= next.Count);

        if (loop.Count != next.Count)
        {
            return null; // more than one loop: a hole, or pieces apart
        }

        var points = new List<Vec2>();
        for (int k = 0; k < loop.Count; k++)
        {
            (int pi, int pj) = loop[(k + loop.Count - 1) % loop.Count];
            (int ci, int cj) = loop[k];
            (int ni, int nj) = loop[(k + 1) % loop.Count];
            if ((ci - pi) * (nj - cj) != (cj - pj) * (ni - ci))
            {
                points.Add(new Vec2(xs[ci], ys[cj]));
            }
        }

        return points;
    }

    private static double[] Edges(IEnumerable<double> values)
    {
        var sorted = values.Order().ToList();
        var kept = new List<double>();
        foreach (double v in sorted)
        {
            if (kept.Count == 0 || v - kept[^1] > 1e-6)
            {
                kept.Add(v);
            }
        }

        return [.. kept];
    }

    private static bool SameLand(Pad a, Pad b) =>
        a.Shape == b.Shape && Math.Abs(a.Centre.X - b.Centre.X) < 1e-6 && Math.Abs(a.Centre.Y - b.Centre.Y) < 1e-6
        && Math.Abs(a.Width - b.Width) < 1e-6 && Math.Abs(a.Height - b.Height) < 1e-6 && Math.Abs(a.Rotation - b.Rotation) < 1e-6
        && a.Drill == b.Drill && a.Bottom == b.Bottom;
}
