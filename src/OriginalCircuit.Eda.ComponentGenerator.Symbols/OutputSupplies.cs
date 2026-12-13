using System.Globalization;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using PlacedPin = OriginalCircuit.Eda.ComponentGenerator.Symbols.SymbolGenerator.PlacedPin;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>
/// Supplies dedicated to a bank of outputs (a clock generator's VDD_Y0_Y1, VDDO3, VCC_OUT), drawn
/// on the part that holds those outputs, directly above them (request 20261213-1300). A supply's
/// bank is, in turn: the pins its <c>supplies</c> field names; the other pins of a <c>group</c>
/// it shares with them; or what its name gives, where the supplies' names divide the outputs
/// into banks.
/// </summary>
internal static partial class OutputSupplies
{
    /// <summary>
    /// Each bank supply's pins: the supply's pin index to the indices of the pins it supplies.
    /// Supplies placed by hand, and hidden ones, have none: they stay where they are.
    /// </summary>
    internal static Dictionary<int, IReadOnlyList<int>> Banks(IReadOnlyList<PlacedPin> pins, IssueList issues, List<string> notes)
    {
        var banks = new Dictionary<int, IReadOnlyList<int>>();
        // A supply placed by hand stays where it was put, but its name still counts towards the banks.
        var supplies = pins.Where(p => Supply(p) && !p.Pin.Hidden).ToList();
        bool Free(PlacedPin p) => p.Pin.Placement?.Places != true;
        var others = pins.Where(p => !p.Pin.Hidden && !Power(p)).ToList();
        if (supplies.Count == 0 || others.Count == 0)
        {
            return banks;
        }

        var named = new List<PlacedPin>();
        foreach (PlacedPin s in supplies)
        {
            if (s.Pin.Supplies is { Count: > 0 } given)
            {
                var targets = new SortedSet<int>();
                for (int j = 0; j < given.Count; j++)
                {
                    List<int> matched = Matching(others, given[j]);
                    if (matched.Count == 0)
                    {
                        issues.Warning($"pins[{s.Index}].supplies[{j}]", $"'{given[j]}' names no pin, pin pair or group of signal pins: pin {s.Pin.Number} {s.Pin.Name} stays with the supplies for it.");
                    }

                    targets.UnionWith(matched);
                }

                if (targets.Count > 0 && Free(s))
                {
                    banks[s.Index] = [.. targets];
                }
            }
            else if (s.Pin.Group is { Length: > 0 } group && others.Where(p => string.Equals(p.Pin.Group, group, StringComparison.Ordinal)).Select(p => p.Index).ToList() is { Count: > 0 } grouped)
            {
                if (Free(s))
                {
                    banks[s.Index] = grouped;
                }
            }
            else
            {
                named.Add(s);
            }
        }

        foreach ((int supply, IReadOnlyList<int> targets) in FromNames(named, others, notes).Where(b => Free(pins.First(p => p.Index == b.Supply))))
        {
            banks[supply] = targets;
        }

        return banks;
    }

    /// <summary>
    /// Marks each bank's pins with their supply and their bank's first group, so the ordering keeps the
    /// bank's groups together (CG0's CLKout0_1 and CLKout12_13 before CG1's CLKout2_3) and a split
    /// keeps them on one part (request 20261213-1900). A pin in two banks goes with the first.
    /// </summary>
    internal static List<PlacedPin> Marked(List<PlacedPin> pins, Dictionary<int, IReadOnlyList<int>> banks)
    {
        var of = new Dictionary<int, (int Supply, string? Lead)>();
        foreach ((int supply, IReadOnlyList<int> targets) in banks.OrderBy(b => b.Key))
        {
            var members = pins.Where(p => targets.Contains(p.Index)).ToList();
            string? lead = members.Select(p => p.Pin.Group).OfType<string>().Where(g => g.Length > 0).Min(NaturalComparer.Instance);
            foreach (PlacedPin p in members)
            {
                of.TryAdd(p.Index, (supply, lead));
            }
        }

        return [.. pins.Select(p => of.TryGetValue(p.Index, out var b) ? p with { BankOf = b.Supply, BankLead = b.Lead } : p)];
    }

