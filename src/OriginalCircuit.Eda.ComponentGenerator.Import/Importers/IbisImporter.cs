using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// IBIS model (.ibs): each [Component] with its [Manufacturer], [Package] and [Pin] table
/// (pin, signal_name, model_name). The reserved model names POWER, GND and NC mark supplies,
/// grounds and unconnected pins. Lines are read with IBIS's | comments removed.
/// </summary>
internal sealed class IbisImporter : PinImporter
{
    public override string Id => "ibis";

    public override string Name => "IBIS model (.ibs)";

    public override string Files => "The part's IBIS model (.ibs) from the manufacturer.";

    public override bool CanRead(ImportFile file) =>
        file.Extension == ".ibs" || Head(file).Contains("[IBIS Ver]", StringComparison.OrdinalIgnoreCase);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var parts = new List<ImportedPart>();
        string? component = null, manufacturer = null;
        List<ImportedPin> pins = [];
        bool inPins = false;
        char comment = '|';

        void Flush()
        {
            if (component is not null)
            {
                parts.Add(new ImportedPart(component, pins) { Manufacturer = manufacturer });
            }
        }

        foreach (string raw in TextFormats.Lines(Text(file)))
        {
            int c = raw.IndexOf(comment, StringComparison.Ordinal);
            string line = (c >= 0 ? raw[..c] : raw).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            if (line[0] == '[')
            {
                int close = line.IndexOf(']', StringComparison.Ordinal);
                string keyword = close > 0 ? line[1..close].Trim().ToUpperInvariant().Replace('_', ' ') : "";
                string value = close > 0 ? line[(close + 1)..].Trim() : "";
                inPins = false;
                switch (keyword)
                {
                    case "COMMENT CHAR" when value.Length > 0:
                        comment = value[0];
                        break;
                    case "COMPONENT":
                        Flush();
                        component = value;
                        manufacturer = null;
                        pins = [];
                        break;
                    case "MANUFACTURER" when component is not null:
                        manufacturer = value;
                        break;
                    case "PIN" when component is not null:
                        inPins = true;
                        break;
                    case "END":
                        Flush();
                        component = null;
                        break;
                }

                continue;
            }

            if (!inPins)
            {
                continue;
            }

            string[] f = line.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (f.Length < 3)
            {
                continue;
            }

            string model = f[2].ToUpperInvariant();
            pins.Add(new ImportedPin(f[0], f[1])
            {
                Electrical = model is "POWER" or "GND" ? PinElectrical.Power : null,
                Role = model switch { "GND" => "ground", "NC" => "nc", _ => null },
            });
        }

        Flush();
        return parts;
    }
}
