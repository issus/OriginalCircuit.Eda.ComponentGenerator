using System.Text.Json;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// TI SysConfig device data (the device's JSON in SysConfig's deviceData folder): one part per
/// package, pins from packagePin (ball → device pin), alternate functions from the muxes.
/// The file names the device; SysConfig's JSON does not.
/// </summary>
internal sealed class SysConfigImporter : PinImporter
{
    public override string Id => "sysconfig";

    public override string Name => "TI SysConfig device data JSON";

    public override string Files => "The device JSON from SysConfig's deviceData folder (…/deviceData/MSPM0G350X/MSPM0G350X.json).";

    public override bool CanRead(ImportFile file)
    {
        if (file.Extension != ".json")
        {
            return false;
        }

        string text = Text(file);
        return text.Contains("\"devicePins\"", StringComparison.Ordinal) && text.Contains("\"packagePin\"", StringComparison.Ordinal);
    }

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        using var json = JsonDocument.Parse(Text(file));
        JsonElement root = json.RootElement;
        JsonElement peripheralPins = Property(root, "peripheralPins");

        var functions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (Property(root, "muxes") is { ValueKind: JsonValueKind.Array } muxes)
        {
            foreach (JsonElement mux in muxes.EnumerateArray())
            {
                if (String(mux, "devicePinID") is not string pinId || Property(mux, "muxSetting") is not { ValueKind: JsonValueKind.Array } settings)
                {
                    continue;
                }

                var list = functions.TryGetValue(pinId, out var existing) ? existing : functions[pinId] = [];
                foreach (JsonElement setting in settings.EnumerateArray())
                {
                    if (String(setting, "peripheralPinID") is string id && String(Property(peripheralPins, id), "name") is string name)
                    {
                        list.Add(name);
                    }
                }
            }
        }

        JsonElement devicePins = Property(root, "devicePins");
        var parts = new List<ImportedPart>();
        if (Property(root, "packages") is { ValueKind: JsonValueKind.Object } packages)
        {
            foreach (JsonProperty package in packages.EnumerateObject())
            {
                if (Property(package.Value, "packagePin") is not { ValueKind: JsonValueKind.Array } packagePins)
                {
                    continue;
                }

                var pins = new List<ImportedPin>();
                foreach (JsonElement pin in packagePins.EnumerateArray())
                {
                    string? pinId = String(pin, "devicePinID");
                    string? name = pinId is null ? null : String(Property(devicePins, pinId), "name");
                    if (pinId is null || name is null)
                    {
                        continue;
                    }

                    pins.Add(new ImportedPin(String(pin, "ball") ?? "", name) { AlternateFunctions = functions.GetValueOrDefault(pinId) ?? [] });
                }

                string? packageName = String(package.Value, "name")?.Replace('(', ' ').Replace(')', ' ').Trim();
                parts.Add(new ImportedPart(file.Stem, pins) { Manufacturer = "Texas Instruments", Package = packageName });
            }
        }

        return parts;
    }

    private static JsonElement Property(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out JsonElement value) ? value : default;

    private static string? String(JsonElement element, string name) =>
        Property(element, name) is { ValueKind: JsonValueKind.String } value ? value.GetString() : null;
}
