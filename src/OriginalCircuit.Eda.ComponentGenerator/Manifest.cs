using System.Text.Json;
using System.Text.Json.Serialization;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator;

/// <summary>
/// The manifest written beside the generated files: which files, which symbol and footprints they
/// hold and how they were made, so a library tool can file them and link symbol to footprints.
/// </summary>
public sealed class Manifest
{
    /// <summary>The manifest format version.</summary>
    public string ManifestVersion { get; init; } = "1";

    /// <summary>The generator's name and version.</summary>
    public required ManifestGenerator Generator { get; init; }

    /// <summary>The style profile used.</summary>
    public required ManifestProfile Profile { get; init; }

    /// <summary>A hash of the input definition.</summary>
    public required string InputHash { get; init; }

    /// <summary>The part.</summary>
    public required ManifestPart Part { get; init; }

    /// <summary>The package, when a footprint or model was generated.</summary>
    public ManifestPackage? Package { get; init; }

    /// <summary>The generated files.</summary>
    public required IReadOnlyList<ManifestFile> Files { get; init; }

    /// <summary>The symbol, when one was generated.</summary>
    public ManifestSymbol? Symbol { get; init; }

    /// <summary>The footprints, manufacturer pattern first.</summary>
    public IReadOnlyList<ManifestFootprint> Footprints { get; init; } = [];

    /// <summary>Warnings and notes from generation.</summary>
    public IReadOnlyList<Issue> Issues { get; init; } = [];

    /// <summary>The serializer options for manifests.</summary>
    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = true,
    };

    /// <summary>The manifest as JSON.</summary>
    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);
}

/// <summary>The generator that made the files.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Version">Its version.</param>
public sealed record ManifestGenerator(string Name, string Version);

/// <summary>The style profile used.</summary>
/// <param name="Name">Its name.</param>
/// <param name="Version">Its version.</param>
/// <param name="IpcDataSet">The IPC data set used for land patterns.</param>
public sealed record ManifestProfile(string Name, string Version, string IpcDataSet);

/// <summary>The part.</summary>
/// <param name="Manufacturer">The manufacturer.</param>
/// <param name="PartNumber">The part number.</param>
/// <param name="Description">The description.</param>
/// <param name="Category">The category.</param>
public sealed record ManifestPart(string? Manufacturer, string? PartNumber, string? Description, string? Category);

/// <summary>The package.</summary>
/// <param name="Family">The family id.</param>
/// <param name="Name">The package name.</param>
/// <param name="Code">The package code.</param>
/// <param name="Key">The footprint base name, which identifies the package across parts.</param>
public sealed record ManifestPackage(string Family, string? Name, string? Code, string Key);

/// <summary>A generated file.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its file name.</param>
public sealed record ManifestFile(GeneratedFileKind Kind, string Name);

/// <summary>The symbol.</summary>
/// <param name="Name">Its library reference.</param>
/// <param name="Parts">How many parts it has.</param>
/// <param name="DesignatorPrefix">Its designator prefix.</param>
public sealed record ManifestSymbol(string Name, int Parts, string DesignatorPrefix);

/// <summary>A footprint.</summary>
/// <param name="Name">Its name in the PcbLib.</param>
/// <param name="Variant">mfr, ipc-l, ipc-n or ipc-m.</param>
/// <param name="Pads">Its pad count.</param>
/// <param name="Height">Its height in mm.</param>
/// <param name="Model">Its embedded 3D model's name, if any.</param>
public sealed record ManifestFootprint(string Name, string Variant, int Pads, double Height, string? Model);
