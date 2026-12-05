namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// NXP MCUXpresso Config Tools pin data (signal_configuration.xml in the processor's data folder):
/// part_information/part_number and pins/pin elements with name and coords.
/// </summary>
internal sealed class McuXpressoImporter : PinImporter
{
    public override string Id => "mcuxpresso";

    public override string Name => "NXP MCUXpresso signal_configuration.xml";

    public override string Files => "signal_configuration.xml from the MCUXpresso Config Tools processor data (…/processors/<part>/ksdk2_0/<package>/).";

    public override bool CanRead(ImportFile file)
    {
        string head = Head(file);
        return head.Contains("signal_configuration", StringComparison.Ordinal)
            && head.Contains("swtools.freescale.net/Pins", StringComparison.Ordinal);
    }

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var doc = Xml(file);
        var part = All(doc, "part_number").FirstOrDefault();
        string partNumber = Attr(part, "id") ?? file.Stem;
        string? package = part?.Elements().FirstOrDefault()?.Value.Trim();
        var pins = All(doc, "pins")
            .SelectMany(p => Kids(p, "pin"))
            .Select(p => new ImportedPin(Attr(p, "coords") ?? "", Attr(p, "name") ?? ""))
            .ToList();
        return [new ImportedPart(partNumber, pins) { Manufacturer = "NXP Semiconductors", Package = package }];
    }
}
