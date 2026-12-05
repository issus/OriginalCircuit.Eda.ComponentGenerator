namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Infineon (Cypress/Spansion) SPaCWiz MCU information XML: the PinAssignments function group,
/// one function per pin whose SelectedChoice values are the pin's signals. These files declare
/// shift-jis but are written in UTF-8; the declared encoding is ignored.
/// </summary>
internal sealed class SpacwizImporter : PinImporter
{
    public override string Id => "spacwiz";

    public override string Name => "Infineon SPaCWiz MCU XML";

    public override string Files => "The device XML from SPaCWiz's MCU-Info library.";

    public override bool CanRead(ImportFile file) => Head(file).Contains("MCU-Info</library>", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var device = Xml(file).Root!;
        string? Parameter(string name) => All(device, "parameter")
            .FirstOrDefault(p => Attr(p, "name") == name)
            ?.Descendants().FirstOrDefault(e => e.Name.LocalName == "value")?.Value.Trim();

        string? package = Parameter("packageType");
        string? count = Parameter("numberOfPins");
        var pins = new List<ImportedPin>();
        foreach (var group in All(device, "functionGroup").Where(g => Attr(g, "name") == "PinAssignments"))
        {
            foreach (var function in Kids(Kid(group, "functions"), "function"))
            {
                var signals = Kids(Kid(function, "choices"), "choice")
                    .Where(c => Attr(c, "name") == "SelectedChoice")
                    .SelectMany(c => Kids(Kid(c, "values"), "value"))
                    .Select(v => v.Value.Trim())
                    .Where(v => v.Length > 0 && v != "false")
                    .ToList();
                if (signals.Count == 0)
                {
                    continue;
                }

                pins.Add(new ImportedPin(Attr(function, "name") ?? "", signals[0]) { AlternateFunctions = signals.Skip(1).ToList() });
            }
        }

        string partNumber = Kid(device, "displayName")?.Value.Trim() is { Length: > 0 } n ? n : file.Stem;
        return [new ImportedPart(partNumber, pins) { Manufacturer = "Infineon Technologies", Package = package is null ? null : count is null ? package : $"{package}-{count}" }];
    }
}
