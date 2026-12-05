namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// STM32CubeMX MCU description (db/mcu/STM32xxx.xml in a CubeMX installation): Mcu/Pin elements
/// with Name, Position and Signal children.
/// </summary>
internal sealed class CubeMxImporter : PinImporter
{
    private const string Namespace = "http://mcd.rou.st.com/modules.php?name=mcu";

    public override string Id => "cubemx";

    public override string Name => "STM32CubeMX MCU XML";

    public override string Files => "The MCU file from STM32CubeMX's db/mcu folder (STM32G071R(6-8-B)Tx.xml).";

    public override bool CanRead(ImportFile file) => Head(file).Contains(Namespace, StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var mcu = Xml(file).Root!;
        var pins = new List<ImportedPin>();
        foreach (var pin in Kids(mcu, "Pin"))
        {
            string name = Attr(pin, "Name") ?? "";
            string number = Attr(pin, "Position") ?? "";
            var functions = Kids(pin, "Signal")
                .Select(s => Attr(s, "Name") ?? "")
                .Where(s => s.Length > 0 && s != "GPIO")
                .ToList();
            pins.Add(new ImportedPin(number, name) { AlternateFunctions = functions });
        }

        // RefName holds CubeMX's family pattern ("STM32G071R(6-8-B)Tx"): the part number to refine.
        return [new ImportedPart(Attr(mcu, "RefName") ?? file.Stem, pins) { Manufacturer = "STMicroelectronics", Package = Attr(mcu, "Package") }];
    }
}
