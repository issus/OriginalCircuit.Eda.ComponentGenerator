using System.IO.Compression;
using Microsoft.AspNetCore.Http.HttpResults;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Api;

/// <summary>
/// The REST API under /api/v1. Reading endpoints describe the format; validate, generate and
/// preview take a definition (application/json, or multipart/form-data with "definition" and an
/// optional "footprintLibrary" PcbLib). A definition with errors gets 422 and the issues, each
/// with its JSON path. Import takes a pin file (multipart "file", optional "companion" parts) and
/// returns a symbol-only definition for each part in it.
/// </summary>
public static class ApiEndpoints
{
    /// <summary>The rate-limiting policy for the generating endpoints.</summary>
    public const string GenerationPolicy = "generation";

    // Zip entries carry a time; a fixed one keeps the archive the same for the same definition.
    private static readonly DateTimeOffset s_zipTime = new(2000, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Maps the API.</summary>
    public static IEndpointRouteBuilder MapComponentApi(this IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        RouteGroupBuilder api = app.MapGroup("/api/v1");

        api.MapGet("/", () => TypedResults.Ok(new
        {
            name = "OriginalCircuit component generator",
            version = ComponentGenerator.Version,
            schemaVersion = Catalog.SchemaVersion,
            endpoints = new[]
            {
                "GET /api/v1/families", "GET /api/v1/families/{id}", "GET /api/v1/roles", "GET /api/v1/layouts",
                "GET /api/v1/examples", "GET /api/v1/examples/{name}", "GET /api/v1/schema", "GET /api/v1/reference", "GET /api/v1/guide",
                "POST /api/v1/validate", "POST /api/v1/generate?format=zip|json&previews=false", "POST /api/v1/preview?model=true",
                "GET /api/v1/importers", "POST /api/v1/import?importer=",
            },
            mcp = "/mcp",
        }));

        api.MapGet("/families", () => TypedResults.Ok(Catalog.Families()));
        api.MapGet("/families/{id}", Results<Ok<FamilyInfo>, NotFound<ProblemDetailsLite>> (string id) =>
            Catalog.Family(id) is FamilyInfo f ? TypedResults.Ok(f) : TypedResults.NotFound(new ProblemDetailsLite($"No package family '{id}'. GET /api/v1/families lists them.")));
        api.MapGet("/roles", () => TypedResults.Ok(Catalog.PinRoles()));
        api.MapGet("/layouts", () => TypedResults.Ok(Catalog.Layouts().Select(l => new { id = l.Id, description = l.Description })));
        api.MapGet("/examples", () => TypedResults.Ok(Catalog.ExampleNames()));
        api.MapGet("/examples/{name}", IResult (string name) =>
            Catalog.Example(name) is string json ? TypedResults.Text(json, "application/json") : TypedResults.NotFound(new ProblemDetailsLite($"No example '{name}'. GET /api/v1/examples lists them.")));
        api.MapGet("/schema", () => TypedResults.Text(Catalog.Schema(), "application/schema+json"));
        api.MapGet("/reference", () => TypedResults.Text(Catalog.Reference(), "text/markdown; charset=utf-8"));
        api.MapGet("/guide", () => TypedResults.Text(Catalog.Guide(), "text/markdown; charset=utf-8"));

        api.MapPost("/validate", ValidateAsync).RequireRateLimiting(GenerationPolicy).DisableAntiforgery();
        api.MapPost("/generate", GenerateAsync).RequireRateLimiting(GenerationPolicy).DisableAntiforgery();
        api.MapPost("/preview", PreviewAsync).RequireRateLimiting(GenerationPolicy).DisableAntiforgery();
        api.MapGet("/importers", () => TypedResults.Ok(ImporterResponse.All()));
        api.MapPost("/import", ImportAsync).RequireRateLimiting(GenerationPolicy).DisableAntiforgery();
        return app;
    }

    private static async Task<IResult> ValidateAsync(HttpRequest request, GeneratorService generator, CancellationToken cancellationToken)
    {
        (DefinitionRequest? definition, string? error) = await DefinitionRequest.ReadAsync(request, generator.Limits, cancellationToken).ConfigureAwait(false);
        if (definition is null)
        {
            return TypedResults.BadRequest(new ProblemDetailsLite(error!));
        }

        var issues = await generator.ValidateAsync(definition.Json, definition.FootprintLibrary, cancellationToken).ConfigureAwait(false);
        var response = new ValidationResponse(issues.All(i => i.Severity != Validation.IssueSeverity.Error), issues);
        return response.Valid ? TypedResults.Ok(response) : TypedResults.UnprocessableEntity(response);
    }

    private static async Task<IResult> GenerateAsync(HttpRequest request, GeneratorService generator, string? format, bool? previews, CancellationToken cancellationToken)
    {
        format ??= "zip";
        if (format is not ("zip" or "json"))
        {
            return TypedResults.BadRequest(new ProblemDetailsLite($"Unknown format '{format}': use zip or json."));
        }

        (DefinitionRequest? definition, string? error) = await DefinitionRequest.ReadAsync(request, generator.Limits, cancellationToken).ConfigureAwait(false);
        if (definition is null)
        {
            return TypedResults.BadRequest(new ProblemDetailsLite(error!));
        }

        bool withPreviews = previews == true && format == "json";
        var (result, images) = await generator.GenerateAsync(definition.Json, definition.FootprintLibrary, withPreviews, model: true, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return TypedResults.UnprocessableEntity(new GenerationResponse(false, result.Issues, null, null, null));
        }

        if (format == "json")
        {
            return TypedResults.Ok(new GenerationResponse(
                true, result.Issues, result.Manifest,
                result.Files.Select(f => new FileResponse(f.Name, f.Kind.ToString().ToLowerInvariant(), f.Content.Length, Convert.ToBase64String(f.Content))).ToList(),
                withPreviews ? images.Select(PreviewResponse.From).ToList() : null));
        }

        string stem = result.Files.FirstOrDefault(f => f.Kind == GeneratedFileKind.Manifest)?.Name is string m && m.EndsWith(".manifest.json", StringComparison.Ordinal)
            ? m[..^".manifest.json".Length]
            : "component";
        return TypedResults.File(Zip(result.Files), "application/zip", ZipName(stem));
    }

    private static async Task<IResult> PreviewAsync(HttpRequest request, GeneratorService generator, bool? model, CancellationToken cancellationToken)
    {
        (DefinitionRequest? definition, string? error) = await DefinitionRequest.ReadAsync(request, generator.Limits, cancellationToken).ConfigureAwait(false);
        if (definition is null)
        {
            return TypedResults.BadRequest(new ProblemDetailsLite(error!));
        }

        var (result, images) = await generator.GenerateAsync(definition.Json, definition.FootprintLibrary, previews: true, model: model != false, cancellationToken).ConfigureAwait(false);
        var response = new GenerationResponse(result.Success, result.Issues, result.Manifest, null, images.Select(PreviewResponse.From).ToList());
        return result.Success ? TypedResults.Ok(response) : TypedResults.UnprocessableEntity(response);
    }

    private static async Task<IResult> ImportAsync(HttpRequest request, GeneratorService generator, string? importer, CancellationToken cancellationToken)
    {
        (ImportRequest? import, string? error) = await ImportRequest.ReadAsync(request, generator.Limits, cancellationToken).ConfigureAwait(false);
        if (import is null)
        {
            return TypedResults.BadRequest(new ProblemDetailsLite(error!));
        }

        var result = await generator.ImportAsync(import.File, import.Companions, importer, cancellationToken).ConfigureAwait(false);
        var response = ImportResponse.From(result);
        return response.Success ? TypedResults.Ok(response) : TypedResults.UnprocessableEntity(response);
    }

    /// <summary>The files as a zip archive, with fixed entry times so it is deterministic.</summary>
    internal static byte[] Zip(IEnumerable<GeneratedFile> files)
    {
        using var output = new MemoryStream();
        using (var zip = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (GeneratedFile f in files)
            {
                ZipArchiveEntry entry = zip.CreateEntry(f.Name, CompressionLevel.Optimal);
                entry.LastWriteTime = s_zipTime;
                using Stream stream = entry.Open();
                stream.Write(f.Content);
            }
        }

        return output.ToArray();
    }

    private static string ZipName(string stem)
    {
        char[] invalid = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':', '"'];
        string safe = string.Concat(stem.Select(c => invalid.Contains(c) || char.IsControl(c) ? '_' : c));
        return (safe.Length == 0 ? "component" : safe) + ".zip";
    }
}

/// <summary>A plain error: what was wrong with the request.</summary>
/// <param name="Error">The message.</param>
public sealed record ProblemDetailsLite(string Error);
