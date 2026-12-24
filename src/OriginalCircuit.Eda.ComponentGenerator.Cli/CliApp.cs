using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using System.Text.Json.Nodes;
using OriginalCircuit.Eda.ComponentGenerator.Import;
using System.Text.Json;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Altium.Models.Sch;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Preview;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Cli;

/// <summary>The ocgen command line: generate, validate, families, profile and inspect.</summary>
public static class CliApp
{
    /// <summary>Exit code: success.</summary>
    public const int Ok = 0;

    /// <summary>Exit code: bad command line or unreadable file.</summary>
    public const int Usage = 1;

    /// <summary>Exit code: the definition has errors.</summary>
    public const int Invalid = 2;

    private const string Help = """
        usage:
          ocgen generate <definition.json>... [-o <dir>] [--profile <profile.json>] [--footprints <lib.PcbLib>] [--json]
              Generate the outputs each definition asks for into <dir> (default: the current directory).
              --footprints: the PcbLib holding the existing footprint a symbol-only definition names, to
              check its pins against (default: the definition's symbol.footprintLibrary).
          ocgen batch <folder> [-o <dir>] [--profile <profile.json>] [--jobs <n>] [--json]
              Regenerate a library: every definition (*.json) under <folder>, each written to the same
              relative folder under <dir>, several at a time. A definition's symbol.footprintLibrary is
              read relative to it.
          ocgen preview <definition.json>... [-o <dir>] [--profile <profile.json>] [--no-model]
              Draw what each definition generates: SVG of every symbol part and footprint, PNG of the 3D model.
          ocgen validate <definition.json>... [--profile <profile.json>] [--json]
              Check definitions as generation does (every error it would report), without writing files.
          ocgen import <pin-file> [-o <dir>] [--importer <id>] [--manufacturer <name>] [--json]
              Read a part's pins from a vendor pin tool's file or another library and write a symbol-only
              definition for each part in it into <dir> (default: the current directory), to finish by
              hand. Companion files (PORTIO.portio) are read from beside it.
          ocgen importers [--json]
              List the pin file formats import reads.
          ocgen families [--json]
              List the package families and the dimensions each reads.
          ocgen schema
              Print the JSON Schema of the definition format.
          ocgen reference
              Print the definition reference (families, pin roles, symbol layouts) as Markdown.
          ocgen profile
              Print the built-in style profile as JSON (a starting point for --profile).
          ocgen inspect <file.PcbLib|file.SchLib> [--all]
              Print a text dump of an Altium library.

        exit codes: 0 success, 1 usage or file error, 2 definition errors.
        """;

