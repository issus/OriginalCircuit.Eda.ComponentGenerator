using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Api;

/// <summary>
/// A definition read from a request: the body itself (application/json), or a multipart form
/// with a "definition" part, an optional "footprintLibrary" part (a PcbLib to check a
/// symbol-only definition's pins against) and an optional "bodyModel" part (the STEP file
/// package.body.model names). Every part is read with a size limit; nothing is
/// written to disk.
/// </summary>
public sealed record DefinitionRequest(string Json, byte[]? FootprintLibrary, byte[]? BodyModel = null)
{
    /// <summary>The uploaded files, for the generator; null when there are none.</summary>
    public GenerationInputs? Inputs => FootprintLibrary is null && BodyModel is null ? null : new GenerationInputs { FootprintLibrary = FootprintLibrary, BodyModel = BodyModel };

    /// <summary>Reads the request, or returns an error message.</summary>
    public static async Task<(DefinitionRequest? Request, string? Error)> ReadAsync(HttpRequest request, WebLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(limits);
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out MediaTypeHeaderValue? type) || !type.MediaType.HasValue)
        {
            return (null, "Send the definition as application/json, or as multipart/form-data with a 'definition' part.");
        }

        if (type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return await ReadMultipartAsync(request, type, limits, cancellationToken).ConfigureAwait(false);
        }

        if (!type.MediaType.Equals("application/json", StringComparison.OrdinalIgnoreCase) && !type.MediaType.Value!.EndsWith("+json", StringComparison.OrdinalIgnoreCase))
        {
            return (null, $"Unsupported content type '{type.MediaType}': send application/json or multipart/form-data.");
        }

        (byte[]? body, string? error) = await ReadLimitedAsync(request.Body, limits.MaxDefinitionBytes, "definition", cancellationToken).ConfigureAwait(false);
        return body is null ? (null, error) : (new DefinitionRequest(Decode(body), null), null);
    }

    private static async Task<(DefinitionRequest?, string?)> ReadMultipartAsync(HttpRequest request, MediaTypeHeaderValue type, WebLimits limits, CancellationToken cancellationToken)
    {
        string? boundary = HeaderUtilities.RemoveQuotes(type.Boundary).Value;
        if (string.IsNullOrEmpty(boundary) || boundary.Length > 200)
        {
            return (null, "The multipart request has no valid boundary.");
        }

        var reader = new MultipartReader(boundary, request.Body) { HeadersCountLimit = 16, HeadersLengthLimit = 8 * 1024 };
        string? json = null;
        byte[]? footprints = null;
        byte[]? bodyModel = null;
        int sections = 0;
        while (await reader.ReadNextSectionAsync(cancellationToken).ConfigureAwait(false) is MultipartSection section)
        {
            if (++sections > 8)
            {
                return (null, "Too many parts: send 'definition' and optionally 'footprintLibrary' and 'bodyModel'.");
            }

            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out ContentDispositionHeaderValue? disposition))
            {
                return (null, "A part has no Content-Disposition.");
            }

            string name = HeaderUtilities.RemoveQuotes(disposition.Name).Value ?? "";
            switch (name)
            {
                case "definition":
                {
                    (byte[]? bytes, string? error) = await ReadLimitedAsync(section.Body, limits.MaxDefinitionBytes, "definition", cancellationToken).ConfigureAwait(false);
                    if (bytes is null)
                    {
                        return (null, error);
                    }

                    json = Decode(bytes);
                    break;
                }

                case "footprintLibrary":
                {
                    (byte[]? bytes, string? error) = await ReadLimitedAsync(section.Body, limits.MaxFootprintLibraryBytes, "footprintLibrary", cancellationToken).ConfigureAwait(false);
                    if (bytes is null)
                    {
                        return (null, error);
                    }

                    footprints = bytes.Length == 0 ? null : bytes;
                    break;
                }

                case "bodyModel":
                {
                    (byte[]? bytes, string? error) = await ReadLimitedAsync(section.Body, limits.MaxBodyModelBytes, "bodyModel", cancellationToken).ConfigureAwait(false);
                    if (bytes is null)
                    {
                        return (null, error);
                    }

                    bodyModel = bytes.Length == 0 ? null : bytes;
                    break;
                }

                default:
                    return (null, $"Unknown part '{name}': send 'definition' and optionally 'footprintLibrary' and 'bodyModel'.");
            }
        }

        return json is null ? (null, "The multipart request has no 'definition' part.") : (new DefinitionRequest(json, footprints, bodyModel), null);
    }

    private static async Task<(byte[]?, string?)> ReadLimitedAsync(Stream stream, int limit, string what, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        byte[] chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
        {
            if (buffer.Length + read > limit)
            {
                return (null, $"The {what} is larger than the limit of {limit} bytes.");
            }

            buffer.Write(chunk, 0, read);
        }

        return (buffer.ToArray(), null);
    }

    private static string Decode(byte[] bytes)
    {
        ReadOnlySpan<byte> span = bytes;
        if (span.StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]))
        {
            span = span[3..];
        }

        return Encoding.UTF8.GetString(span);
    }
}
