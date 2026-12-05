using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// A pin table as CSV, TSV or semicolon-separated text, with a header row. Two layouts:
/// <list type="bullet">
/// <item>a number column (Number, Pin, Ball, Pad, Designator) and a Name column, with optional
/// Role, Type/Electrical, Description and Alternate (functions) columns: one part;</item>
/// <item>a Name column and one column per package, each cell that package's pin number for the
/// name (a datasheet's pin table across packages): one part per package.</item>
/// </list>
/// </summary>
internal sealed class DelimitedTextImporter : PinImporter
{
    private enum Column { Other, Number, Name, Role, Electrical, Description, Alternates, Ignored }

    public override string Id => "csv";

    public override string Name => "Pin table (CSV, TSV)";

    public override string Files => "A .csv, .tsv or .txt pin table with a header row: Number and Name columns (and Role, Type, Description, Alternate), or Name and one column per package.";

    public override bool CanRead(ImportFile file) => file.Extension is ".csv" or ".tsv" or ".txt";

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var lines = TextFormats.Lines(Text(file)).Where(l => l.Trim().Length > 0 && !l.TrimStart().StartsWith('#')).ToList();
        if (lines.Count == 0)
        {
            return [];
        }

        char separator = file.Extension == ".tsv" ? '\t' : TextFormats.Separator(lines[0]);
        string[] headers = TextFormats.Split(lines[0], separator);
        Column[] kinds = [.. headers.Select(Kind)];
        int name = Array.IndexOf(kinds, Column.Name);
        int number = Array.IndexOf(kinds, Column.Number);
        if (name < 0)
        {
            throw new FormatException($"The header row has no Name column (it has: {string.Join(", ", headers)}).");
        }

        string? Cell(string[] row, int index) => index >= 0 && index < row.Length && row[index].Length > 0 ? row[index] : null;
        int role = Array.IndexOf(kinds, Column.Role);
        int electrical = Array.IndexOf(kinds, Column.Electrical);
        int description = Array.IndexOf(kinds, Column.Description);
        int alternates = Array.IndexOf(kinds, Column.Alternates);
        var rows = lines.Skip(1).Select(l => TextFormats.Split(l, separator)).ToList();

        ImportedPin Pin(string pinNumber, string[] row) => new(pinNumber, Cell(row, name) ?? "")
        {
            Role = Cell(row, role)?.ToLowerInvariant(),
            Electrical = TextFormats.Electrical(Cell(row, electrical)),
            Description = Cell(row, description),
            AlternateFunctions = Cell(row, alternates)?.Split(['/', ';', ',', '|'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries) ?? [],
        };

        if (number >= 0)
        {
            return [new ImportedPart(file.Stem, [.. rows.Where(r => Cell(r, number) is not null).Select(r => Pin(Cell(r, number)!, r))])];
        }

        // One part per package column; a cell may list several pads for the name ("4, 9").
        var parts = new List<ImportedPart>();
        for (int column = 0; column < headers.Length; column++)
        {
            if (kinds[column] != Column.Other || headers[column].Length == 0)
            {
                continue;
            }

            var pins = new List<ImportedPin>();
            foreach (string[] row in rows)
            {
                foreach (string pad in (Cell(row, column) ?? "").Split([',', ' ', '/'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
                {
                    if (pad is not "-" and not "—" and not "–")
                    {
                        pins.Add(Pin(pad, row));
                    }
                }
            }

            parts.Add(new ImportedPart($"{file.Stem} {headers[column]}", pins) { Package = headers[column] });
        }

        if (parts.Count == 0)
        {
            throw new FormatException("The header row has a Name column but no Number column and no package columns.");
        }

        return parts;
    }

    private static Column Kind(string header)
    {
        string h = header.Trim().ToUpperInvariant().Replace("_", " ", StringComparison.Ordinal).Replace(".", "", StringComparison.Ordinal);
        return h switch
        {
            "NUMBER" or "PIN" or "PIN NUMBER" or "PIN NO" or "PIN #" or "NO" or "#" or "BALL" or "PAD" or "DESIGNATOR" or "TERMINAL" => Column.Number,
            "NAME" or "PIN NAME" or "SIGNAL" or "SIGNAL NAME" or "NET" => Column.Name,
            "ROLE" => Column.Role,
            "TYPE" or "ELECTRICAL" or "ELECTRICAL TYPE" or "PIN TYPE" or "I/O" or "IO" or "DIRECTION" => Column.Electrical,
            "DESCRIPTION" or "DESC" or "FUNCTION" => Column.Description,
            "ALTERNATE" or "ALTERNATES" or "ALTERNATE FUNCTIONS" or "FUNCTIONS" or "ALT" => Column.Alternates,
            "POSITION" or "POS" or "SIDE" or "GROUP" => Column.Ignored,
            _ => Column.Other,
        };
    }
}
