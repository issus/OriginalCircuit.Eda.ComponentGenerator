namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Microchip (Atmel) device file (.atdf, in a device family pack's atdf folder): one part per
/// variant, its pins from the variant's pinout, alternate functions from the module signals.
/// </summary>
internal sealed class AtdfImporter : PinImporter
{
    public override string Id => "atdf";

    public override string Name => "Microchip ATDF device file";

    public override string Files => "The .atdf file from the device's Microchip device family pack (Microchip.ATtiny_DFP/…/atdf/ATtiny1616.atdf).";

    public override bool CanRead(ImportFile file) => Head(file, 8192).Contains("avr-tools-device-file", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var doc = Xml(file);

        // Functions per pad: each module instance's signals, except the PORT modules, which only
        // repeat the pad's own name. Named instance_group+index ("USART0_TXD", "TCA0_WO0").
        var functions = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var signal in All(doc, "signal"))
        {
            string? pad = Attr(signal, "pad");
            string? instance = Attr(signal.Parent?.Parent, "name");
            if (pad is null || instance is null || instance.StartsWith("PORT", StringComparison.Ordinal))
            {
                continue;
            }

            string group = (Attr(signal, "group") ?? Attr(signal, "function") ?? "").Replace(instance, "", StringComparison.Ordinal);
            string name = $"{instance}_{group}{Attr(signal, "index")}".Replace("__", "_", StringComparison.Ordinal).TrimEnd('_');
            if (!functions.TryGetValue(pad, out var list))
            {
                functions[pad] = list = [];
            }

            list.Add(name);
        }

        var pinouts = All(doc, "pinout").Where(p => Attr(p, "name") is not null).GroupBy(p => Attr(p, "name")!).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var parts = new List<ImportedPart>();
        foreach (var variant in All(doc, "variant"))
        {
            string? key = Attr(variant, "pinout");
            if (key is null || !pinouts.TryGetValue(key, out var pinout))
            {
                continue;
            }

            var pins = Kids(pinout, "pin")
                .Select(p =>
                {
                    string pad = Attr(p, "pad") ?? "";
                    return new ImportedPin(Attr(p, "position") ?? "", pad) { AlternateFunctions = functions.GetValueOrDefault(pad) ?? [] };
                })
                .ToList();
            parts.Add(new ImportedPart(Attr(variant, "ordercode") ?? file.Stem, pins) { Manufacturer = "Microchip Technology", Package = Attr(variant, "package") });
        }

        return parts;
    }
}
