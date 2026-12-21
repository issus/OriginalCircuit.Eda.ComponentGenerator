using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace OriginalCircuit.Eda.ComponentGenerator.Symbols;

/// <summary>A port pin's group and bit ("PA7" → "PA", 7).</summary>
/// <param name="Group">The port.</param>
/// <param name="Index">The bit.</param>
public readonly record struct PortBit(string Group, int Index);

/// <summary>Reading and drawing pin names.</summary>
public static partial class PinNames
{
    /// <summary>
    /// The port and bit of a general-purpose I/O pin name: PA7, P1_3, P1.3, PIO0_12, GPIO5, RA4,
    /// IO12. A name may go on past the bit after a separator (PA19/SWDIO, PA0-WKUP, PB3 (JTDO)).
    /// Null for anything else.
    /// </summary>
    public static PortBit? Port(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        Match m = PortPattern().Match(name.Trim().ToUpperInvariant());
        if (!m.Success)
        {
            return null;
        }

        string group = m.Groups["g"].Value;
        return int.TryParse(m.Groups["i"].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int index) ? new PortBit(group, index) : null;
    }

    /// <summary>
    /// Whether a name marks its signal active low: a leading n before a capital (nRESET), a
    /// leading ~, ! or /, a trailing #, a trailing _N, or TI's n or z after an upper-case stem
    /// (RESETn, PORz, CSn0). An n does not count where a mate pin (_P, p or the bare stem) makes
    /// it one half of a differential pair.
    /// </summary>
    public static bool LooksActiveLow(string name, IReadOnlyCollection<string>? allNames = null)
    {
        ArgumentNullException.ThrowIfNull(name);
        string n = name.Trim();
        if (n.Length < 2)
        {
            return false;
        }

        if ((n[0] == 'n' && char.IsUpper(n[1])) || n[0] is '~' or '!' or '/' || n[^1] == '#')
        {
            return true;
        }

        // The mate is looked for by the alternative that carries the marker: TI CDCI6214's XIN/FB_N
        // is half of the FB_P, FB_N pair (XOUT/FB_P), not an active-low XIN.
        string segment = n[(n.LastIndexOf('/') + 1)..];
        if (segment.EndsWith("_N", StringComparison.OrdinalIgnoreCase) && segment.Length > 2)
        {
            // A pair's negative half has a _P mate, or a bare one (DDR CK_n beside CK).
            string stem = segment[..^2];
            return !HasMate(allNames, stem + "_P", stem);
        }

        // TI's processor names put the marker after an upper-case stem, before any index:
        // DDR_RASn, RESETn, MCU_PORz, DDR_CSn0 (request 20261221-1200). DDR_CKn beside DDR_CK, or
        // DQSn0 beside DQS0 or DQSp0, is a differential pair's negative half instead
        // (20261219-2300 item 5).
        if (InnerMarker().Match(segment) is { Success: true } m)
        {
            string stem = m.Groups["s"].Value, index = m.Groups["i"].Value;
            return m.Groups["m"].Value == "z" || !HasMate(allNames, stem + "p" + index, stem + "P" + index, stem + "_P" + index, stem + index);
        }

        return false;
    }

    private static bool HasMate(IReadOnlyCollection<string>? allNames, params string[] mates) =>
        allNames is not null && allNames.Any(other => other.Split('/', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Any(alternative => mates.Contains(alternative, StringComparer.OrdinalIgnoreCase)));

    /// <summary>An upper-case stem, a lower-case active-low n or z, then an optional index.</summary>
    [GeneratedRegex(@"^(?<s>[A-Z0-9_]*[A-Z])(?<m>[nz])(?<i>\d*)$", RegexOptions.CultureInvariant)]
    private static partial Regex InnerMarker();

    /// <summary>
    /// The name without an active-low marker that the overbar replaces (nRESET → RESET, RESET# →
    /// RESET, ~CS → CS). A trailing _N is kept: it is part of the name as the datasheet writes it.
    /// </summary>
    public static string WithoutMarker(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        string n = name.Trim();
        if (n.Length >= 2 && n[0] == 'n' && char.IsUpper(n[1]))
        {
            return n[1..];
        }

        if (n.Length >= 2 && n[0] is '~' or '!' or '/')
        {
            return n[1..];
        }

        return n.Length >= 2 && n[^1] == '#' ? n[..^1] : n;
    }

    /// <summary>Altium's overbar: a backslash after each character.</summary>
    public static string Overbar(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var sb = new StringBuilder(text.Length * 2);
        foreach (char c in text)
        {
            sb.Append(c).Append('\\');
        }

        return sb.ToString();
    }

    /// <summary>The text of a name with Altium overbar markers removed, for measuring it.</summary>
    public static string Plain(string drawn)
    {
        ArgumentNullException.ThrowIfNull(drawn);
        return drawn.Replace("\\", "", StringComparison.Ordinal);
    }

    [GeneratedRegex(@"^(?:(?<g>P[A-K])\.?(?<i>\d{1,2})|(?<g>P\d{1,2})[._](?<i>\d{1,2})|(?<g>PIO\d{1,2})_(?<i>\d{1,2})|(?<g>GPIO)_?(?<i>\d{1,3})|(?<g>R[A-K])(?<i>\d)|(?<g>IO)(?<i>\d{1,3}))(?:[-\s(/].*)?$", RegexOptions.CultureInvariant)]
    private static partial Regex PortPattern();
}