    /// <summary>
    /// The rows each bank's supplies take above it, by the bank's <see cref="SymbolGenerator.PlacedPin.BankOf"/>,
    /// once drawn with their outputs: one for each supply (VCC_OUT seven times) and the blank row under
    /// them (requests 20261213-2330 and 20261214-0030).
    /// </summary>
    internal static IReadOnlyDictionary<int, int> Rows(List<PlacedPin> pins, Dictionary<int, IReadOnlyList<int>> banks)
    {
        var rows = new Dictionary<int, int>();
        foreach ((int _, IReadOnlyList<int> targets) in banks)
        {
            if (pins.Where(p => targets.Contains(p.Index)).Select(p => p.BankOf).OfType<int>().DefaultIfEmpty(-1).Min() is int bank and >= 0)
            {
                rows[bank] = rows.GetValueOrDefault(bank, 1) + 1;
            }
        }

        return rows;
    }

    /// <summary>
    /// Puts each bank supply on a multi-part symbol on the part that holds its bank, on the side and
    /// in the zone of the bank's first pin, where the ordering puts it above that pin, one blank row between; a
    /// supply the split already put there is placed so too. A bank still spread over parts takes its
    /// supply to the part with most of it (request 20261213-1900).
    /// </summary>
    internal static List<List<PlacedPin>> WithBanks(List<List<PlacedPin>> parts, Dictionary<int, IReadOnlyList<int>> banks, List<string> notes)
    {
        if (parts.Count < 2 || banks.Count == 0)
        {
            return parts;
        }

        var result = parts.Select(p => p.ToList()).ToList();
        var where = new Dictionary<int, int>();
        for (int i = 0; i < result.Count; i++)
        {
            foreach (PlacedPin p in result[i])
            {
                where[p.Index] = i;
            }
        }

        foreach ((int supply, IReadOnlyList<int> targets) in banks.OrderBy(b => b.Key))
        {
            var onParts = targets.Where(where.ContainsKey).Select(t => where[t]).Distinct().ToList();
            if (!where.TryGetValue(supply, out int from) || onParts.Count == 0)
            {
                continue;
            }

            PlacedPin s = result[from].First(p => p.Index == supply);
            int Held(int part) => targets.Count(t => where.TryGetValue(t, out int w) && w == part);
            int to = onParts.OrderByDescending(Held).ThenBy(i => i).First();
            var onTo = targets.Where(t => where.TryGetValue(t, out int w) && w == to).ToList();
            PlacedPin first = SymbolGenerator.Order(result[to].Where(p => onTo.Contains(p.Index))).First();
            result[from].Remove(s);
            result[to].Add(s with { Side = first.Side, Zone = first.Zone, Part = first.Part, Bank = onTo, JoinKey = BankKey(first) });
            where[supply] = to;
            string with = onParts.Count > 1
                ? string.Create(CultureInfo.InvariantCulture, $"with {onTo.Count} of the {targets.Count} outputs it supplies (the rest are on part{(onParts.Count > 2 ? "s" : "")} {string.Join(", ", onParts.Where(i => i != to).Order().Select(i => i + 1))})")
                : "with the outputs it supplies";
            notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: pin {s.Pin.Number} {s.Pin.Name} goes on part {to + 1} above {first.Pin.Name}, {with}"));
        }

        // Each part's banks, by their supplies' names (request 20261214-0030).
        for (int i = 0; i < result.Count; i++)
        {
            var names = SymbolGenerator.Order(result[i]).Where(p => p.Bank is not null).Select(p => Plain(p.Pin.Name)).Distinct(StringComparer.Ordinal).ToList();
            if (names.Count > 0)
            {
                notes.Add(string.Create(CultureInfo.InvariantCulture, $"symbol: part {i + 1} carries the bank{(names.Count > 1 ? "s" : "")} of {string.Join(", ", names)}"));
            }
        }

        return result;
    }

