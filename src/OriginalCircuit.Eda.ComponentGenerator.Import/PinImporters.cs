using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Import.Importers;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>The importers, and turning what they read into definitions.</summary>
public static class PinImporters
{
    /// <summary>The most parts one file may yield.</summary>
    public const int MaxParts = 1024;

    // Content-sniffing importers first; extension-only ones (generic CSV last) after.
    private static readonly PinImporter[] s_all =
    [
        new CubeMxImporter(),
        new McuXpressoImporter(),
        new AtdfImporter(),
        new SpacwizImporter(),
        new RenesasPinCfgImporter(),
        new SimplicityStudioImporter(),
        new SysConfigImporter(),
        new CelestialCommonImporter(),
        new XilinxPinoutImporter(),
        new SchLibImporter(),
        new BxlImporter(),
        new EagleImporter(),
        new KiCadSymbolImporter(),
        new KiCadLegacyImporter(),
        new IbisImporter(),
        new DelimitedTextImporter(),
    ];

    /// <summary>Every importer, in detection order.</summary>
    public static IReadOnlyList<PinImporter> All => s_all;

    /// <summary>An importer by id, or null.</summary>
    public static PinImporter? Find(string? id) => s_all.FirstOrDefault(i => string.Equals(i.Id, id, StringComparison.OrdinalIgnoreCase));

    /// <summary>The importer for a file, or null when none recognises it.</summary>
    public static PinImporter? Detect(ImportFile file)
    {
        ArgumentNullException.ThrowIfNull(file);
        return s_all.FirstOrDefault(i => i.CanRead(file));
    }

    /// <summary>
    /// Reads a file with the named importer, or the one that recognises it. Companion files are
    /// the other files some formats need beside the main one (Simplicity Studio's PORTIO.portio).
    /// A malformed file is reported as an error, never thrown.
    /// </summary>
    public static ImportResult Import(ImportFile file, IReadOnlyList<ImportFile>? companions = null, string? importerId = null)
    {
        ArgumentNullException.ThrowIfNull(file);
        var issues = new IssueList();
        PinImporter? importer = importerId is { Length: > 0 } ? Find(importerId) : Detect(file);
        if (importer is null)
        {
            issues.Error("file", importerId is { Length: > 0 }
                ? $"No importer '{importerId}'. Importers: {string.Join(", ", s_all.Select(i => i.Id))}."
                : $"'{file.Name}' is not a file any importer recognises. Importers read: {string.Join("; ", s_all.Select(i => i.Name))}.");
            return new ImportResult(null, [], issues.All);
        }

        IReadOnlyList<ImportedPart> parts;
        try
        {
            parts = importer.Read(file, new ImportContext(companions, issues));
        }
#pragma warning disable CA1031 // A malformed upload of any kind is reported, not thrown: the web service takes untrusted files.
        catch (Exception ex) when (ex is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            issues.Error("file", $"{importer.Name}: could not read '{file.Name}': {ex.Message}");
            return new ImportResult(importer.Id, [], issues.All);
        }

        var kept = new List<ImportedPart>();
        foreach (ImportedPart part in parts.Take(MaxParts))
        {
            IReadOnlyList<ImportedPin> pins = PinCleanup.Apply(part.Pins);
            if (pins.Count == 0)
            {
                issues.Warning("file", $"{part.PartNumber}: no pins.");
                continue;
            }

            if (pins.Count > DefinitionValidator.MaxPins)
            {
                issues.Error("file", $"{part.PartNumber}: {pins.Count} pins, more than the {DefinitionValidator.MaxPins} a definition may have.");
                continue;
            }

            kept.Add(part with { Pins = pins });
        }

        if (parts.Count > MaxParts)
        {
            issues.Warning("file", $"The file holds {parts.Count} parts; only the first {MaxParts} were read.");
        }

        if (kept.Count == 0 && !issues.HasErrors)
        {
            issues.Error("file", $"{importer.Name}: no parts with pins in '{file.Name}'.");
        }

        return new ImportResult(importer.Id, kept, issues.All);
    }

    /// <summary>
    /// A file name (without extension) for each part's definition: the part number, with the
    /// package when parts share a number, made safe on every platform and unique.
    /// </summary>
    public static IReadOnlyList<string> FileNames(IReadOnlyList<ImportedPart> parts)
    {
        ArgumentNullException.ThrowIfNull(parts);
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var names = new List<string>();
        foreach (ImportedPart part in parts)
        {
            bool shared = parts.Count(p => p.PartNumber == part.PartNumber) > 1;
            string name = Safe(shared && part.Package is { Length: > 0 } ? $"{part.PartNumber} {part.Package}" : part.PartNumber);
            string unique = name;
            for (int n = 2; !used.Add(unique); n++)
            {
                unique = $"{name}-{n}";
            }

            names.Add(unique);
        }

        return names;
    }

    private static string Safe(string name)
    {
        var chars = name.Select(c => c is '/' or '\\' or ':' or '*' or '?' or '"' or '<' or '>' or '|' || char.IsControl(c) ? '_' : c).ToArray();
        string safe = new string(chars).Trim().TrimEnd('.');
        return safe.Length == 0 ? "part" : safe.Length > 100 ? safe[..100] : safe;
    }

    /// <summary>
    /// A symbol-only definition for an imported part: its identity and pins. Pins keep the names
    /// the source gives; roles come from the source where it has them, otherwise the generator
    /// classifies them, and the report lists each decision.
    /// </summary>
    public static JsonObject ToDefinition(ImportedPart part)
    {
        ArgumentNullException.ThrowIfNull(part);
        var partObject = new JsonObject();
        if (part.Manufacturer is { Length: > 0 } m)
        {
            partObject["manufacturer"] = m;
        }

        partObject["partNumber"] = part.PartNumber;
        if (part.Package is { Length: > 0 } package)
        {
            partObject["parameters"] = new JsonObject { ["Package"] = package };
        }

        var pins = new JsonArray();
        foreach (ImportedPin p in part.Pins)
        {
            var pin = new JsonObject { ["number"] = p.Number, ["name"] = p.Name };
            if (p.Role is { Length: > 0 } role)
            {
                pin["role"] = role;
            }

            if (p.Electrical is PinElectrical electrical)
            {
                pin["electrical"] = TextFormats.Json(electrical);
            }

            if (p.ActiveLow)
            {
                pin["activeLow"] = true;
            }

            if (p.AlternateFunctions.Count > 0)
            {
                pin["alternateFunctions"] = new JsonArray(p.AlternateFunctions.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray());
            }

            if (p.Description is { Length: > 0 } d)
            {
                pin["description"] = d;
            }

            pins.Add(pin);
        }

        return new JsonObject
        {
            ["schemaVersion"] = ComponentDefinition.CurrentSchemaVersion,
            ["outputs"] = new JsonArray("schlib"),
            ["part"] = partObject,
            ["pins"] = pins,
        };
    }
}
