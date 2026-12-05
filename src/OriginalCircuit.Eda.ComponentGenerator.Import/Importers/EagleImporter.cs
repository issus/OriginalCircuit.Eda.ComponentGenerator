using System.Text.RegularExpressions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Autodesk Eagle library (.lbr, XML): one part per device set and device, its pins from the
/// device's connects (a gate pin may connect several pads: each becomes a pin). Eagle writes
/// repeated pin names as NAME@n; the suffix is dropped.
/// </summary>
internal sealed partial class EagleImporter : PinImporter
{
    public override string Id => "eagle";

    public override string Name => "Eagle library (.lbr)";

    public override string Files => "An Eagle .lbr library (Eagle 6 or later, XML).";

    public override bool CanRead(ImportFile file) => file.Extension == ".lbr" || (file.Extension == ".xml" && Head(file).Contains("<eagle", StringComparison.Ordinal));

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        var doc = Xml(file);
        var parts = new List<ImportedPart>();
        foreach (var set in All(doc, "deviceset"))
        {
            string setName = Attr(set, "name") ?? file.Stem;
            foreach (var device in Kids(Kid(set, "devices"), "device"))
            {
                // Eagle substitutes the device (variant) name for a * in the set name, or appends it.
                string variant = Attr(device, "name") ?? "";
                string name = setName.Contains('*', StringComparison.Ordinal) ? setName.Replace("*", variant, StringComparison.Ordinal) : setName + variant;
                var pins = new List<ImportedPin>();
                foreach (var connect in Kids(Kid(device, "connects"), "connect"))
                {
                    string pin = Suffix().Replace(Attr(connect, "pin") ?? "", "");
                    foreach (string pad in (Attr(connect, "pad") ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    {
                        pins.Add(new ImportedPin(pad, pin));
                    }
                }

                parts.Add(new ImportedPart(name, pins) { Package = Attr(device, "package") });
            }
        }

        return parts;
    }

    [GeneratedRegex(@"@\d+$")]
    private static partial Regex Suffix();
}
