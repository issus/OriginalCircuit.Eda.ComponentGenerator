namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Silicon Labs Simplicity Studio 5 hardware configurator device (.device), with the PORTIO.portio
/// file from the same folder as a companion: the device's pinOut gives pin numbers and default
/// labels, PORTIO's module routes give each port pin's alternate functions.
/// </summary>
internal sealed class SimplicityStudioImporter : PinImporter
{
    public const string PortIo = "PORTIO.portio";

    public override string Id => "simplicity";

    public override string Name => "Silicon Labs Simplicity Studio .device";

    public override string Files => "The part's .device file and, beside it, PORTIO.portio (both from the Simplicity Studio hardware configurator's device folder).";

    public override IReadOnlyList<string> Companions => [PortIo];

    public override bool CanRead(ImportFile file) => Head(file).Contains("http://www.silabs.com/ss/hwconfig/device.ecore", StringComparison.Ordinal);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var device = Xml(file);

        // Functions by (port bank, pin index): module_route ("USART0_TX").
        var functions = new Dictionary<(string, string), List<string>>();
        if (context.Companion(PortIo) is ImportFile portio)
        {
            foreach (var module in All(Xml(portio), "module"))
            {
                string name = Attr(module, "name") ?? "";
                foreach (var route in Kids(Kid(module, "selector"), "route"))
                {
                    string routeName = Attr(route, "name") ?? "";
                    string full = name.EndsWith(routeName, StringComparison.Ordinal) && routeName.Length > 0
                        ? name[..^routeName.Length].Trim('.').Trim('_')
                        : name;
                    full = $"{full}_{routeName}";
                    foreach (var location in Kids(route, "location"))
                    {
                        var key = (Attr(location, "portBankIndex") ?? "", Attr(location, "pinIndex") ?? "");
                        if (!functions.TryGetValue(key, out var list))
                        {
                            functions[key] = list = [];
                        }

                        list.Add(full);
                    }
                }
            }
        }
        else
        {
            context.Issues.Warning("files", $"No {PortIo} given with the .device file: pins are imported without their alternate functions.");
        }

        var mcu = device.Root?.Elements().FirstOrDefault();
        var pinOut = All(device, "pinOut").FirstOrDefault();
        var pins = new List<ImportedPin>();
        int highest = 0;
        foreach (var pin in pinOut?.Elements() ?? [])
        {
            string number = Attr(pin, "number") ?? "";
            if (int.TryParse(number, out int n))
            {
                highest = Math.Max(highest, n);
            }

            var key = (Attr(pin, "portBankIndex") ?? "", Attr(pin, "pinIndex") ?? "");
            pins.Add(new ImportedPin(number, Attr(pin, "defaultLabel") ?? "")
            {
                AlternateFunctions = key.Item1.Length > 0 && key.Item2.Length > 0 ? functions.GetValueOrDefault(key) ?? [] : [],
            });
        }

        // The exposed pad, described but not listed: numbered after the last pin.
        if (highest > 0 && Attr(pinOut, "padDescription") is string pad && pad.Contains("GND", StringComparison.OrdinalIgnoreCase))
        {
            pins.Add(new ImportedPin((highest + 1).ToString(System.Globalization.CultureInfo.InvariantCulture), pad) { Role = "thermal" });
        }

        return [new ImportedPart(Attr(mcu, "label") ?? file.Stem, pins) { Manufacturer = "Silicon Labs", Package = Attr(pinOut, "description")?.Replace(",", "", StringComparison.Ordinal) }];
    }
}
