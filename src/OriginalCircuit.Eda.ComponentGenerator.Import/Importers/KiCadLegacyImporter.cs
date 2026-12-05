using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// KiCad 5 symbol library (.lib): DEF … ENDDEF blocks whose X lines are pins (name, number,
/// position, length, orientation, text sizes, unit, convert, electrical type). A name starting
/// with ~ is overbarred; a name of ~ is empty.
/// </summary>
internal sealed class KiCadLegacyImporter : PinImporter
{
    public override string Id => "kicad5";

    public override string Name => "KiCad 5 symbol library (.lib)";

    public override string Files => "A KiCad 5 .lib symbol library.";

    public override bool CanRead(ImportFile file) =>
        file.Extension == ".lib" && Head(file, 256).StartsWith("EESchema-LIBRARY", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var parts = new List<ImportedPart>();
        string? name = null;
        string? footprint = null;
        List<ImportedPin> pins = [];
        foreach (string raw in TextFormats.Lines(Text(file)))
        {
            string line = raw.Trim();
            if (line.Length == 0 || line[0] == '#')
            {
                continue;
            }

            string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            switch (f[0])
            {
                case "DEF" when f.Length > 1:
                    name = f[1].TrimStart('~');
                    footprint = null;
                    pins = [];
                    break;
                case "F2" when name is not null && f.Length > 1:
                    footprint = f[1].Trim('"');
                    break;
                case "X" when name is not null && f.Length > 2:
                    string pinName = f[1];
                    bool barred = pinName.Length > 1 && pinName[0] == '~';
                    pinName = pinName == "~" ? "" : pinName.Replace("~", "", StringComparison.Ordinal);
                    string type = f.Length > 11 ? f[11] : "";
                    pins.Add(new ImportedPin(f[2], pinName)
                    {
                        ActiveLow = barred,
                        Electrical = type switch
                        {
                            "I" => PinElectrical.Input,
                            "O" => PinElectrical.Output,
                            "B" => PinElectrical.Bidirectional,
                            "T" => PinElectrical.HiZ,
                            "P" => PinElectrical.Passive,
                            "W" or "w" => PinElectrical.Power,
                            "C" => PinElectrical.OpenCollector,
                            "E" => PinElectrical.OpenEmitter,
                            _ => null,
                        },
                        Role = type == "N" ? "nc" : null,
                    });
                    break;
                case "ENDDEF" when name is not null:
                    parts.Add(new ImportedPart(name, pins)
                    {
                        Package = footprint is { Length: > 0 } fp ? fp[(fp.IndexOf(':', StringComparison.Ordinal) + 1)..] : null,
                    });
                    name = null;
                    break;
            }
        }

        return parts;
    }
}
