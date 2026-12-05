using System.Text;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>Small readers shared by the importers: delimited lines, electrical types, overbars.</summary>
internal static class TextFormats
{
    /// <summary>The lines of a text, without line ends.</summary>
    public static IEnumerable<string> Lines(string text)
    {
        using var reader = new StringReader(text);
        while (reader.ReadLine() is string line)
        {
            yield return line;
        }
    }

    /// <summary>
    /// Splits a delimited line: fields may be quoted with double quotes, a doubled quote inside a
    /// quoted field being a literal one. A space separator splits on runs of white space.
    /// </summary>
    public static string[] Split(string line, char separator)
    {
        if (separator == ' ')
        {
            return line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        }

        var fields = new List<string>();
        var field = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < line.Length; i++)
        {
            char c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"')
                {
                    field.Append('"');
                    i++;
                }
                else if (c == '"')
                {
                    quoted = false;
                }
                else
                {
                    field.Append(c);
                }
            }
            else if (c == '"' && field.ToString().Trim().Length == 0)
            {
                field.Clear();
                quoted = true;
            }
            else if (c == separator)
            {
                fields.Add(field.ToString().Trim());
                field.Clear();
            }
            else
            {
                field.Append(c);
            }
        }

        fields.Add(field.ToString().Trim());
        return [.. fields];
    }

    /// <summary>The separator a header line uses: tab, then semicolon, then comma, else white space.</summary>
    public static char Separator(string header) =>
        header.Contains('\t', StringComparison.Ordinal) ? '\t'
        : header.Contains(';', StringComparison.Ordinal) ? ';'
        : header.Contains(',', StringComparison.Ordinal) ? ','
        : ' ';

    /// <summary>An electrical type from the words pin tables use ("I", "IN", "I/O", "OD", "PWR"), or null.</summary>
    public static PinElectrical? Electrical(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        string t = new([.. text.Trim().ToUpperInvariant().Where(char.IsLetterOrDigit)]);
        return t switch
        {
            "I" or "IN" or "INPUT" or "DI" or "AI" => PinElectrical.Input,
            "O" or "OUT" or "OUTPUT" or "DO" or "AO" => PinElectrical.Output,
            "IO" or "BIDIR" or "BIDIRECTIONAL" or "INPUTOUTPUT" or "INOUT" or "B" => PinElectrical.Bidirectional,
            "OD" or "OC" or "OPENDRAIN" or "OPENCOLLECTOR" => PinElectrical.OpenCollector,
            "OE" or "OPENSOURCE" or "OPENEMITTER" => PinElectrical.OpenEmitter,
            "Z" or "HIZ" or "TRISTATE" or "3STATE" => PinElectrical.HiZ,
            "P" or "PWR" or "POWER" or "SUPPLY" or "GND" or "GROUND" => PinElectrical.Power,
            "PASSIVE" or "A" or "ANALOG" => PinElectrical.Passive,
            _ => null,
        };
    }

    /// <summary>The JSON name of an electrical type.</summary>
    public static string Json(PinElectrical electrical) => electrical switch
    {
        PinElectrical.Input => "input",
        PinElectrical.Output => "output",
        PinElectrical.Bidirectional => "bidirectional",
        PinElectrical.OpenCollector => "open-collector",
        PinElectrical.OpenEmitter => "open-emitter",
        PinElectrical.HiZ => "hi-z",
        PinElectrical.Power => "power",
        _ => "passive",
    };

    /// <summary>
    /// An Altium pin name with its overbar markers (a backslash after each barred character):
    /// the plain name, and whether it is barred throughout.
    /// </summary>
    public static (string Name, bool ActiveLow) AltiumOverbar(string name)
    {
        if (!name.Contains('\\', StringComparison.Ordinal))
        {
            return (name, false);
        }

        var plain = new StringBuilder();
        int barred = 0;
        for (int i = 0; i < name.Length; i++)
        {
            if (name[i] == '\\')
            {
                continue;
            }

            plain.Append(name[i]);
            if (i + 1 < name.Length && name[i + 1] == '\\')
            {
                barred++;
            }
        }

        return (plain.ToString(), barred > 0 && barred >= plain.Length - 1);
    }
}
