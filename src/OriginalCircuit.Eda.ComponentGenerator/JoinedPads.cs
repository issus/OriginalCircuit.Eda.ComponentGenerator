using OriginalCircuit.Eda.ComponentGenerator.Definitions;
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

    private static bool SameLand(Pad a, Pad b) =>
        a.Shape == b.Shape && Math.Abs(a.Centre.X - b.Centre.X) < 1e-6 && Math.Abs(a.Centre.Y - b.Centre.Y) < 1e-6
        && Math.Abs(a.Width - b.Width) < 1e-6 && Math.Abs(a.Height - b.Height) < 1e-6 && Math.Abs(a.Rotation - b.Rotation) < 1e-6
        && a.Drill == b.Drill;
}