    private static readonly JsonSerializerOptions s_json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
    };

    /// <summary>Runs a command.</summary>
    public static async Task<int> RunAsync(string[] args, TextWriter stdout, TextWriter stderr)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(stdout);
        ArgumentNullException.ThrowIfNull(stderr);
        if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
        {
            (args.Length == 0 ? stderr : stdout).WriteLine(Help);
            return args.Length == 0 ? Usage : Ok;
        }

        var options = Options.Parse(args.Skip(1).ToArray(), out string? error);
        if (error is not null)
        {
            stderr.WriteLine(error);
            return Usage;
        }

        try
        {
            return args[0] switch
            {
                "generate" => await GenerateAsync(options, stdout, stderr, Mode.Generate).ConfigureAwait(false),
                "batch" => await BatchAsync(options, stdout, stderr).ConfigureAwait(false),
                "preview" => await GenerateAsync(options, stdout, stderr, Mode.Preview).ConfigureAwait(false),
                "validate" => await GenerateAsync(options, stdout, stderr, Mode.Validate).ConfigureAwait(false),
                "families" => Families(options, stdout),
                "profile" => Profile(stdout),
                "schema" => Schema(stdout),
                "reference" => Reference(stdout),
                "import" => Import(options, stdout, stderr),
                "importers" => Importers(options, stdout),
                "inspect" => await InspectAsync(options, stdout, stderr).ConfigureAwait(false),
                _ => Fail(stderr, $"Unknown command '{args[0]}'.\n\n{Help}"),
            };
        }
        catch (IOException ex)
        {
            return Fail(stderr, ex.Message);
        }
        catch (UnauthorizedAccessException ex)
        {
            return Fail(stderr, ex.Message);
        }
    }

    private static int Fail(TextWriter stderr, string message)
    {
        stderr.WriteLine(message);
        return Usage;
    }

    private enum Mode
    {
        Validate,
        Generate,
        Preview,
    }

    /// <summary>What happened to one definition.</summary>
    private sealed record FileResult(string File, bool Success, IReadOnlyList<string> Written, IReadOnlyList<Issue> Issues, string? Error = null);

    private static async Task<int> GenerateAsync(Options options, TextWriter stdout, TextWriter stderr, Mode mode)
    {
        if (options.Files.Count == 0)
        {
            return Fail(stderr, "Give at least one definition file.");
        }

        if (await GeneratorAsync(options, stderr).ConfigureAwait(false) is not ComponentGenerator generator)
        {
            return Usage;
        }

        string outDir = Path.GetFullPath(options.Output ?? Directory.GetCurrentDirectory());
        var results = new List<FileResult>();
        foreach (string file in options.Files)
        {
            FileResult result = await ProcessAsync(generator, file, outDir, mode, options).ConfigureAwait(false);
            if (result.Error is not null && result.Issues.Count == 0)
            {
                return Fail(stderr, result.Error);
            }

            results.Add(result);
        }

        Report(results, mode, options, stdout);
        return results.All(r => r.Success) ? Ok : Invalid;
    }

    /// <summary>
    /// Regenerates a library: every definition under a folder (any *.json but manifests), each
    /// written to the same relative folder under the output, several at a time.
    /// </summary>
    private static async Task<int> BatchAsync(Options options, TextWriter stdout, TextWriter stderr)
    {
        if (options.Files.Count != 1 || !Directory.Exists(options.Files[0]))
        {
            return Fail(stderr, "Give one folder of definitions.");
        }

        if (await GeneratorAsync(options, stderr).ConfigureAwait(false) is not ComponentGenerator generator)
        {
            return Usage;
        }

        string root = Path.GetFullPath(options.Files[0]);
        string outRoot = Path.GetFullPath(options.Output ?? Directory.GetCurrentDirectory());
        string[] files = Directory.EnumerateFiles(root, "*.json", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".manifest.json", StringComparison.OrdinalIgnoreCase))
            .Where(f => !Path.GetFullPath(f).StartsWith(outRoot + Path.DirectorySeparatorChar, StringComparison.Ordinal) || outRoot == root)
            .Order(StringComparer.Ordinal)
            .ToArray();
        var results = new FileResult[files.Length];
        await Parallel.ForEachAsync(
            Enumerable.Range(0, files.Length),
            new ParallelOptions { MaxDegreeOfParallelism = options.Jobs ?? Environment.ProcessorCount },
            async (i, _) =>
            {
                string relative = Path.GetRelativePath(root, Path.GetDirectoryName(files[i])!);
                string outDir = Path.GetFullPath(Path.Combine(outRoot, relative));
                results[i] = await ProcessAsync(generator, files[i], outDir, Mode.Generate, options).ConfigureAwait(false);
            }).ConfigureAwait(false);

        Report(results, Mode.Generate, options, stdout);
        if (!options.Json)
        {
            stdout.WriteLine($"{results.Count(r => r.Success)} of {results.Length} definitions generated, {results.Count(r => !r.Success)} failed.");
        }

        return results.All(r => r.Success) ? Ok : Invalid;
    }

    private static async Task<ComponentGenerator?> GeneratorAsync(Options options, TextWriter stderr)
    {
        StyleProfile profile = new();
        if (options.Profile is string profilePath)
        {
            try
            {
                profile = StyleProfile.Parse(await File.ReadAllTextAsync(profilePath).ConfigureAwait(false));
            }
            catch (JsonException ex)
            {
                Fail(stderr, $"{profilePath}: {ex.Message}");
                return null;
            }
        }

        return new ComponentGenerator(profile);
    }

    /// <summary>Generates one definition and, unless only validating, writes its files or previews.</summary>
    private static async Task<FileResult> ProcessAsync(ComponentGenerator generator, string file, string outDir, Mode mode, Options options)
    {
        string json;
        GenerationInputs? inputs;
        try
        {
            json = await File.ReadAllTextAsync(file).ConfigureAwait(false);
            inputs = await InputsAsync(file, json, options).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new FileResult(file, false, [], [], ex.Message);
        }

        // Validation runs the whole generation, so it reports every error generation would.
        GenerationResult result = await generator.GenerateAsync(json, inputs).ConfigureAwait(false);
        var written = new List<string>();
        if (result.Success && mode != Mode.Validate)
        {
            Directory.CreateDirectory(outDir);
            IEnumerable<(string Name, byte[] Content)> outputs = mode == Mode.Preview
                ? (await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = !options.NoModel }).ConfigureAwait(false)).Select(p => (PreviewName(p), p.Content))
                : result.Files.Select(f => (f.Name, f.Content));
            foreach ((string name, byte[] content) in outputs)
            {
                string path = Path.GetFullPath(Path.Combine(outDir, name));
                if (!path.StartsWith(outDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                {
                    return new FileResult(file, false, written, result.Issues, $"Refusing to write outside the output directory: {name}");
                }

                await File.WriteAllBytesAsync(path, content).ConfigureAwait(false);
                written.Add(path);
            }
        }

        return new FileResult(file, result.Success, written, result.Issues);
    }

    private static void Report(IEnumerable<FileResult> results, Mode mode, Options options, TextWriter stdout)
    {
        if (options.Json)
        {
            stdout.WriteLine(JsonSerializer.Serialize(
                results.Select(r => mode == Mode.Validate
                    ? (object)new { file = r.File, valid = r.Success, issues = r.Issues, error = r.Error }
                    : new { file = r.File, success = r.Success, files = r.Written, issues = r.Issues, error = r.Error }),
                s_json));
            return;
        }

        foreach (FileResult r in results)
        {
            string outcome = mode == Mode.Validate ? (r.Success ? "valid" : "invalid") : (r.Success ? "generated" : "failed");
            stdout.WriteLine($"{r.File}: {outcome}");
            if (r.Error is not null)
            {
                stdout.WriteLine($"  {r.Error}");
            }

            foreach (string path in r.Written)
            {
                stdout.WriteLine($"  wrote {path}");
            }

            WriteIssues(stdout, r.Issues);
        }
    }

    /// <summary>
    /// The files a definition refers to: the PcbLib of --footprints, or the definition's
    /// symbol.footprintLibrary, and the STEP file of package.body.model, paths relative to the
    /// definition file. A body model that is not there is left out, and generation reports it.
    /// </summary>
    private static async Task<GenerationInputs?> InputsAsync(string file, string json, Options options)
    {
        string folder = Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".";
        ComponentDefinition? definition = DefinitionJson.Parse(json, new IssueList());
        string? path = options.Footprints;
        if (path is null && definition?.Symbol?.FootprintLibrary is { Length: > 0 } relative)
        {
            path = Path.Combine(folder, relative);
        }

        string? model = definition?.Package?.Body?.Model is { Length: > 0 } m ? Path.Combine(folder, m.Trim()) : null;
        byte[]? modelBytes = model is not null && File.Exists(model) ? await File.ReadAllBytesAsync(model).ConfigureAwait(false) : null;
        return path is null && modelBytes is null ? null : new GenerationInputs
        {
            FootprintLibrary = path is null ? null : await File.ReadAllBytesAsync(path).ConfigureAwait(false),
            BodyModel = modelBytes,
        };
    }

    /// <summary>A preview's file name: the symbol or footprint name, its part, and what it shows.</summary>
    private static string PreviewName(PreviewImage p)
    {
        string name = p.Kind == PreviewKind.Model ? Path.GetFileNameWithoutExtension(p.Name) : p.Name;
        string part = p.Part is int n ? $" part {n}" : p.Bottom ? " bottom" : "";
        char[] invalid = [.. Path.GetInvalidFileNameChars(), '/', '\\', ':'];
        string safe = string.Concat($"{name}{part} {p.Kind.ToString().ToLowerInvariant()}".Select(c => invalid.Contains(c) ? '_' : c));
        return safe + (p.MediaType == "image/png" ? ".png" : ".svg");
    }

    private static void WriteIssues(TextWriter stdout, IReadOnlyList<Issue> issues)
    {
        foreach (Issue issue in issues)
        {
            stdout.WriteLine($"  {issue}");
        }
    }

    private static int Reference(TextWriter stdout)
    {
        stdout.Write(ReferenceDocs.Generate());
        return Ok;
    }

    private static int Schema(TextWriter stdout)
    {
        stdout.Write(DefinitionSchema.Generate());
        return Ok;
    }

    private static int Families(Options options, TextWriter stdout)
    {
        var families = PackageFamilies.All.Select(f => new
        {
            id = f.Id,
            title = f.Title,
            description = f.Description,
            twoTerminal = f.IsTwoTerminal,
            dimensions = f.Dimensions.Select(d => new { name = d.Name, description = d.Description, required = d.Required }),
            parameters = f.Parameters.Select(p => new { name = p.Name, type = p.Type.ToString(), description = p.Description, required = p.Required, allowed = p.Allowed }),
        }).ToList();
        if (options.Json)
        {
            stdout.WriteLine(JsonSerializer.Serialize(families, s_json));
            return Ok;
        }

        foreach (PackageFamily f in PackageFamilies.All)
        {
            stdout.WriteLine($"{f.Id}: {f.Title}");
            foreach (DimensionSpec d in f.Dimensions)
            {
                stdout.WriteLine($"  {d.Name,-4} {(d.Required ? "" : "(optional) ")}{d.Description}");
            }

            foreach (ParameterSpec p in f.Parameters)
            {
                stdout.WriteLine($"  {p.Name} ({p.Type}{(p.Required ? "" : ", optional")}) {p.Description}");
            }
        }

        return Ok;
    }

    private static int Profile(TextWriter stdout)
    {
        stdout.WriteLine(new StyleProfile().ToJson());
        return Ok;
    }

    private static async Task<int> InspectAsync(Options options, TextWriter stdout, TextWriter stderr)
    {
        if (options.Files.Count != 1)
        {
            return Fail(stderr, "Give one PcbLib or SchLib file.");
        }

        var dump = new AltiumTextDump.Options(IncludeDefaults: options.All);
        string path = options.Files[0];
        switch (Path.GetExtension(path).ToLowerInvariant())
        {
            case ".pcblib":
                stdout.Write(AltiumTextDump.Dump((PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(path).ConfigureAwait(false), dump));
                return Ok;
            case ".schlib":
                stdout.Write(AltiumTextDump.Dump((SchLibrary)await AltiumLibrary.OpenSchLibAsync(path).ConfigureAwait(false), dump));
                return Ok;
            default:
                return Fail(stderr, $"Not a PcbLib or SchLib: {path}");
        }
    }

    /// <summary>The largest pin file import reads.</summary>
    private const long MaxImportBytes = 256L * 1024 * 1024;

    private static int Import(Options options, TextWriter stdout, TextWriter stderr)
    {
        if (options.Files.Count != 1)
        {
            return Fail(stderr, "Give one pin file to import.");
        }

        string path = options.Files[0];
        if (new FileInfo(path).Length > MaxImportBytes)
        {
            return Fail(stderr, $"{path} is larger than the {MaxImportBytes / (1024 * 1024)} MiB import reads.");
        }

        var file = new ImportFile(Path.GetFileName(path), File.ReadAllBytes(path));
        PinImporter? importer = options.Importer is null ? PinImporters.Detect(file) : PinImporters.Find(options.Importer);
        string folder = Path.GetDirectoryName(Path.GetFullPath(path))!;
        var companions = (importer?.Companions ?? [])
            .Select(name => Path.Combine(folder, name))
            .Where(File.Exists)
            .Where(p => new FileInfo(p).Length <= MaxImportBytes)
            .Select(p => new ImportFile(Path.GetFileName(p), File.ReadAllBytes(p)))
            .ToList();
        ImportResult result = PinImporters.Import(file, companions, options.Importer);

        string outDir = Path.GetFullPath(options.Output ?? Directory.GetCurrentDirectory());
        IReadOnlyList<string> names = PinImporters.FileNames(result.Parts);
        var written = new List<string>();
        if (result.Success)
        {
            Directory.CreateDirectory(outDir);
            for (int i = 0; i < result.Parts.Count; i++)
            {
                ImportedPart part = options.Manufacturer is { Length: > 0 } m ? result.Parts[i] with { Manufacturer = m } : result.Parts[i];
                string target = Path.Combine(outDir, names[i] + ".json");
                File.WriteAllText(target, PinImporters.ToDefinition(part).ToJsonString(s_json) + "\n");
                written.Add(target);
            }
        }

        if (options.Json)
        {
            var report = new JsonObject
            {
                ["importer"] = result.Importer,
                ["success"] = result.Success,
                ["parts"] = new JsonArray([.. result.Parts.Select((p, i) => (JsonNode)new JsonObject
                {
                    ["partNumber"] = p.PartNumber,
                    ["package"] = p.Package,
                    ["pins"] = p.Pins.Count,
                    ["file"] = i < written.Count ? written[i] : null,
                })]),
                ["issues"] = JsonSerializer.SerializeToNode(result.Issues, s_json),
            };
            stdout.WriteLine(report.ToJsonString(s_json));
        }
        else
        {
            if (result.Importer is not null && PinImporters.Find(result.Importer) is PinImporter used)
            {
                stdout.WriteLine($"{path}: read as {used.Name}.");
            }

            for (int i = 0; i < written.Count; i++)
            {
                ImportedPart p = result.Parts[i];
                stdout.WriteLine($"  {p.PartNumber}{(p.Package is null ? "" : $" ({p.Package})")}: {p.Pins.Count} pins -> {written[i]}");
            }

            WriteIssues(stdout, result.Issues);
        }

        return result.Success ? Ok : Invalid;
    }

    private static int Importers(Options options, TextWriter stdout)
    {
        if (options.Json)
        {
            var list = new JsonArray([.. PinImporters.All.Select(i => (JsonNode)new JsonObject { ["id"] = i.Id, ["name"] = i.Name, ["files"] = i.Files })]);
            stdout.WriteLine(list.ToJsonString(s_json));
            return Ok;
        }

        foreach (PinImporter i in PinImporters.All)
        {
            stdout.WriteLine($"{i.Id,-12} {i.Name}\n             {i.Files}");
        }

        return Ok;
    }

    private sealed class Options
    {
        public List<string> Files { get; } = [];

        public string? Output { get; private set; }

        public string? Profile { get; private set; }

        public bool Json { get; private set; }

        public bool All { get; private set; }

        public bool NoModel { get; private set; }

        public string? Footprints { get; private set; }

        public int? Jobs { get; private set; }

        public string? Importer { get; private set; }

        public string? Manufacturer { get; private set; }

        public static Options Parse(string[] args, out string? error)
        {
            var o = new Options();
            error = null;
            for (int i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "-o" or "--output":
                        if (++i >= args.Length)
                        {
                            error = "-o needs a directory.";
                            return o;
                        }

                        o.Output = args[i];
                        break;
                    case "--profile":
                        if (++i >= args.Length)
                        {
                            error = "--profile needs a file.";
                            return o;
                        }

                        o.Profile = args[i];
                        break;
                    case "--footprints":
                        if (++i >= args.Length)
                        {
                            error = "--footprints needs a PcbLib file.";
                            return o;
                        }

                        o.Footprints = args[i];
                        break;
                    case "--jobs":
                        if (++i >= args.Length || !int.TryParse(args[i], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int jobs) || jobs < 1)
                        {
                            error = "--jobs needs a whole number of at least 1.";
                            return o;
                        }

                        o.Jobs = jobs;
                        break;
                    case "--importer":
                        if (++i >= args.Length)
                        {
                            error = "--importer needs an importer id (see ocgen importers).";
                            return o;
                        }

                        o.Importer = args[i];
                        break;
                    case "--manufacturer":
                        if (++i >= args.Length)
                        {
                            error = "--manufacturer needs a name.";
                            return o;
                        }

                        o.Manufacturer = args[i];
                        break;
                    case "--json":
                        o.Json = true;
                        break;
                    case "--no-model":
                        o.NoModel = true;
                        break;
                    case "--all":
                        o.All = true;
                        break;
                    default:
                        if (args[i].StartsWith('-'))
                        {
                            error = $"Unknown option '{args[i]}'.";
                            return o;
                        }

                        o.Files.Add(args[i]);
                        break;
                }
            }

            return o;
        }
    }
}
