using OriginalCircuit.BxlSharp;
using OriginalCircuit.BxlSharp.Parsing;
using OriginalCircuit.BxlSharp.Types;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Ultra Librarian BXL (.bxl, adaptive-Huffman encoded; or its decoded text, .xlr), read with
/// BxlSharp. Components give each pin's number, name and type; symbols are used when a file has
/// no components.
/// </summary>
internal sealed class BxlImporter : PinImporter
{
    /// <summary>The most characters a BXL file may decode to.</summary>
    public const int MaxDecodedCharacters = 32 * 1024 * 1024;

    public override string Id => "bxl";

    public override string Name => "Ultra Librarian BXL";

    public override string Files => "A .bxl file downloaded from Ultra Librarian (or a manufacturer's CAD model page).";

    public override bool CanRead(ImportFile file) => file.Extension is ".bxl" or ".xlr";

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        string text;
        if (file.Extension == ".xlr")
        {
            text = Text(file);
        }
        else
        {
            // The first four bytes give the decoded size (each byte's bits in reverse order, low
            // byte first, as BxlSharp reads them). Checked before decoding, which allocates it.
            if (file.Content.Length < 5)
            {
                throw new FormatException("The file is too short to be a BXL file.");
            }

            long size = 0;
            for (int k = 0; k < 4; k++)
            {
                for (int bit = 7; bit >= 0; bit--)
                {
                    if ((file.Content[k] & (1 << bit)) != 0)
                    {
                        size |= 1L << ((8 * k) + (7 - bit));
                    }
                }
            }

            if (size > MaxDecodedCharacters)
            {
                throw new FormatException($"The file says it decodes to {size:N0} characters, more than the {MaxDecodedCharacters:N0} allowed.");
            }

            text = AdaptiveHuffman.Decode(file.Content);
        }

        BxlDocument document = BxlDocument.ReadFromText(text, file.Name, out Logs logs);

        // BxlSharp keeps what it parsed before an error; report the errors (a few) beside it.
        foreach (string error in logs.Errors.Take(5))
        {
            context.Issues.Warning("file", $"BXL: {error}");
        }

        var parts = new List<ImportedPart>();
        foreach (Component component in document.Components)
        {
            var pins = component.Pins
                .Select(p => Pin(p.Descriptor, p.Name, p.PinType))
                .ToList();
            parts.Add(new ImportedPart(Attribute(component, "Manufacturer_Part_Number") ?? component.Name, pins)
            {
                Manufacturer = Attribute(component, "Manufacturer_Name"),
                Package = component.PatternName,
            });
        }

        if (parts.Count == 0)
        {
            foreach (Symbol symbol in document.Symbols)
            {
                var pins = symbol.Data.OfType<LibPin>()
                    .Select(p => Pin(p.Designator.Text, p.Name.Text, p.PinType))
                    .ToList();
                parts.Add(new ImportedPart(symbol.Name, pins));
            }
        }

        return parts;
    }

    private static string? Attribute(Component component, string name) =>
        component.GetAttribute(name)?.Text is { Length: > 0 } value ? value : null;

    private static ImportedPin Pin(string? number, string? name, PinType type) => new(number ?? "", name ?? "")
    {
        Electrical = type switch
        {
            PinType.Input => PinElectrical.Input,
            PinType.Output => PinElectrical.Output,
            PinType.BiDirectional => PinElectrical.Bidirectional,
            PinType.Tristate => PinElectrical.HiZ,
            PinType.OpenCollector => PinElectrical.OpenCollector,
            PinType.OpenEmitter => PinElectrical.OpenEmitter,
            PinType.Power or PinType.Ground => PinElectrical.Power,
            _ => null,
        },
        Role = type switch
        {
            PinType.Ground => "ground",
            PinType.NoConnect => "nc",
            _ => null,
        },
    };
}
