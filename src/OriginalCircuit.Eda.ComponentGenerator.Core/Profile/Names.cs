using System.Text;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

namespace OriginalCircuit.Eda.ComponentGenerator.Profile;

/// <summary>Builds library item and file names from a definition and the profile's naming templates.</summary>
public static class Names
{
    /// <summary>
    /// The longest footprint name Altium keeps: each footprint is stored under its name, and a
    /// compound file storage name holds at most 31 characters.
    /// </summary>
    public const int MaxFootprintNameLength = 31;

    /// <summary>The manufacturer as names write it ("Texas Instruments" → "TI"; others upper-cased).</summary>
    public static string? Manufacturer(string? manufacturer, NamingStyle naming)
    {
        ArgumentNullException.ThrowIfNull(naming);
        if (string.IsNullOrWhiteSpace(manufacturer))
        {
            return null;
        }

        return ShortForm(manufacturer.Trim(), naming) ?? manufacturer.Trim().ToUpperInvariant();
    }

    /// <summary>
    /// The profile's short form for a manufacturer: its own entry, else the entry for the name without
    /// a trailing company suffix ("Monolithic Power Systems Inc." and ", Inc." find "Monolithic Power
    /// Systems"; request 20261211-0610). Null when the profile has none.
    /// </summary>
    private static string? ShortForm(string manufacturer, NamingStyle naming)
    {
        if (naming.Manufacturers.TryGetValue(manufacturer, out string? shortName))
        {
            return shortName;
        }

        string bare = s_companySuffix.Replace(manufacturer, "");
        return bare.Length > 0 && bare != manufacturer && naming.Manufacturers.TryGetValue(bare, out shortName) ? shortName : null;
    }

