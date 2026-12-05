using OriginalCircuit.Eda.ComponentGenerator.Definitions;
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
          ocgen preview <definition.json>... [-o <dir>] [--profile <profile.json>] [--no-model]
              Draw what each definition generates: SVG of every symbol part and footprint, PNG of the 3D model.
          ocgen validate <definition.json>... [--profile <profile.json>] [--json]
              Check definitions without generating.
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
                "generate" => await GenerateAsync(options, stdout, stderr, write: true).ConfigureAwait(false),
                "preview" => await GenerateAsync(options, stdout, stderr, write: true, preview: true).ConfigureAwait(false),
                "validate" => await GenerateAsync(options, stdout, stderr, write: false).ConfigureAwait(false),
                "families" => Families(options, stdout),
                "profile" => Profile(stdout),
                "schema" => Schema(stdout),
                "reference" => Reference(stdout),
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

    private static async Task<int> GenerateAsync(Options options, TextWriter stdout, TextWriter stderr, bool write, bool preview = false)
    {
        if (options.Files.Count == 0)
        {
            return Fail(stderr, "Give at least one definition file.");
        }

        StyleProfile profile = new();
        if (options.Profile is string profilePath)
        {
            try
            {
                profile = StyleProfile.Parse(await File.ReadAllTextAsync(profilePath).ConfigureAwait(false));
            }
            catch (JsonException ex)
            {
                return Fail(stderr, $"{profilePath}: {ex.Message}");
            }
        }

        var generator = new ComponentGenerator(profile);
        string outDir = Path.GetFullPath(options.Output ?? Directory.GetCurrentDirectory());
        bool anyInvalid = false;
        var results = new List<object>();
        foreach (string file in options.Files)
        {
            string json = await File.ReadAllTextAsync(file).ConfigureAwait(false);
            if (!write)
            {
                IReadOnlyList<Issue> issues = generator.Validate(json);
                bool valid = issues.All(i => i.Severity != IssueSeverity.Error);
                anyInvalid |= !valid;
                results.Add(new { file, valid, issues });
                if (!options.Json)
                {
                    stdout.WriteLine($"{file}: {(valid ? "valid" : "invalid")}");
                    WriteIssues(stdout, issues);
                }

                continue;
            }

            GenerationInputs? inputs = await InputsAsync(file, json, options).ConfigureAwait(false);
            GenerationResult result = await generator.GenerateAsync(json, inputs).ConfigureAwait(false);
            anyInvalid |= !result.Success;
            var written = new List<string>();
            if (result.Success)
            {
                Directory.CreateDirectory(outDir);
                IEnumerable<(string Name, byte[] Content)> outputs = preview
                    ? (await PreviewRenderer.RenderAsync(result.Files, new PreviewOptions { Model = !options.NoModel }).ConfigureAwait(false)).Select(p => (PreviewName(p), p.Content))
                    : result.Files.Select(f => (f.Name, f.Content));
                foreach ((string name, byte[] content) in outputs)
                {
                    string path = Path.GetFullPath(Path.Combine(outDir, name));
                    if (!path.StartsWith(outDir.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                    {
                        return Fail(stderr, $"Refusing to write outside the output directory: {name}");
                    }

                    await File.WriteAllBytesAsync(path, content).ConfigureAwait(false);
                    written.Add(path);
                }
            }

            results.Add(new { file, success = result.Success, files = written, issues = result.Issues });
            if (!options.Json)
            {
                stdout.WriteLine($"{file}: {(result.Success ? "generated" : "failed")}");
                foreach (string path in written)
                {
                    stdout.WriteLine($"  wrote {path}");
                }

                WriteIssues(stdout, result.Issues);
            }
        }

        if (options.Json)
        {
            stdout.WriteLine(JsonSerializer.Serialize(results, s_json));
        }

        return anyInvalid ? Invalid : Ok;
    }

    /// <summary>
    /// The files a definition refers to: the PcbLib of --footprints, or the definition's
    /// symbol.footprintLibrary, a path relative to the definition file.
    /// </summary>
    private static async Task<GenerationInputs?> InputsAsync(string file, string json, Options options)
    {
        string? path = options.Footprints;
        if (path is null)
        {
            ComponentDefinition? definition = DefinitionJson.Parse(json, new IssueList());
            if (definition?.Symbol?.FootprintLibrary is { Length: > 0 } relative)
            {
                path = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".", relative);
            }
        }

        return path is null ? null : new GenerationInputs { FootprintLibrary = await File.ReadAllBytesAsync(path).ConfigureAwait(false) };
    }

    /// <summary>A preview's file name: the symbol or footprint name, its part, and what it shows.</summary>
    private static string PreviewName(PreviewImage p)
    {
        string name = p.Kind == PreviewKind.Model ? Path.GetFileNameWithoutExtension(p.Name) : p.Name;
        string part = p.Part is int n ? $" part {n}" : "";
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

    private sealed class Options
    {
        public List<string> Files { get; } = [];

        public string? Output { get; private set; }

        public string? Profile { get; private set; }

        public bool Json { get; private set; }

        public bool All { get; private set; }

        public bool NoModel { get; private set; }

        public string? Footprints { get; private set; }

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
