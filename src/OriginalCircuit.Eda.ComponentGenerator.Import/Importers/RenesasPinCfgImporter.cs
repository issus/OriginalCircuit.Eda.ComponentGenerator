namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Renesas pin configuration XML (the e² studio / FSP pack's pin mappings, TASKING schema): the
/// device's package pinLayout, alternate functions from the alt elements naming each pin.
/// </summary>
internal sealed class RenesasPinCfgImporter : PinImporter
{
    public override string Id => "renesas";

    public override string Name => "Renesas pin mappings XML";

    public override string Files => "The device's pin mapping XML from the Renesas FSP/SSP pack (TASKING pinmappings schema).";

    public override bool CanRead(ImportFile file) => Head(file).Contains("http://www.tasking.com/schema/pinmappings/", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var doc = Xml(file);
        var device = All(doc, "device").FirstOrDefault();
        var package = Kid(device, "package");

        // alt elements, by the pin they belong to: id "SCI0.TXD0.P101" → "SCI0_TXD0".
        var alternates = All(doc, "alt")
            .Where(a => Attr(a, "name") is not null && Attr(a, "id") is not null)
            .GroupBy(a => Attr(a, "name")!.ToUpperInvariant(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(a => Attr(a, "id")!.ToUpperInvariant()).ToList(), StringComparer.Ordinal);

        var pins = new List<ImportedPin>();
        foreach (var pin in Kids(Kid(package, "pinLayout"), "pin"))
        {
            string name = (Attr(pin, "ref") ?? "").ToUpperInvariant();
            var functions = (alternates.GetValueOrDefault(name) ?? [])
                .Where(id => !id.StartsWith(name, StringComparison.Ordinal) && !id.EndsWith($"{name}.{name}", StringComparison.Ordinal))
                .Select(id => id.Replace('.', '_').Replace($"_{name}", "", StringComparison.Ordinal))
                .ToList();
            pins.Add(new ImportedPin(Attr(pin, "name") ?? "", name) { AlternateFunctions = functions });
        }

        return [new ImportedPart(Attr(device, "name") ?? file.Stem, pins) { Manufacturer = "Renesas Electronics", Package = Attr(package, "name") }];
    }
}