    /// <summary>
    /// The group key of the supplies moved above a bank: one group of their own, so a blank row parts
    /// them from the bank's first pin and the bank's supplies sit together (request 20261213-2330).
    /// </summary>
    private static string BankKey(PlacedPin first) => string.Create(CultureInfo.InvariantCulture, $"bank:{first.Index}");

    /// <summary>Puts each moved bank supply directly above the first pin of its bank on its side.</summary>
    internal static List<PlacedPin> AboveBank(List<PlacedPin> ordered)
    {
        var result = new List<PlacedPin>(ordered);
        foreach (PlacedPin s in ordered.Where(p => p.Bank is not null))
        {
            result.Remove(s);
            int at = result.FindIndex(p => p.Side == s.Side && p.Zone == s.Zone && s.Bank!.Contains(p.Index));
            result.Insert(at < 0 ? Math.Min(ordered.IndexOf(s), result.Count) : at, s);
        }

        return result;
    }

    /// <summary>
    /// Banks from the supplies' names: VDD_Y0_Y1 supplies Y0 and Y1; VDDO3 (or VDDO_3) OUT3;
    /// VDDO_23 OUT2 and OUT3 where there is no OUT23, and VDDO_01 OUT0 and OUT1; VCC_OUT, VDDO or VCCO without a number every
    /// output. Indexed names count only where together they divide the outputs they name into
    /// banks, each output in exactly one: four VDDOs for twelve outputs (banks the names don't
    /// give) are left alone.
    /// </summary>
    private static List<(int Supply, IReadOnlyList<int> Targets)> FromNames(List<PlacedPin> supplies, List<PlacedPin> others, List<string> notes)
    {
        var outputs = others.Where(Output).ToList();
        var result = new List<(int, IReadOnlyList<int>)>();
        if (supplies.Count == 0 || outputs.Count == 0)
        {
            return result;
        }

        // The outputs by stem (Y0 for Y0_P and Y0_N, OUT3 for OUT3 and OUT3b), and the indexed
        // ones by family prefix and number.
        var byStem = outputs.GroupBy(p => Stem(p.Pin.Name), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(p => p.Index).ToList(), StringComparer.Ordinal);
        var indexed = byStem.Keys.Select(k => (Stem: k, Match: IndexedStem().Match(k))).Where(x => x.Match.Success)
            .Select(x => (x.Stem, Prefix: x.Match.Groups[1].Value, Number: int.Parse(x.Match.Groups[2].Value, CultureInfo.InvariantCulture))).ToList();
        string? family = indexed.Select(x => x.Prefix).Distinct(StringComparer.Ordinal).ToList() switch
        {
            [string only] => only,
            var many when many.Contains("OUT") => "OUT",
            _ => null,
        };

        var claims = new Dictionary<string, List<string>>(StringComparer.Ordinal); // supply name -> output stems
        var generic = new List<PlacedPin>();
        foreach (PlacedPin s in supplies)
        {
            string name = Plain(s.Pin.Name);
            if (claims.ContainsKey(name))
            {
                continue;
            }

            if (ListedBank().Match(name) is { Success: true } listed)
            {
                var stems = listed.Groups[1].Value.Split('_');
                if (stems.All(byStem.ContainsKey))
                {
                    claims[name] = [.. stems];
                }
            }
            else if (NumberedBank().Match(name) is { Success: true } numbered && family is not null)
            {
                string digits = numbered.Groups[1].Value;
                string Of(int n) => indexed.FirstOrDefault(x => x.Prefix == family && x.Number == n).Stem;
                if ((digits.Length == 1 || digits[0] != '0') && Of(int.Parse(digits, CultureInfo.InvariantCulture)) is string one)
                {
                    claims[name] = [one];
                }
                else if (digits.Length > 1 && digits.Select(d => Of(d - '0')).ToList() is var each && each.All(x => x is not null))
                {
                    claims[name] = [.. each!];
                }
            }
            else if (GenericBank().IsMatch(name))
            {
                generic.Add(s);
            }
        }

        if (claims.Count > 0)
        {
            // Each output named once, and every output of each family named: the names divide the
            // outputs into banks. Otherwise they say too little to go on.
            var named = claims.Values.SelectMany(x => x).ToList();
            var prefixes = named.Select(x => IndexedStem().Match(x)).Where(m => m.Success).Select(m => m.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            var family0 = indexed.Where(x => prefixes.Contains(x.Prefix)).Select(x => x.Stem).ToHashSet(StringComparer.Ordinal);
            if (named.Count != named.Distinct(StringComparer.Ordinal).Count() || !family0.IsSubsetOf(named))
            {
                notes.Add($"symbol: the output supplies' names ({string.Join(", ", claims.Keys)}) don't divide the outputs into banks: give each supply pin its supplies to draw it with its outputs");
                return result;
            }

            foreach (PlacedPin s in supplies)
            {
                if (claims.TryGetValue(Plain(s.Pin.Name), out List<string>? stems))
                {
                    result.Add((s.Index, [.. stems.SelectMany(x => byStem[x]).Order()]));
                }
            }
        }
        else if (generic.Count > 0)
        {
            IReadOnlyList<int> all = [.. outputs.Select(p => p.Index).Order()];
            result.AddRange(generic.Select(s => (s.Index, all)));
        }

        return result;
    }

    /// <summary>The pins a <c>supplies</c> entry names: a group, a pin name, or a pin pair's stem (OUT3 for OUT3 and OUT3b, Y0 for Y0_P and Y0_N).</summary>
    private static List<int> Matching(List<PlacedPin> pins, string entry)
    {
        string e = Plain(entry);
        return [.. pins.Where(p => string.Equals(p.Pin.Group?.Trim(), entry.Trim(), StringComparison.OrdinalIgnoreCase) || Plain(p.Pin.Name) == e || Stem(p.Pin.Name) == e).Select(p => p.Index)];
    }

    private static bool Supply(PlacedPin p) => p.Role.Id.StartsWith("power.in", StringComparison.Ordinal);

    private static bool Power(PlacedPin p) => p.Role.Id.StartsWith("power.", StringComparison.Ordinal) || p.Role.Id.StartsWith("ground", StringComparison.Ordinal) || p.Role.Id is "nc" or "thermal";

    private static bool Output(PlacedPin p) => p.Role.Id is "clock.out" or "signal.out" or "analog.out";

    private static string Plain(string name) => PinNames.Plain(name).Trim().ToUpperInvariant();

    /// <summary>A pin name without the mark of its half of a pair: Y0_P and Y0_N are Y0; OUT3b, U0P and OUT0+ are OUT3, U0 and OUT0.</summary>
    internal static string Stem(string name)
    {
        string n = Plain(name);
        foreach (string suffix in new[] { "_P", "_N", "+", "-" })
        {
            if (n.Length > suffix.Length && n.EndsWith(suffix, StringComparison.Ordinal))
            {
                return n[..^suffix.Length];
            }
        }

        return n.Length > 1 && char.IsDigit(n[^2]) && n[^1] is 'P' or 'N' or 'B' ? n[..^1] : n;
    }

    [GeneratedRegex(@"^([A-Z]+?)_?(\d+)$")]
    private static partial Regex IndexedStem();

    [GeneratedRegex(@"^(?:VDD|VCC|VDDO|VCCO)_([A-Z]+\d+(?:_[A-Z]+\d+)*)$")]
    private static partial Regex ListedBank();

    [GeneratedRegex(@"^(?:VDDO|VCCO|VDD_?OUT|VCC_?OUT)_?(\d+)$")]
    private static partial Regex NumberedBank();

    [GeneratedRegex(@"^(?:VDDO|VCCO|VDD_?OUT|VCC_?OUT)$")]
    private static partial Regex GenericBank();
}
