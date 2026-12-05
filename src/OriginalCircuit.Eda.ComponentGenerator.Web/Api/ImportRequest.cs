using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using OriginalCircuit.Eda.ComponentGenerator.Import;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Api;

/// <summary>
/// A pin file to import, read from a multipart form: a "file" part (its file name tells the
/// format apart) and up to four "companion" parts (Simplicity Studio's PORTIO.portio). The parts
/// together are limited in size; nothing is written to disk.
/// </summary>
public sealed record ImportRequest(ImportFile File, IReadOnlyList<ImportFile> Companions)
{
    /// <summary>The most companion files a request may carry.</summary>
    public const int MaxCompanions = 4;

    /// <summary>Reads the request, or returns an error message.</summary>
    public static async Task<(ImportRequest? Request, string? Error)> ReadAsync(HttpRequest request, WebLimits limits, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(limits);
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out MediaTypeHeaderValue? type)
            || !type.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            return (null, "Send the pin file as multipart/form-data with a 'file' part (and optional 'companion' parts).");
        }

        string? boundary = HeaderUtilities.RemoveQuotes(type.Boundary).Value;
        if (string.IsNullOrEmpty(boundary) || boundary.Length > 200)
        {
            return (null, "The multipart request has no valid boundary.");
        }

        var reader = new MultipartReader(boundary, request.Body) { HeadersCountLimit = 16, HeadersLengthLimit = 8 * 1024 };
        ImportFile? file = null;
        var companions = new List<ImportFile>();
        long remaining = limits.MaxImportBytes;
        while (await reader.ReadNextSectionAsync(cancellationToken).ConfigureAwait(false) is MultipartSection section)
        {
            if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out ContentDispositionHeaderValue? disposition))
            {
                return (null, "A part has no Content-Disposition.");
            }

            string name = HeaderUtilities.RemoveQuotes(disposition.Name).Value ?? "";
            if (name is not ("file" or "companion"))
            {
                return (null, $"Unknown part '{name}': send 'file' and optionally 'companion' parts.");
            }

            if ((name == "file" && file is not null) || (name == "companion" && companions.Count >= MaxCompanions))
            {
                return (null, $"Too many parts: send one 'file' and at most {MaxCompanions} 'companion' parts.");
            }

            // Only the file name is kept, never a path.
            string fileName = Path.GetFileName((HeaderUtilities.RemoveQuotes(disposition.FileName).Value ?? "").Replace('\\', '/'));
            if (fileName.Length is 0 or > 255)
            {
                return (null, $"The '{name}' part needs a file name (its extension tells the format apart).");
            }

            using var buffer = new MemoryStream();
            byte[] chunk = new byte[16 * 1024];
            int read;
            while ((read = await section.Body.ReadAsync(chunk, cancellationToken).ConfigureAwait(false)) > 0)
            {
                remaining -= read;
                if (remaining < 0)
                {
                    return (null, $"The files are larger than the limit of {limits.MaxImportBytes} bytes.");
                }

                buffer.Write(chunk, 0, read);
            }

            var imported = new ImportFile(fileName, buffer.ToArray());
            if (name == "file")
            {
                file = imported;
            }
            else
            {
                companions.Add(imported);
            }
        }

        return file is null ? (null, "The multipart request has no 'file' part.") : (new ImportRequest(file, companions), null);
    }
}
