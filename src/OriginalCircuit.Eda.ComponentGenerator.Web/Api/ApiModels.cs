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
    /// <summary>Converts a preview.</summary>
    public static PreviewResponse From(PreviewImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        string content = image.MediaType == "image/svg+xml"
            ? System.Text.Encoding.UTF8.GetString(image.Content).TrimStart('﻿')
            : Convert.ToBase64String(image.Content);
        return new(image.Kind.ToString().ToLowerInvariant(), image.Name, image.Part, image.MediaType, content);
    }
}

/// <summary>The result of a generation, as JSON.</summary>
/// <param name="Success">Whether every requested output was generated.</param>
/// <param name="Issues">Every error, warning and note.</param>
/// <param name="Manifest">What was generated, with each file's hash.</param>
/// <param name="Files">The files, when asked for.</param>
/// <param name="Previews">Pictures of them, when asked for.</param>
public sealed record GenerationResponse(bool Success, IReadOnlyList<Issue> Issues, Manifest? Manifest, IReadOnlyList<FileResponse>? Files, IReadOnlyList<PreviewResponse>? Previews);
