using System.Text.Json.Serialization;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator;

/// <summary>The kind of a generated file.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<GeneratedFileKind>))]
public enum GeneratedFileKind
{
    /// <summary>An Altium schematic library.</summary>
    [JsonStringEnumMemberName("schlib")]
    SchLib,

    /// <summary>An Altium PCB library.</summary>
    [JsonStringEnumMemberName("pcblib")]
    PcbLib,

    /// <summary>A STEP model.</summary>
    [JsonStringEnumMemberName("step")]
    Step,

    /// <summary>The manifest describing the outputs.</summary>
    [JsonStringEnumMemberName("manifest")]
    Manifest,

    /// <summary>The human-readable generation report.</summary>
    [JsonStringEnumMemberName("report")]
    Report,
}

/// <summary>A generated file.</summary>
/// <param name="Kind">What it is.</param>
/// <param name="Name">Its file name (no directory).</param>
/// <param name="Content">Its bytes.</param>
public sealed record GeneratedFile(GeneratedFileKind Kind, string Name, byte[] Content);

/// <summary>The outcome of generating one definition.</summary>
/// <param name="Issues">Every error, warning and note, with the JSON path it concerns.</param>
/// <param name="Files">The generated files (none when there were errors).</param>
/// <param name="Manifest">What was generated, for tools that place the files into a library.</param>
public sealed record GenerationResult(IReadOnlyList<Issue> Issues, IReadOnlyList<GeneratedFile> Files, Manifest? Manifest)
{
    /// <summary>Whether generation succeeded (no errors).</summary>
    public bool Success => Issues.All(i => i.Severity != IssueSeverity.Error);

    /// <summary>The file of a kind, or null.</summary>
    public GeneratedFile? File(GeneratedFileKind kind) => Files.FirstOrDefault(f => f.Kind == kind);
}

/// <summary>
/// Files a host supplies alongside a definition. The core never opens paths itself: a host reads
/// (or receives as an upload) what the definition refers to and passes the bytes here.
/// </summary>
public sealed class GenerationInputs
{
    /// <summary>
    /// A PcbLib holding the existing footprint a symbol-only request names in symbol.footprint,
    /// to check the symbol's pin numbers against its pads.
    /// </summary>
    public byte[]? FootprintLibrary { get; init; }

    /// <summary>The STEP file package.body.model names, embedded as the 3D body in place of the family's template.</summary>
    public byte[]? BodyModel { get; init; }
}
