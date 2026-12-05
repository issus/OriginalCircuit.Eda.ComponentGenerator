using System.Text.RegularExpressions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// AMD (Xilinx) package pinout file (the ASCII pinout, xc7a35tcsg324pkg.txt or .csv, from AMD's
/// package files): comment lines naming the device, then a "Pin, Pin Name, …" table and a
/// "Total Number of Pins" line.
/// </summary>
internal sealed partial class XilinxPinoutImporter : PinImporter
{
    public override string Id => "xilinx";

    public override string Name => "AMD Xilinx package pinout";

    public override string Files => "The ASCII package pinout (.txt or .csv) from AMD's package file downloads (xc7a35tcsg324pkg.txt).";

    public override bool CanRead(ImportFile file) =>
        file.Extension is ".csv" or ".txt" && TextFormats.Lines(Head(file, 16384)).Any(l => HeaderLine().IsMatch(l.Trim().Trim('"')));

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        string? device = null;
        var pins = new List<ImportedPin>();
        char? separator = null;
        int pinColumn = -1, nameColumn = -1;
        foreach (string raw in TextFormats.Lines(Text(file)))
        {
            string line = raw.Trim().Trim('"');
            if (line.Length == 0)
            {
                continue;
            }

            if (separator is null)
            {
                if (device is null && DeviceLine().Match(line) is { Success: true } m)
                {
                    device = m.Groups["device"].Value;
                }

                if (!HeaderLine().IsMatch(line))
                {
                    continue;
                }

                // The header: comma, tab, or columns separated by runs of spaces ("Pin  Pin Name  …").
                separator = line.Contains(',', StringComparison.Ordinal) ? ',' : line.Contains('\t', StringComparison.Ordinal) ? '\t' : ' ';
                string[] headers = separator == ' ' ? Regex.Split(line, @"\s{2,}") : TextFormats.Split(line, separator.Value);
                pinColumn = Array.FindIndex(headers, h => h.Trim().Equals("Pin", StringComparison.OrdinalIgnoreCase));
                nameColumn = Array.FindIndex(headers, h => h.Trim().Equals("Pin Name", StringComparison.OrdinalIgnoreCase));
                continue;
            }

            if (line.StartsWith("Total", StringComparison.OrdinalIgnoreCase) || line.StartsWith('#'))
            {
                continue;
            }

            string[] fields = TextFormats.Split(line, separator.Value);
            if (pinColumn < 0 || nameColumn < 0 || fields.Length <= Math.Max(pinColumn, nameColumn))
            {
                continue;
            }

            pins.Add(new ImportedPin(fields[pinColumn], fields[nameColumn]));
        }

        device ??= file.Stem.Replace("pkg", "", StringComparison.OrdinalIgnoreCase);
        return [new ImportedPart(device, pins) { Manufacturer = "AMD" }];
    }

    [GeneratedRegex(@"^Pin\s*[,\t]?\s*Pin Name", RegexOptions.IgnoreCase)]
    private static partial Regex HeaderLine();

    [GeneratedRegex(@"^#?\s*Device\S*\s*:?\s*(?<device>[\w-]+)", RegexOptions.IgnoreCase)]
    private static partial Regex DeviceLine();
}
