using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// KiCad 6+ symbol library (.kicad_sym, S-expressions): one part per top-level symbol, its pins
/// from every unit's pin lists (a symbol that extends another takes the base's pins). Names
/// written ~{…} are overbarred; a name of ~ is empty.
/// </summary>
internal sealed class KiCadSymbolImporter : PinImporter
{
    public override string Id => "kicad";

    public override string Name => "KiCad symbol library (.kicad_sym)";

    public override string Files => "A KiCad 6 or later .kicad_sym symbol library.";

    public override bool CanRead(ImportFile file) =>
        file.Extension == ".kicad_sym" || Head(file, 256).TrimStart().StartsWith("(kicad_symbol_lib", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        SExpression library = SExpression.Parse(Text(file));
        if (library.Head != "kicad_symbol_lib")
        {
            throw new FormatException("The file is not a KiCad symbol library (it does not start with kicad_symbol_lib).");
        }

        var symbols = library.Children("symbol").Where(s => s.AtomAt(1) is not null).ToList();
        var byName = symbols.GroupBy(s => s.AtomAt(1)!, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var parts = new List<ImportedPart>();
        foreach (SExpression symbol in symbols)
        {
            SExpression source = symbol;
            for (int depth = 0; depth < 8 && source.Child("extends")?.AtomAt(1) is string baseName && byName.TryGetValue(baseName, out SExpression? b); depth++)
            {
                source = b;
            }

            var pins = source.Children("symbol").SelectMany(unit => unit.Children("pin")).Select(Pin).ToList();
            string? footprint = Property(symbol, "Footprint") ?? Property(source, "Footprint");
            parts.Add(new ImportedPart(symbol.AtomAt(1)!, pins)
            {
                Manufacturer = Property(symbol, "Manufacturer"),
                Package = footprint is { Length: > 0 } f ? f[(f.IndexOf(':', StringComparison.Ordinal) + 1)..] : null,
            });
        }

        return parts;
    }

    private static string? Property(SExpression symbol, string name) =>
        symbol.Children("property").FirstOrDefault(p => p.AtomAt(1) == name)?.AtomAt(2) is { Length: > 0 } value ? value : null;

    private static ImportedPin Pin(SExpression pin)
    {
        // (pin <type> <shape> (at …) (length …) [hide] (name "…") (number "…") (alternate "…" type shape)…)
        string type = pin.AtomAt(1) ?? "";
        (string name, bool barred) = Overbar(pin.Child("name")?.AtomAt(1) ?? "");
        var functions = pin.Children("alternate").Select(a => Overbar(a.AtomAt(1) ?? "").Name).Where(a => a.Length > 0).ToList();
        return new ImportedPin(pin.Child("number")?.AtomAt(1) ?? "", name)
        {
            ActiveLow = barred,
            AlternateFunctions = functions,
            Electrical = Electrical(type),
            Role = type == "no_connect" ? "nc" : null,
        };
    }

    /// <summary>KiCad's electrical type names.</summary>
    internal static PinElectrical? Electrical(string type) => type switch
    {
        "input" => PinElectrical.Input,
        "output" => PinElectrical.Output,
        "bidirectional" => PinElectrical.Bidirectional,
        "tri_state" => PinElectrical.HiZ,
        "passive" => PinElectrical.Passive,
        "power_in" or "power_out" => PinElectrical.Power,
        "open_collector" => PinElectrical.OpenCollector,
        "open_emitter" => PinElectrical.OpenEmitter,
        _ => null,
    };

    /// <summary>A KiCad 6 name with ~{…} overbars: the plain name, and whether it is barred throughout.</summary>
    internal static (string Name, bool ActiveLow) Overbar(string name)
    {
        if (name == "~")
        {
            return ("", false);
        }

        if (!name.Contains("~{", StringComparison.Ordinal))
        {
            return (name, false);
        }

        bool whole = name.StartsWith("~{", StringComparison.Ordinal) && name.EndsWith('}') && name.IndexOf('}', StringComparison.Ordinal) == name.Length - 1;
        return (name.Replace("~{", "", StringComparison.Ordinal).Replace("}", "", StringComparison.Ordinal), whole);
    }
}
