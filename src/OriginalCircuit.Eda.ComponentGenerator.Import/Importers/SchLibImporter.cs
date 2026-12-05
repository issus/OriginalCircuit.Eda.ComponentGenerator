using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Altium.Serialization.Readers;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using AltiumElectrical = OriginalCircuit.Altium.Models.Sch.PinElectricalType;

namespace OriginalCircuit.Eda.ComponentGenerator.Import.Importers;

/// <summary>
/// Altium schematic library (.SchLib), read with AltiumSharp: one part per component, its pins
/// with their electrical types, descriptions and functions. Names with Altium overbars (a
/// backslash after each barred character) are marked active low; slash-separated names are
/// split into a name and alternate functions.
/// </summary>
internal sealed class SchLibImporter : PinImporter
{
    public override string Id => "schlib";

    public override string Name => "Altium schematic library (.SchLib)";

    public override string Files => "An Altium .SchLib schematic library.";

    // A compound file (OLE) signature, with the extension.
    public override bool CanRead(ImportFile file) =>
        file.Extension == ".schlib" && file.Content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]);

    public override IReadOnlyList<ImportedPart> Read(ImportFile file, ImportContext context)
    {
        using var stream = new MemoryStream(file.Content, writable: false);
        SchLibrary library = new SchLibReader().Read(stream);
        var parts = new List<ImportedPart>();
        foreach (SchComponent component in library.Components.OfType<SchComponent>())
        {
            var pins = new List<ImportedPin>();
            foreach (SchPin pin in component.Pins.OfType<SchPin>().OrderBy(p => p.OwnerPartId))
            {
                (string name, bool barred) = TextFormats.AltiumOverbar(pin.Name ?? "");
                pins.Add(new ImportedPin(pin.Designator ?? "", name)
                {
                    ActiveLow = barred,
                    Electrical = pin.ElectricalType switch
                    {
                        AltiumElectrical.Input => PinElectrical.Input,
                        AltiumElectrical.Output => PinElectrical.Output,
                        AltiumElectrical.InputOutput => PinElectrical.Bidirectional,
                        AltiumElectrical.OpenCollector => PinElectrical.OpenCollector,
                        AltiumElectrical.OpenEmitter => PinElectrical.OpenEmitter,
                        AltiumElectrical.HiZ => PinElectrical.HiZ,
                        AltiumElectrical.Power => PinElectrical.Power,
                        _ => PinElectrical.Passive,
                    },
                    AlternateFunctions = [.. pin.Functions],
                    Description = string.IsNullOrWhiteSpace(pin.Description) ? null : pin.Description,
                });
            }

            string? Parameter(params string[] names) => component.Parameters
                .FirstOrDefault(p => names.Contains(p.Name, StringComparer.OrdinalIgnoreCase))?.Value is { Length: > 0 } v && v != "*" ? v : null;

            parts.Add(new ImportedPart(Parameter("Manufacturer Part Number", "Part Number", "MPN") ?? component.Name ?? file.Stem, pins)
            {
                Manufacturer = Parameter("Manufacturer", "Manufacturer 1"),
                Package = Parameter("Package", "Case/Package"),
            });
        }

        return parts;
    }
}
