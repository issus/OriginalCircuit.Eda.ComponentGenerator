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

        return naming.Manufacturers.TryGetValue(manufacturer.Trim(), out string? shortName) ? shortName : manufacturer.Trim().ToUpperInvariant();
    }

    /// <summary>
    /// Whether names would spell out a long manufacturer name: one of several words with no
    /// short form in the profile ("Toshiba Semiconductor and Storage"). A one-word name is its
    /// own short form.
    /// </summary>
    public static bool LacksShortForm(string? manufacturer, NamingStyle naming)
    {
        ArgumentNullException.ThrowIfNull(naming);
        return !string.IsNullOrWhiteSpace(manufacturer) && !naming.Manufacturers.ContainsKey(manufacturer.Trim())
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
            ["code"] = package.Code,
            ["partNumber"] = definition.Part.PartNumber,
            ["pinout"] = pinout,
        });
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
            ["code"] = definition.Package?.Code,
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
