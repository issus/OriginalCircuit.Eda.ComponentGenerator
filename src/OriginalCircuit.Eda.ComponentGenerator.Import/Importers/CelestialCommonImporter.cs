using System.Text.Json;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// CelestialPinArranger's common pin format (.cljson): a Name and Pins with Designator, Name and
/// AlternativeFunctions.
/// </summary>
internal sealed class CelestialCommonImporter : PinImporter
{
    public override string Id => "cljson";

    public override string Name => "Celestial common pin JSON (.cljson)";

    public override string Files => "A .cljson file written by CelestialPinArranger.";

    public override bool CanRead(ImportFile file) => file.Extension == ".cljson";

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        using var json = JsonDocument.Parse(Text(file));
        JsonElement root = json.RootElement;
        var pins = new List<ImportedPin>();
        if (root.TryGetProperty("Pins", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement pin in list.EnumerateArray())
            {
                string number = pin.TryGetProperty("Designator", out JsonElement d) && d.ValueKind == JsonValueKind.String ? d.GetString()! : "";
                string name = pin.TryGetProperty("Name", out JsonElement n) && n.ValueKind == JsonValueKind.String ? n.GetString()! : "";
                var functions = pin.TryGetProperty("AlternativeFunctions", out JsonElement f) && f.ValueKind == JsonValueKind.Array
                    ? f.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!).ToList()
                    : [];
                pins.Add(new ImportedPin(number, name) { AlternateFunctions = functions });
            }
        }

        string partNumber = root.TryGetProperty("Name", out JsonElement name2) && name2.ValueKind == JsonValueKind.String ? name2.GetString()! : file.Stem;
        return [new ImportedPart(partNumber, pins)];
    }
}