    /// <summary>A company suffix at the end of a name, with the comma or space before it.</summary>
    private static readonly System.Text.RegularExpressions.Regex s_companySuffix = new(
        @"(?:,?\s+(?:Inc\.?|Incorporated|Corp\.?|Corporation|Ltd\.?|Limited|Co\.,?\s*Ltd\.?|Pte\.?\s*Ltd\.?|LLC|L\.L\.C\.|GmbH|AG|S\.A\.|B\.V\.|N\.V\.|plc|K\.K\.))+$",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));

    /// <summary>
    /// Whether names would spell out a long manufacturer name: one of several words with no
    /// short form in the profile ("Toshiba Semiconductor and Storage"). A one-word name is its
    /// own short form.
    /// </summary>
    public static bool LacksShortForm(string? manufacturer, NamingStyle naming)
    {
        ArgumentNullException.ThrowIfNull(naming);
        return !string.IsNullOrWhiteSpace(manufacturer) && ShortForm(manufacturer.Trim(), naming) is null
            && manufacturer.Trim().Contains(' ', StringComparison.Ordinal);
    }

    /// <summary>
    /// The footprint base name, before the variant suffix: the definition's explicit name; else the
    /// profile template filled with the manufacturer, package name, code and pinout when the package
    /// has a name; else the family's own name for generic parts ("RES 0603_1608"), followed by the
    /// pinout. Null if there is none. Without <paramref name="withPinout"/> the pinout is left out:
    /// the 3D body's name, which is the same whatever the pads are called.
    /// </summary>
    public static string? FootprintBase(ComponentDefinition definition, PackageFamily family, NamingStyle naming, bool withPinout = true)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(family);
        ArgumentNullException.ThrowIfNull(naming);
        PackageDefinition package = definition.Package!;
        if (!string.IsNullOrWhiteSpace(package.FootprintName))
        {
            return package.FootprintName.Trim();
        }

        string? pinout = withPinout ? Pinout(package) : null;
        if (string.IsNullOrWhiteSpace(package.Name))
        {
            return family.DefaultPackageName(package) is string generic ? Fill("{name} {pinout}", new Dictionary<string, string?> { ["name"] = generic, ["pinout"] = pinout }) : null;
        }

        return Fill(naming.FootprintTemplate, new Dictionary<string, string?>
        {
            ["mfr"] = Manufacturer(definition.Part.Manufacturer, naming),
            ["name"] = package.Name,
            ["code"] = NameCode(package, naming),
            ["partNumber"] = definition.Part.PartNumber,
            ["pinout"] = pinout,
        });
    }

    /// <summary>
    /// The package code as names write it: in its short form when the profile shortens codes and the
    /// definition doesn't keep it verbatim (request 20261211-0515). Null without a code.
    /// </summary>
    public static string? Code(PackageDefinition package, NamingStyle naming)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(naming);
        if (string.IsNullOrWhiteSpace(package.Code))
        {
            return null;
        }

        string code = package.Code.Trim();
        return naming.ShortenCodes && package.CodeVerbatim != true ? ShortCode(code) : code;
    }

    /// <summary>
    /// The code as a name joins it to the package name: left out when the name already says it, as
    /// the same text or at its end after a separator (Toshiba "WCSP4F" coded WCSP4F; request
    /// 20261211-0640), so the name doesn't read "TOSHIBA WCSP4F WCSP4F".
    /// </summary>
    private static string? NameCode(PackageDefinition package, NamingStyle naming)
    {
        string? code = Code(package, naming);
        string? name = package.Name?.Trim();
        if (code is null || string.IsNullOrEmpty(name))
        {
            return code;
        }

        foreach (string written in new[] { code, package.Code!.Trim() })
        {
            if (name.Equals(written, StringComparison.OrdinalIgnoreCase)
                || (name.Length > written.Length && name.EndsWith(written, StringComparison.OrdinalIgnoreCase)
                    && name[name.Length - written.Length - 1] is ' ' or '-' or '_' or '.'))
            {
                return null;
            }
        }

        return code;
    }

    /// <summary>The fewest digits a number in a drawing code has for its leading zeros to be dropped.</summary>
    public const int MinShortenedDigits = 4;

    /// <summary>
    /// A drawing code's short form: each number of four or more digits that follows a separator
    /// (-, _, . or a space) and runs to the next separator or the end loses its leading zeros,
    /// keeping one 0 for an all-zero number: POD-00000098 is POD-98, PO-00009 is PO-9. The code's first part and numbers inside
    /// letters keep their zeros (STM 0015988, TI DRC0010K), as they may be part of the code itself,
    /// and so do shorter numbers: JEDEC outlines are always written with three digits (MS-001, MO-220).
    /// </summary>
    public static string ShortCode(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        static bool Separator(char c) => c is '-' or '_' or '.' or ' ';
        var sb = new StringBuilder(code.Length);
        int i = 0;
        while (i < code.Length)
        {
            int end = i;
            while (end < code.Length && !Separator(code[end]))
            {
                end++;
            }

            string part = code[i..end];
            if (i > 0 && part.Length >= MinShortenedDigits && part.All(char.IsAsciiDigit))
            {
                part = part.TrimStart('0');
                part = part.Length == 0 ? "0" : part;
            }

            sb.Append(part);
            if (end < code.Length)
            {
                sb.Append(code[end]);
            }

            i = end + 1;
        }

        return sb.ToString();
    }

    /// <summary>
    /// The pinout as names write it: each pad's designator in lead position order ("GSD" for
    /// 1 = G, 2 = S, 3 = D), so footprints of one package with different pinouts are told apart.
    /// Null when the package names no pinout.
    /// </summary>
    public static string? Pinout(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (package.Pinout is not { Count: > 0 } pinout)
        {
            return null;
        }

        return string.Concat(pinout.OrderBy(p => p.Key, PositionOrder.Instance).Select(p => p.Value.Trim()));
    }

    /// <summary>Pad positions in order: numbers by value ("2" before "10"), then any others ("A1", "EP").</summary>
    private sealed class PositionOrder : IComparer<string>
    {
        public static readonly PositionOrder Instance = new();

        public int Compare(string? x, string? y)
        {
            bool xn = int.TryParse(x, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int xi);
            bool yn = int.TryParse(y, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int yi);
            return xn && yn ? xi.CompareTo(yi) : xn != yn ? (xn ? -1 : 1) : string.CompareOrdinal(x, y);
        }
    }


    /// <summary>The symbol name: the explicit name, else the template; null if neither gives one.</summary>
    public static string? Symbol(ComponentDefinition definition, NamingStyle naming)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(naming);
        if (!string.IsNullOrWhiteSpace(definition.Symbol?.Name))
        {
            return definition.Symbol.Name.Trim();
        }

        string name = Fill(naming.SymbolTemplate, new Dictionary<string, string?>
        {
            ["mfr"] = Manufacturer(definition.Part.Manufacturer, naming),
            ["partNumber"] = definition.Part.PartNumber,
            ["name"] = definition.Package?.Name,
            ["code"] = definition.Package is { } p ? NameCode(p, naming) : null,
        });
        return name.Length == 0 ? null : name;
    }

    /// <summary>
    /// A file name from a template: {category} and {CATEGORY} (upper-cased) and the given values.
    /// A missing category drops its " - " segment. Characters that are not safe in file names on
    /// every platform are replaced.
    /// </summary>
    public static string File(string template, string? category, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        string t = template;
        if (string.IsNullOrWhiteSpace(category))
        {
            t = t.Replace(" - {CATEGORY}", "", StringComparison.Ordinal).Replace(" - {category}", "", StringComparison.Ordinal)
                 .Replace("{CATEGORY} - ", "", StringComparison.Ordinal).Replace("{category} - ", "", StringComparison.Ordinal);
        }

        var all = new Dictionary<string, string?>(values, StringComparer.Ordinal)
        {
            ["category"] = category?.Trim(),
            ["CATEGORY"] = category?.Trim().ToUpperInvariant(),
        };
        return SafeFileName(Fill(t, all));
    }

    /// <summary>Replaces characters not allowed in file names on Windows, Linux or macOS, and trims dots and spaces.</summary>
    public static string SafeFileName(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        var sb = new StringBuilder(name.Length);
        foreach (char c in name)
        {
            sb.Append(c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' || char.IsControl(c) ? '_' : c);
        }

        string s = sb.ToString().Trim().TrimEnd('.');
        return s.Length == 0 ? "_" : s;
    }

    /// <summary>Fills {token}s, dropping empty tokens and collapsing the spaces around them.</summary>
    public static string Fill(string template, IReadOnlyDictionary<string, string?> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(values);
        var sb = new StringBuilder();
        int i = 0;
        while (i < template.Length)
        {
            int open = template.IndexOf('{', i);
            if (open < 0)
            {
                sb.Append(template, i, template.Length - i);
                break;
            }

            int close = template.IndexOf('}', open);
            if (close < 0)
            {
                sb.Append(template, i, template.Length - i);
                break;
            }

            sb.Append(template, i, open - i);
            string key = template[(open + 1)..close];
            sb.Append(values.TryGetValue(key, out string? v) ? v?.Trim() : "");
            i = close + 1;
        }

        return string.Join(' ', sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
