using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Api;

/// <summary>The result of checking a definition.</summary>
/// <param name="Valid">Whether it has no errors.</param>
/// <param name="Issues">Every error, warning and note, each with the JSON path it concerns.</param>
public sealed record ValidationResponse(bool Valid, IReadOnlyList<Issue> Issues);

/// <summary>A generated file, base64-encoded.</summary>
/// <param name="Name">The file name.</param>
/// <param name="Kind">schlib, pcblib, step, manifest or report.</param>
/// <param name="Size">Its length in bytes.</param>
/// <param name="Content">Its bytes, base64-encoded.</param>
public sealed record FileResponse(string Name, string Kind, int Size, string Content);

/// <summary>A preview picture.</summary>
/// <param name="Kind">symbol, footprint or model.</param>
/// <param name="Name">The symbol or footprint name, or the model file's name.</param>
/// <param name="Part">The symbol part, for a multi-part symbol.</param>
/// <param name="MediaType">image/svg+xml or image/png.</param>
/// <param name="Content">SVG text, or base64-encoded PNG.</param>
public sealed record PreviewResponse(string Kind, string Name, int? Part, string MediaType, string Content)
{
    /// <summary>"bottom" for a footprint's second picture, of the pads on the bottom of the board; else absent.</summary>
    public string? Side { get; init; }

    /// <summary>Converts a preview.</summary>
    public static PreviewResponse From(PreviewImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        string content = image.MediaType == "image/svg+xml"
            ? System.Text.Encoding.UTF8.GetString(image.Content).TrimStart('﻿')
            : Convert.ToBase64String(image.Content);
        return new(image.Kind.ToString().ToLowerInvariant(), image.Name, image.Part, image.MediaType, content) { Side = image.Bottom ? "bottom" : null };
    }
}

/// <summary>The result of a generation, as JSON.</summary>
/// <param name="Success">Whether every requested output was generated.</param>
/// <param name="Issues">Every error, warning and note.</param>
/// <param name="Manifest">What was generated, with each file's hash.</param>
/// <param name="Files">The files, when asked for.</param>
/// <param name="Previews">Pictures of them, when asked for.</param>
public sealed record GenerationResponse(bool Success, IReadOnlyList<Issue> Issues, Manifest? Manifest, IReadOnlyList<FileResponse>? Files, IReadOnlyList<PreviewResponse>? Previews);

/// <summary>An importer: the formats it reads.</summary>
/// <param name="Id">Its id, for the importer parameter.</param>
/// <param name="Name">What it reads.</param>
/// <param name="Files">Which files to give it.</param>
public sealed record ImporterResponse(string Id, string Name, string Files)
{
    /// <summary>Every importer.</summary>
    public static IReadOnlyList<ImporterResponse> All() =>
        [.. OriginalCircuit.Eda.ComponentGenerator.Import.PinImporters.All.Select(i => new ImporterResponse(i.Id, i.Name, i.Files))];
}

/// <summary>A part read from a pin file, with its symbol-only definition to finish.</summary>
/// <param name="PartNumber">The part number the file gives.</param>
/// <param name="Manufacturer">The manufacturer, if the file says.</param>
/// <param name="Package">The package name, if the file says.</param>
/// <param name="Pins">How many pins.</param>
/// <param name="FileName">A file name for the definition.</param>
/// <param name="Definition">The definition.</param>
public sealed record ImportedPartResponse(string PartNumber, string? Manufacturer, string? Package, int Pins, string FileName, System.Text.Json.Nodes.JsonObject Definition);

/// <summary>What an import found.</summary>
/// <param name="Importer">The importer that read the file, or null.</param>
/// <param name="Success">Whether parts were read without errors.</param>
/// <param name="Issues">Problems and notes.</param>
/// <param name="Parts">The parts.</param>
public sealed record ImportResponse(string? Importer, bool Success, IReadOnlyList<Validation.Issue> Issues, IReadOnlyList<ImportedPartResponse> Parts)
{
    /// <summary>The response for a result.</summary>
    public static ImportResponse From(OriginalCircuit.Eda.ComponentGenerator.Import.ImportResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        IReadOnlyList<string> names = OriginalCircuit.Eda.ComponentGenerator.Import.PinImporters.FileNames(result.Parts);
        return new ImportResponse(
            result.Importer,
            result.Success,
            result.Issues,
            [.. result.Parts.Select((p, i) => new ImportedPartResponse(p.PartNumber, p.Manufacturer, p.Package, p.Pins.Count, names[i] + ".json", OriginalCircuit.Eda.ComponentGenerator.Import.PinImporters.ToDefinition(p)))]);
    }
}
