using System.ComponentModel;
using System.Text;
using System.Text.Json;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using OriginalCircuit.Eda.ComponentGenerator.Import;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Web.Mcp;

/// <summary>
/// The MCP tools: how an agent learns the definition format, checks a definition it has written
/// from a datasheet, looks at the result and takes the files. The same generator and limits as
/// the REST API.
/// </summary>
[McpServerToolType]
public sealed class ComponentTools
{
    private static readonly JsonSerializerOptions s_json = Manifest.JsonOptions;

    private readonly GeneratorService _generator;

    /// <summary>Creates the tools.</summary>
    public ComponentTools(GeneratorService generator) => _generator = generator;

    /// <summary>Lists the package families.</summary>
    [McpServerTool(Name = "list_families", Title = "List package families", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Lists the package families the generator can draw footprints and 3D models for (chip resistors and capacitors, SOT-23, SOIC, QFN, QFP and more), with a one-line description of each. Call describe_family for a family's dimensions.")]
    public static string ListFamilies() =>
        string.Join("\n", Catalog.Families().Select(f => $"{f.Id}: {f.Title}. {f.Description}"));

    /// <summary>Describes a package family.</summary>
    [McpServerTool(Name = "describe_family", Title = "Describe a package family", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Describes one package family: every dimension it reads (by the usual package-drawing letters, with which are required) and its parameters, plus a complete example definition when there is one. Read the family's dimensions off the manufacturer's package drawing with their tolerances.")]
    public static CallToolResult DescribeFamily([Description("The family id from list_families, such as \"soic\" or \"sot-23\".")] string family)
    {
        if (Catalog.Family(family) is not FamilyInfo info)
        {
            return Error($"No package family '{family}'. Families: {string.Join(", ", Catalog.Families().Select(f => f.Id))}.");
        }

        var sb = new StringBuilder();
        sb.Append(JsonSerializer.Serialize(info, s_json));
        foreach ((string name, string json) in Catalog.ExamplesFor(info.Id))
        {
            sb.Append("\n\nExample definition (").Append(name).Append("):\n").Append(json);
        }

        return Text(sb.ToString());
    }

    /// <summary>The definition format.</summary>
    [McpServerTool(Name = "get_definition_guide", Title = "How to write a component definition", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Returns the guide to the component definition JSON format, the reference (pin roles with where each goes on the symbol, symbol layouts, every family's dimensions) and, if asked, the JSON Schema. Read this before writing a definition.")]
    public static string GetDefinitionGuide([Description("Also return the JSON Schema.")] bool includeSchema = false)
    {
        var sb = new StringBuilder(Catalog.Guide()).Append("\n\n").Append(Catalog.Reference());
        if (includeSchema)
        {
            sb.Append("\n\n# JSON Schema\n\n```json\n").Append(Catalog.Schema()).Append("\n```\n");
        }

        return sb.ToString();
    }

    /// <summary>An example definition.</summary>
    [McpServerTool(Name = "get_example", Title = "Get an example definition", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Returns a complete, working example definition. Call with no name to list the examples.")]
    public static CallToolResult GetExample([Description("The example's name, such as \"ti-tlv9002-opamp.json\"; omit to list them.")] string? name = null)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Text("Examples:\n" + string.Join("\n", Catalog.ExampleNames()));
        }

        return Catalog.Example(name) is string json ? Text(json) : Error($"No example '{name}'. Examples: {string.Join(", ", Catalog.ExampleNames())}.");
    }

    /// <summary>Checks a definition.</summary>
    [McpServerTool(Name = "validate_component", Title = "Check a component definition", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Checks a component definition without generating anything. Returns every error, warning and note with the JSON path it concerns (pins[3].role, package.dims.E). Fix the errors and check again.")]
    public Task<CallToolResult> ValidateComponentAsync(
        [Description("The component definition: a JSON object in the format from get_definition_guide.")] JsonElement definition,
        CancellationToken cancellationToken = default) => Guarded(async () =>
    {
        if (DefinitionText(definition) is not string json)
        {
            return Error(NotADefinition);
        }

        IReadOnlyList<Issue> issues = await _generator.ValidateAsync(json, null, cancellationToken).ConfigureAwait(false);
        bool valid = issues.All(i => i.Severity != IssueSeverity.Error);
        return new CallToolResult
        {
            IsError = !valid,
            Content = [new TextContentBlock { Text = (valid ? "The definition is valid." : "The definition has errors.") + Issues(issues) }],
        };
    });

    /// <summary>Runs a tool, turning a busy service or a timeout into an error the agent can read.</summary>
    [McpServerTool(Name = "import_pins", Title = "Import pins from a vendor or library file", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Reads a part's pins from a vendor pin tool's file or another library and returns a symbol-only definition for each part (device or package) in it, to finish: check each pin's role against the datasheet, add the package, then validate_component. Reads STM32CubeMX MCU XML, NXP MCUXpresso signal_configuration.xml, Microchip .atdf, Infineon SPaCWiz XML, Renesas pin mapping XML, Silicon Labs .device (with PORTIO.portio as a companion), TI SysConfig device JSON, AMD Xilinx package pinouts, Altium .SchLib, Ultra Librarian .bxl, Eagle .lbr, KiCad .kicad_sym and .lib, IBIS .ibs, and CSV/TSV pin tables (Number and Name columns, or Name and one column per package). The file name's extension matters.")]
    public Task<CallToolResult> ImportPinsAsync(
        [Description("The pin file.")] PinFileInput file,
        [Description("Files the format reads from beside the main one (Simplicity Studio's PORTIO.portio).")] PinFileInput[]? companions = null,
        [Description("The importer id, to override detection: cubemx, mcuxpresso, atdf, spacwiz, renesas, simplicity, sysconfig, cljson, xilinx, schlib, bxl, eagle, kicad, kicad5, ibis or csv.")] string? importer = null,
        CancellationToken cancellationToken = default) => Guarded(async () =>
    {
        ArgumentNullException.ThrowIfNull(file);
        if ((companions?.Length ?? 0) > Api.ImportRequest.MaxCompanions)
        {
            return Error($"At most {Api.ImportRequest.MaxCompanions} companion files.");
        }

        long remaining = _generator.Limits.MaxImportBytes;
        var files = new List<ImportFile>();
        foreach (PinFileInput input in (PinFileInput[])[file, .. companions ?? []])
        {
            (ImportFile? f, string? error) = input.ToFile(ref remaining);
            if (f is null)
            {
                return Error(error!);
            }

            files.Add(f);
        }

        ImportResult result = await _generator.ImportAsync(files[0], files[1..], importer, cancellationToken).ConfigureAwait(false);
        var response = Api.ImportResponse.From(result);
        string summary = result.Success
            ? $"Read {result.Parts.Count} part(s) with {PinImporters.Find(result.Importer)?.Name}. Each definition below is symbol-only: check the roles, add the package, then validate_component."
            : "The file could not be imported.";
        return new CallToolResult
        {
            IsError = !result.Success,
            Content = [new TextContentBlock { Text = summary + Issues(result.Issues) + "\n\n" + JsonSerializer.Serialize(response, s_json) }],
        };
    });

    private static async Task<CallToolResult> Guarded(Func<Task<CallToolResult>> tool)
    {
        try
        {
            return await tool().ConfigureAwait(false);
        }
        catch (ServiceBusyException ex)
        {
            return Error(ex.Message);
        }
        catch (TimeoutException ex)
        {
            return Error(ex.Message);
        }
    }

    /// <summary>Draws a definition's outputs.</summary>
    [McpServerTool(Name = "preview_component", Title = "Preview a component", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Generates the definition and returns pictures of the result: each symbol part and each footprint as an SVG drawing, and the 3D model as a PNG. Use it to check the symbol's pin placement and the footprint against the datasheet before taking the files.")]
    public Task<CallToolResult> PreviewComponentAsync(
        [Description("The component definition: a JSON object in the format from get_definition_guide.")] JsonElement definition,
        [Description("Also draw the 3D model (slower).")] bool model = true,
        CancellationToken cancellationToken = default) => Guarded(async () =>
    {
        if (DefinitionText(definition) is not string json)
        {
            return Error(NotADefinition);
        }

        (GenerationResult result, IReadOnlyList<PreviewImage> images) = await _generator.GenerateAsync(json, null, previews: true, model, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return Error("The definition has errors." + Issues(result.Issues));
        }

        var content = new List<ContentBlock> { new TextContentBlock { Text = $"{images.Count} pictures." + Issues(result.Issues) } };
        foreach (PreviewImage image in images)
        {
            string label = image.Kind switch
            {
                PreviewKind.Symbol => image.Part is int p ? $"Symbol {image.Name}, part {p}" : $"Symbol {image.Name}",
                PreviewKind.Footprint => image.Bottom ? $"Footprint {image.Name}, bottom side" : $"Footprint {image.Name}",
                _ => $"3D model {image.Name}",
            };
            content.Add(new TextContentBlock { Text = label });
            if (image.MediaType == "image/png")
            {
                content.Add(ImageContentBlock.FromBytes(image.Content, image.MediaType));
            }
            else
            {
                // SVG is text: most agents read it better as text than as an image they cannot rasterise.
                content.Add(new TextContentBlock { Text = Encoding.UTF8.GetString(image.Content).TrimStart('﻿') });
            }
        }

        return new CallToolResult { Content = content };
    });

    /// <summary>Decodes an optional base64 upload within a size limit; the error, or null.</summary>
    private static string? Decode(string? base64, string name, int limit, out byte[]? bytes)
    {
        bytes = null;
        if (string.IsNullOrEmpty(base64))
        {
            return null;
        }

        if (base64.Length > (limit / 3 * 4) + 4)
        {
            return $"{name} is larger than the limit of {limit} bytes.";
        }

        try
        {
            bytes = Convert.FromBase64String(base64);
            return null;
        }
        catch (FormatException)
        {
            return $"{name} is not valid base64.";
        }
    }

    /// <summary>Generates a definition's files.</summary>
    [McpServerTool(Name = "generate_component", Title = "Generate component files", ReadOnly = true, Idempotent = true, OpenWorld = false)]
    [Description("Generates the outputs the definition asks for (Altium SchLib, PcbLib with the manufacturer and IPC-7351 L/N/M footprints and embedded 3D bodies, STEP model) and returns them as embedded resources, with the manifest and the report of every calculation and decision. The same request to POST /api/v1/generate returns a zip.")]
    public Task<CallToolResult> GenerateComponentAsync(
        [Description("The component definition: a JSON object in the format from get_definition_guide.")] JsonElement definition,
        [Description("An existing PcbLib, base64-encoded, holding the footprint a symbol-only definition names, to check the pins against its pads.")] string? footprintLibraryBase64 = null,
        [Description("The STEP file the definition's package.body.model names, base64-encoded, embedded as the 3D body in place of the family's template.")] string? bodyModelBase64 = null,
        CancellationToken cancellationToken = default) => Guarded(async () =>
    {
        if (DefinitionText(definition) is not string json)
        {
            return Error(NotADefinition);
        }

        if (Decode(footprintLibraryBase64, nameof(footprintLibraryBase64), _generator.Limits.MaxFootprintLibraryBytes, out byte[]? footprints) is string footprintError)
        {
            return Error(footprintError);
        }

        if (Decode(bodyModelBase64, nameof(bodyModelBase64), _generator.Limits.MaxBodyModelBytes, out byte[]? bodyModel) is string modelError)
        {
            return Error(modelError);
        }

        var inputs = footprints is null && bodyModel is null ? null : new GenerationInputs { FootprintLibrary = footprints, BodyModel = bodyModel };
        (GenerationResult result, _) = await _generator.GenerateAsync(json, inputs, previews: false, model: false, cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            return Error("The definition has errors." + Issues(result.Issues));
        }

        var content = new List<ContentBlock>
        {
            new TextContentBlock { Text = $"Generated {string.Join(", ", result.Files.Select(f => $"{f.Name} ({f.Content.Length} bytes)"))}." + Issues(result.Issues) },
        };
        foreach (GeneratedFile file in result.Files)
        {
            string uri = "component://" + Uri.EscapeDataString(file.Name);
            ResourceContents resource = file.Kind is GeneratedFileKind.Manifest or GeneratedFileKind.Report
                ? new TextResourceContents { Uri = uri, MimeType = MediaType(file.Kind), Text = Encoding.UTF8.GetString(file.Content) }
                : BlobResourceContents.FromBytes(file.Content, uri, MediaType(file.Kind));
            content.Add(new EmbeddedResourceBlock { Resource = resource });
        }

        return new CallToolResult { Content = content };
    });

    private const string NotADefinition = "definition must be a JSON object (the component definition), or a string holding one.";

    /// <summary>The definition's JSON text: the object itself, or a string holding it (some clients send one).</summary>
    private static string? DefinitionText(JsonElement definition) => definition.ValueKind switch
    {
        JsonValueKind.Object => definition.GetRawText(),
        JsonValueKind.String => definition.GetString() is string s && s.TrimStart().StartsWith('{') ? s : null,
        _ => null,
    };

    private static string MediaType(GeneratedFileKind kind) => kind switch
    {
        GeneratedFileKind.Manifest => "application/json",
        GeneratedFileKind.Report => "text/plain",
        GeneratedFileKind.Step => "model/step",
        _ => "application/octet-stream",
    };

    private static string Issues(IReadOnlyList<Issue> issues) =>
        issues.Count == 0 ? "" : "\n\n" + string.Join("\n", issues.Select(i => i.ToString()));

    private static CallToolResult Text(string text) => new() { Content = [new TextContentBlock { Text = text }] };

    private static CallToolResult Error(string text) => new() { IsError = true, Content = [new TextContentBlock { Text = text }] };
}

/// <summary>A file given to import_pins: its name, and its content as text or base64.</summary>
/// <param name="FileName">The file name; its extension tells the format apart.</param>
/// <param name="Content">The content as text, for text formats (XML, JSON, CSV, KiCad, IBIS).</param>
/// <param name="ContentBase64">The content as base64, for binary formats (.SchLib, .bxl) or any other.</param>
public sealed record PinFileInput(
    [property: Description("The file name; its extension tells the format apart.")] string FileName,
    [property: Description("The content as text, for text formats (XML, JSON, CSV, KiCad, IBIS).")] string? Content = null,
    [property: Description("The content as base64, for binary formats (.SchLib, .bxl) or any other.")] string? ContentBase64 = null)
{
    /// <summary>The file, or an error; <paramref name="remaining"/> is the byte budget left.</summary>
    internal (ImportFile? File, string? Error) ToFile(ref long remaining)
    {
        string name = Path.GetFileName((FileName ?? "").Replace('\\', '/'));
        if (name.Length is 0 or > 255)
        {
            return (null, "Each file needs a fileName (its extension tells the format apart).");
        }

        byte[] bytes;
        if (ContentBase64 is { Length: > 0 } b64)
        {
            if ((long)b64.Length * 3 / 4 > remaining)
            {
                return (null, $"The files are larger than the import limit.");
            }

            try
            {
                bytes = Convert.FromBase64String(b64);
            }
            catch (FormatException)
            {
                return (null, $"{name}: contentBase64 is not valid base64.");
            }
        }
        else if (Content is { Length: > 0 } text)
        {
            if (System.Text.Encoding.UTF8.GetByteCount(text) > remaining)
            {
                return (null, "The files are larger than the import limit.");
            }

            bytes = System.Text.Encoding.UTF8.GetBytes(text);
        }
        else
        {
            return (null, $"{name}: give content (text) or contentBase64.");
        }

        remaining -= bytes.Length;
        return remaining < 0 ? (null, "The files are larger than the import limit.") : (new ImportFile(name, bytes), null);
    }
}
