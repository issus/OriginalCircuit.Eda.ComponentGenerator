namespace OriginalCircuit.Eda.ComponentGenerator.Import;

/// <summary>A file to import, held in memory.</summary>
/// <param name="Name">Its file name (used for detection and as a fallback part number); no path is opened.</param>
/// <param name="Content">Its bytes.</param>
public sealed record ImportFile(string Name, byte[] Content)
{
    /// <summary>The file name's extension, lower case, with the dot ("" for none).</summary>
    public string Extension => Path.GetExtension(Name).ToLowerInvariant();

    /// <summary>The file name without its extension.</summary>
    public string Stem => Path.GetFileNameWithoutExtension(Name);
}

/// <summary>A pin as imported.</summary>
/// <param name="Number">Its number or ball (the pad designator).</param>
/// <param name="Name">Its name.</param>
public sealed record ImportedPin(string Number, string Name)
{
    /// <summary>Its alternate functions.</summary>
    public IReadOnlyList<string> AlternateFunctions { get; init; } = [];

    /// <summary>Whether the source marks it active low (an overbar).</summary>
    public bool ActiveLow { get; init; }

    /// <summary>The electrical type the source gives, if any.</summary>
    public Definitions.PinElectrical? Electrical { get; init; }

    /// <summary>A role the source implies, from the definition format's vocabulary, if any.</summary>
    public string? Role { get; init; }

    /// <summary>A description, if the source has one.</summary>
    public string? Description { get; init; }
}

/// <summary>A part as imported: one device in one package.</summary>
/// <param name="PartNumber">The part number (or device name) the source gives.</param>
/// <param name="Pins">The pins, in the source's order.</param>
public sealed record ImportedPart(string PartNumber, IReadOnlyList<ImportedPin> Pins)
{
    /// <summary>The manufacturer, when the source says.</summary>
    public string? Manufacturer { get; init; }

    /// <summary>The package name the source gives ("LQFP64"), if any.</summary>
    public string? Package { get; init; }
}

/// <summary>What an import found.</summary>
/// <param name="Importer">The importer that read the file, or null when none could.</param>
/// <param name="Parts">The parts (a file may hold several devices or packages).</param>
/// <param name="Issues">Problems and notes.</param>
public sealed record ImportResult(string? Importer, IReadOnlyList<ImportedPart> Parts, IReadOnlyList<Validation.Issue> Issues)
{
    /// <summary>Whether anything was imported without errors.</summary>
    public bool Success => Parts.Count > 0 && Issues.All(i => i.Severity != Validation.IssueSeverity.Error);
}
