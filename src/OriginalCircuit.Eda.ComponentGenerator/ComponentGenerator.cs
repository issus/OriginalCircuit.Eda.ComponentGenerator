using System.Globalization;
using System.Text;
using OriginalCircuit.Altium;
using OriginalCircuit.Altium.Models.Pcb;
using OriginalCircuit.Eda.ComponentGenerator.Altium;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator;

/// <summary>
/// Generates a component's library files from its JSON definition: the SchLib, the PcbLib (the
/// manufacturer land pattern and the IPC-7351 least, nominal and most density levels, each with
/// the embedded 3D body), the standalone STEP model, a manifest and a report. Each output is
/// independent and generated only when asked for. Hosts call only this class.
/// </summary>
public sealed class ComponentGenerator
{
    private readonly StyleProfile _profile;

    /// <summary>Creates a generator with a style profile (default: the built-in Celestial v3 profile).</summary>
    public ComponentGenerator(StyleProfile? profile = null) => _profile = profile ?? new StyleProfile();

    /// <summary>The generator's version.</summary>
    public static string Version { get; } = typeof(ComponentGenerator).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";

    /// <summary>Checks a definition without generating anything.</summary>
    public IReadOnlyList<Issue> Validate(string json)
    {
        var issues = new IssueList();
        ComponentDefinition? definition = DefinitionJson.Parse(json, issues);
        if (definition is not null)
        {
            Check(definition, issues);
        }

        return issues.All;
    }

    /// <summary>Generates the requested outputs from a definition's JSON.</summary>
    public Task<GenerationResult> GenerateAsync(string json, CancellationToken cancellationToken = default) =>
        GenerateAsync(json, null, cancellationToken);

    /// <summary>Generates the requested outputs from a definition's JSON, with files the host supplies.</summary>
    public async Task<GenerationResult> GenerateAsync(string json, GenerationInputs? inputs, CancellationToken cancellationToken = default)
    {
        var issues = new IssueList();
        ComponentDefinition? definition = DefinitionJson.Parse(json, issues);
        return definition is null
            ? new GenerationResult(issues.All, [], null)
            : await GenerateAsync(definition, inputs, issues, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Generates the requested outputs from a parsed definition.</summary>
    public Task<GenerationResult> GenerateAsync(ComponentDefinition definition, CancellationToken cancellationToken = default) =>
        GenerateAsync(definition, null, new IssueList(), cancellationToken);

    /// <summary>Generates the requested outputs from a parsed definition, with files the host supplies.</summary>
    public Task<GenerationResult> GenerateAsync(ComponentDefinition definition, GenerationInputs? inputs, CancellationToken cancellationToken = default) =>
        GenerateAsync(definition, inputs, new IssueList(), cancellationToken);

    private async Task<GenerationResult> GenerateAsync(ComponentDefinition definition, GenerationInputs? inputs, IssueList issues, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(definition);
        Check(definition, issues);
        if (issues.HasErrors)
        {
            return new GenerationResult(issues.All, [], null);
        }

        WarnLongManufacturer(definition, issues);

        // Every identifier in the output derives from the definition's canonical JSON, so the same
        // definition (however it was formatted) gives the same ids. The symbol library's derive from
        // the definition without its package, land patterns and orientation (and from the footprint
        // links it writes, below): one symbol made with several packages writes the same SchLib
        // whenever its content is the same (request 20261221-2330 item 4).
        ComponentDefinition symbolInput = new()
        {
            SchemaVersion = definition.SchemaVersion,
            Outputs = [OutputKind.SchLib],
            Part = definition.Part,
            Pins = definition.Pins,
            Symbol = definition.Symbol,
        };
        string symbolSeed = DefinitionJson.Write(symbolInput);
        string inputHash = DeterministicIds.SeedFrom(DefinitionJson.Write(definition));

        // The footprint library's ids derive only from what its footprints are made from (the
        // package, its land patterns and orientation, the maker and category that name it), not the
        // rest of the part: two parts sharing a package write the same PcbLib (request 20261213-1430).
        var packageIds = new DeterministicIds(DeterministicIds.SeedFrom(DefinitionJson.Write(new ComponentDefinition
        {
            SchemaVersion = definition.SchemaVersion,
            Outputs = [.. definition.Outputs.Where(o => o is OutputKind.PcbLib or OutputKind.Step)],
            Part = new PartInfo { Manufacturer = definition.Part.Manufacturer, Category = definition.Part.Category },
            Package = definition.Package,
            LandPatterns = definition.LandPatterns,
            Orientation = definition.Orientation,
        })));
        var files = new List<GeneratedFile>();
        var report = new List<string>();
        var footprints = new List<ManifestFootprint>();
        ManifestPackage? manifestPackage = null;
        IReadOnlyList<Footprint>? generatedFootprints = null;
        IReadOnlyDictionary<string, string> folded = new Dictionary<string, string>();
        string category = definition.Part.Category ?? "";

        if (definition.Wants(OutputKind.PcbLib) || definition.Wants(OutputKind.Step))
        {
            PackageOutputs? package = BuildPackage(definition, inputs, issues, report);
            if (package is not null)
            {
                manifestPackage = new ManifestPackage(definition.Package!.Family, definition.Package.Name, definition.Package.Code, package.BaseName)
                {
                    Body = package.Body switch
                    {
                        null => null,
                        { External: { } x } => new ManifestBody("external", x.Path, x.Sha256, x.Bytes),
                        _ => new ManifestBody("template"),
                    },
                };
                if (definition.Wants(OutputKind.PcbLib) && package.Footprints.Count > 0 && CheckFootprintNames(definition.Package!, package.BaseName, package.Footprints, issues))
                {
                    var library = PcbLibWriter.Build(package.Footprints, _profile.Altium, packageIds);
                    byte[] bytes = await PcbLibWriter.ToBytesAsync(library, cancellationToken).ConfigureAwait(false);
                    string name = Names.File(_profile.Naming.PcbLibFileTemplate, category, new Dictionary<string, string?> { ["footprint"] = package.BaseName });
                    files.Add(new GeneratedFile(GeneratedFileKind.PcbLib, name, bytes));
                    generatedFootprints = package.Footprints;
                    folded = package.Folded;
                    footprints.AddRange(package.Footprints.Select(f => new ManifestFootprint(f.Name, f.Variant.Id(), f.Pads.Count, f.Height, f.Body?.ModelName is string m ? m + ".step" : null)));
                }

                if (definition.Wants(OutputKind.Step))
                {
                    if (package.Body is null)
                    {
                        // A template that failed has reported why as an error; otherwise say why there is no model.
                        if (!BodyGenerator.Supports(definition.Package!.Family))
                        {
                            issues.Error("package.family", $"No 3D body template for '{definition.Package!.Family}', so no STEP model can be generated.");
                        }
                        else if (!issues.HasErrors)
                        {
                            issues.Error("outputs", "No STEP model could be generated for this package; see the warnings.");
                        }
                    }
                    else
                    {
                        // The body does not depend on the pads' names: footprints of one package with different
                        // pinouts share it, so it is named without the pinout.
                        string name = Names.File(_profile.Naming.StepFileTemplate, category, new Dictionary<string, string?> { ["footprint"] = package.Body.ModelName });
                        files.Add(new GeneratedFile(GeneratedFileKind.Step, name, Encoding.UTF8.GetBytes(package.Body.StepText)));
                    }
                }
            }
        }

        ManifestSymbol? manifestSymbol = null;
        if (definition.Wants(OutputKind.SchLib))
        {
            SymbolResult? symbol = SymbolGenerator.Generate(definition, _profile, issues);
            if (symbol is not null)
            {
                report.AddRange(symbol.Notes);
                IReadOnlyList<Footprint> linked = generatedFootprints ?? [];
                if (linked.Count > 0)
                {
                    foreach (Footprint fp in linked)
                    {
                        CheckPinsAgainstPads(symbol.Symbol, fp.Name, fp.Pads.Select(p => p.Designator), "pins", issues, folded);
                    }
                }
                else if (inputs?.FootprintLibrary is byte[] existing)
                {
                    await CheckExistingFootprintAsync(definition, symbol.Symbol, existing, issues, cancellationToken).ConfigureAwait(false);
                }

                var links = FootprintLinks(definition, linked);
                var ids = new DeterministicIds(DeterministicIds.SeedFrom(symbolSeed + "\n" + string.Join("\n", links.Select(l => $"{l.Name}|{l.Current}"))));
                var library = SchLibWriter.Build(symbol.Symbol, links, ids);
                byte[] bytes = await SchLibWriter.ToBytesAsync(library, cancellationToken).ConfigureAwait(false);
                string name = Names.File(_profile.Naming.SchLibFileTemplate, category, new Dictionary<string, string?> { ["symbol"] = symbol.Symbol.Name });
                files.Insert(0, new GeneratedFile(GeneratedFileKind.SchLib, name, bytes));
                manifestSymbol = new ManifestSymbol(symbol.Symbol.Name, symbol.Symbol.Parts.Count, symbol.Symbol.DesignatorPrefix);
            }
        }

        if (issues.HasErrors)
        {
            return new GenerationResult(issues.All, [], null);
        }

        var manifest = new Manifest
        {
            Generator = new ManifestGenerator("ocgen", Version),
            Profile = new ManifestProfile(_profile.Name, _profile.Version, _profile.Footprint.IpcDataSet),
            InputHash = inputHash,
            Part = new ManifestPart(definition.Part.Manufacturer, definition.Part.PartNumber, definition.Part.Description, definition.Part.Category),
            Package = manifestPackage,
            Files = files.Select(f => new ManifestFile(f.Kind, f.Name)).ToList(),
            Symbol = manifestSymbol,
            Footprints = footprints,
            Issues = issues.All,
        };
        string stem = Path.GetFileNameWithoutExtension(files.FirstOrDefault()?.Name ?? "component");
        files.Add(new GeneratedFile(GeneratedFileKind.Manifest, stem + ".manifest.json", Encoding.UTF8.GetBytes(manifest.ToJson())));
        files.Add(new GeneratedFile(GeneratedFileKind.Report, stem + ".report.txt", Encoding.UTF8.GetBytes(Report(definition, issues, report))));
        return new GenerationResult(issues.All, files, manifest);
    }

    /// <summary>
    /// A warning when a generated name would spell out a manufacturer with no short form in the
    /// profile, so each part of that maker doesn't name it its own way by hand.
    /// </summary>
    private void WarnLongManufacturer(ComponentDefinition definition, IssueList issues)
    {
        NamingStyle naming = _profile.Naming;
        string? maker = definition.Part.Manufacturer;
        if (!Names.LacksShortForm(maker, naming))
        {
            return;
        }

        PackageDefinition? package = definition.Package;
        bool footprint = (definition.Wants(OutputKind.PcbLib) || definition.Wants(OutputKind.Step)) && package is not null
            && string.IsNullOrWhiteSpace(package.FootprintName) && !string.IsNullOrWhiteSpace(package.Name) && naming.FootprintTemplate.Contains("{mfr}", StringComparison.Ordinal);
        bool symbol = definition.Wants(OutputKind.SchLib) && string.IsNullOrWhiteSpace(definition.Symbol?.Name) && naming.SymbolTemplate.Contains("{mfr}", StringComparison.Ordinal);
        if (footprint || symbol)
        {
            issues.Warning("part.manufacturer", $"The profile has no short form for '{maker!.Trim()}', so names spell it out in full ('{Names.Manufacturer(maker, naming)}'). Add one to the profile's naming.manufacturers so every part of this maker is named alike.");
        }
    }

    /// <summary>
    /// Altium keeps a footprint's name in at most 31 characters (each footprint is stored under its
    /// name, and a compound file storage name is limited to 31). Longer names, and names that would
    /// then agree, cannot be stored, so report them with the room the base name has.
    /// </summary>
    private static bool CheckFootprintNames(PackageDefinition package, string baseName, IReadOnlyList<Footprint> footprints, IssueList issues)
    {
        string at = string.IsNullOrWhiteSpace(package.FootprintName) ? "package.name" : "package.footprintName";
        bool ok = true;
        Footprint[] tooLong = [.. footprints.Where(f => f.Name.Length > Names.MaxFootprintNameLength)];
        if (tooLong.Length > 0)
        {
            int suffix = footprints.Max(f => f.Name.Length - baseName.Length);
            issues.Error(at, $"The footprint names {string.Join(", ", tooLong.Select(f => $"'{f.Name}' ({f.Name.Length})"))} are longer than the {Names.MaxFootprintNameLength} characters Altium keeps: the base name '{baseName}' is {baseName.Length} characters and may be at most {Names.MaxFootprintNameLength - suffix}. Shorten package.name, package.code or package.footprintName (keep the pin count).");
            ok = false;
        }

        foreach (var same in footprints.GroupBy(f => f.Name.Replace('/', '_'), StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1))
        {
            issues.Error(at, $"The footprint names {string.Join(", ", same.Select(f => $"'{f.Name}'"))} are the same to Altium (which ignores case and stores '/' as '_').");
            ok = false;
        }

        return ok;
    }


    private static void Check(ComponentDefinition definition, IssueList issues) => DefinitionValidator.Validate(definition, issues);

    /// <summary>
    /// The footprints the symbol links to: those generated with it (the manufacturer pattern
    /// current when there is one, else IPC nominal), or the existing footprint a symbol-only
    /// request names.
    /// </summary>
    private static List<SymbolFootprintLink> FootprintLinks(ComponentDefinition definition, IReadOnlyList<Footprint> footprints)
    {
        if (footprints.Count > 0)
        {
            FootprintVariant current = footprints.Any(f => f.Variant == FootprintVariant.Manufacturer) ? FootprintVariant.Manufacturer : FootprintVariant.IpcNominal;
            return footprints.Select(f => new SymbolFootprintLink(f.Name, f.Variant == current)).ToList();
        }

        return definition.Symbol?.Footprint is { Length: > 0 } existing ? [new SymbolFootprintLink(existing.Trim(), true)] : [];
    }

    /// <summary>
    /// The pattern a custom body is built around: each pad that gives its foot stands for the foot
    /// itself (its pad size may not be given, and is copper anyway), sized so the terminal drawn on
    /// it is the foot's nominal size.
    /// </summary>
    private static ManufacturerLandPattern WithFeetForBody(ManufacturerLandPattern pattern)
    {
        if (pattern.Pads is not { } pads || pads.All(p => p.Foot is null))
        {
            return pattern;
        }

        return pattern.WithPads([.. pads.Select(p =>
        {
            if (p.Foot is not { } foot)
            {
                return p;
            }

            Rect2 on = FootprintGenerator.NominalFoot(foot);
            return p.AsLand(Rect2.Centred(on.Centre, on.Width / ThroughHoleBodies.SmdShareOfPad, on.Height / ThroughHoleBodies.SmdShareOfPad));
        })]);
    }

    /// <summary>
    /// The report's lines on pads on the bottom of the board: one for all the footprints where they
    /// have the same ones, else one for those that do.
    /// </summary>
    private static IEnumerable<string> BottomPads(IReadOnlyList<Footprint> footprints)
    {
        static string List(Footprint f) => string.Join(", ", f.Pads.Where(p => p.Bottom).GroupBy(p => p.Designator, StringComparer.Ordinal)
            .OrderBy(g => g.Key, NaturalComparer.Instance).Select(g => g.Count() > 1 ? $"{g.Key} (x{g.Count()})" : g.Key));
        foreach (IGrouping<string, Footprint> g in footprints.GroupBy(List, StringComparer.Ordinal).Where(g => g.Key.Length > 0))
        {
            string where = g.Count() == footprints.Count ? "" : $" of {string.Join(", ", g.Select(f => f.Name))}";
            yield return $"bottom pads{where}: {g.Key}, on the bottom of the board (copper, solder mask and paste), placed as seen from the top";
        }
    }

    /// <summary>
    /// Warns of each pair of pads of different numbers whose copper overlaps or touches, outline
    /// against outline: a custom pad's shape, not its bounds, which an L-shaped pad's neighbours lie
    /// within (request 20261214-2210).
    /// </summary>
    private static void WarnOverlappingPads(Footprint footprint, IssueList issues)
    {
        static IReadOnlyList<Vec2> Shape(Pad p) => p.PlacedOutline ?? (Math.Abs(Math.IEEERemainder(p.Rotation, 90)) < 1e-9
            ? p.Bounds.Corners
            : [.. Rect2.Centred(Vec2.Zero, p.Width, p.Height).Corners.Select(v => Rotation.FromDegrees(p.Rotation).Apply(v) + p.Centre)]);
        // Round and rounded pads on the axes are measured truly, so diagonal neighbours whose bounds
        // overlap at the corners (a TO-46's leads a quarter turn apart) are not flagged.
        static bool Square(Pad p) => p.PlacedOutline is null && Math.Abs(Math.IEEERemainder(p.Rotation, 90)) < 1e-9;
        static double Gap(Pad a, Pad b) => Square(a) && Square(b) ? FootprintGenerator.PadGap(a, b) : Polygon2.Distance(Shape(a), Shape(b));
        var pairs = new List<string>();
        IReadOnlyList<Pad> pads = footprint.Pads;
        for (int i = 0; i < pads.Count; i++)
        {
            for (int j = i + 1; j < pads.Count; j++)
            {
                if (pads[i].Designator != pads[j].Designator && pads[i].SharesSide(pads[j]) && pads[i].Bounds.Inflate(1e-6).Overlaps(pads[j].Bounds) && Gap(pads[i], pads[j]) < 1e-6)
                {
                    pairs.Add($"{pads[i].Designator} and {pads[j].Designator}");
                }
            }
        }

        if (pairs.Count > 0)
        {
            issues.Warning("package", $"{footprint.Name}: pads of different numbers overlap ({string.Join("; ", pairs.Distinct(StringComparer.Ordinal))}): one land must be one pad, and separate pads must not touch.");
        }
    }

    /// <summary>
    /// Every symbol pin must have a pad of its number on every footprint; a numbered pad with no
    /// pin is reported too (a thermal pad left off the symbol is usually a mistake), except a
    /// mechanical pad (MP), which is no pin.
    /// </summary>
    private static void CheckPinsAgainstPads(Symbol symbol, string footprint, IEnumerable<string> padDesignators, string path, IssueList issues, IReadOnlyDictionary<string, string>? folded = null)
    {
        var pins = symbol.AllPins.Select(p => p.Number).ToHashSet(StringComparer.Ordinal);
        var pads = padDesignators.Where(d => !string.IsNullOrEmpty(d)).ToHashSet(StringComparer.Ordinal);
        var noPad = pins.Where(p => !pads.Contains(p)).Order(NaturalComparer.Instance).ToList();
        var noPin = pads.Where(p => !pins.Contains(p) && p != PackageGeometry.MechanicalDesignator).Order(NaturalComparer.Instance).ToList();
        if (noPad.Count > 0)
        {
            var joined = noPad.Where(p => folded?.ContainsKey(p) == true).ToList();
            string why = joined.Count == 0 ? "" : $" Pin{(joined.Count > 1 ? "s" : "")} {string.Join(", ", joined.Select(p => $"{p} (one land with pad {folded![p]})"))} share{(joined.Count > 1 ? "" : "s")} a pad, numbered with the lowest of its numbers (one pad per land): give the symbol one pin for each such pad.";
            issues.Error(path, $"{footprint}: no pad for pin{(noPad.Count > 1 ? "s" : "")} {string.Join(", ", noPad)}.{why}");
        }

        if (noPin.Count > 0)
        {
            issues.Warning(path, $"{footprint}: pad{(noPin.Count > 1 ? "s" : "")} {string.Join(", ", noPin)} {(noPin.Count > 1 ? "have" : "has")} no symbol pin.");
        }
    }

    /// <summary>
    /// Checks a symbol-only request's pins against the existing footprint it names, in a PcbLib
    /// the host supplied. The library is untrusted input: a file that cannot be read is an error.
    /// </summary>
    private static async Task CheckExistingFootprintAsync(ComponentDefinition definition, Symbol symbol, byte[] libraryBytes, IssueList issues, CancellationToken cancellationToken)
    {
        PcbLibrary library;
        try
        {
            using var stream = new MemoryStream(libraryBytes, writable: false);
            library = (PcbLibrary)await AltiumLibrary.OpenPcbLibAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Untrusted input: any failure to read the library is reported, never thrown.
        catch (Exception ex) when (ex is not OperationCanceledException)
#pragma warning restore CA1031
        {
            issues.Error("symbol.footprintLibrary", $"The footprint library could not be read as a PcbLib: {ex.Message}");
            return;
        }

        var components = library.Components.Cast<PcbComponent>().ToList();
        string? wanted = definition.Symbol?.Footprint?.Trim();

        // Unnamed, several footprints that are land patterns of one package (the manufacturer's and
        // the IPC levels, request 20261219-1030) share their pad numbers: check against those.
        static string Pads(PcbComponent c) => string.Join("\n", c.Pads.Select(p => p.Designator ?? "").Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));
        bool alike = components.Count > 1 && components.Select(Pads).Distinct(StringComparer.Ordinal).Count() == 1;
        PcbComponent? footprint = wanted is { Length: > 0 }
            ? components.FirstOrDefault(c => string.Equals(c.Name, wanted, StringComparison.OrdinalIgnoreCase))
            : components.Count == 1 || alike ? components[0] : null;
        if (footprint is null)
        {
            issues.Error("symbol.footprint", wanted is { Length: > 0 }
                ? $"The footprint library has no footprint '{wanted}'. It holds: {string.Join(", ", components.Select(c => c.Name).Take(20))}."
                : $"Name the footprint to check the pins against in symbol.footprint: the library holds footprints with different pads ({string.Join(", ", components.Select(c => c.Name).Take(20))}).");
            return;
        }

        CheckPinsAgainstPads(symbol, footprint.Name, footprint.Pads.Select(p => p.Designator ?? ""), "pins", issues);
    }

    private sealed record PackageOutputs(string BaseName, BodyResult? Body, IReadOnlyList<Footprint> Footprints)
    {
        /// <summary>Pin numbers folded into another pad (one pad per land), mapped to it, by the name it ends up with.</summary>
        public IReadOnlyDictionary<string, string> Folded { get; init; } = new Dictionary<string, string>();
    }

    private PackageOutputs? BuildPackage(ComponentDefinition definition, GenerationInputs? inputs, IssueList issues, List<string> report)
    {
        PackageDefinition package = definition.Package!;
        PackageFamily family = PackageFamilies.Find(package.Family)!;
        PackageGeometry? geometry = family.Describe(package, issues);
        if (geometry is null)
        {
            return null;
        }

        // A family may name the pads when the definition doesn't (an LED's K and A); the
        // definition's own pinout always wins. Set before naming, so the names carry it.
        if (package.Pinout is not { Count: > 0 } && family.DefaultPinout(package) is { Count: > 0 } named)
        {
            package.Pinout = named;
        }

        // The house style names a polarised capacitor's pads A (positive, pin 1) and K, as a
        // diode's, unless the definition's pins are numbered otherwise. Those pads keep the
        // package's shared name: no AK suffix, whether the pinout is assumed or given.
        bool capacitorPads = false;
        if (_profile.Footprint.AnodeCathodeCapacitorPads && family.IsPolarisedCapacitor(package))
        {
            var numbers = (definition.Pins ?? []).Select(p => p.Number.Trim()).ToHashSet(StringComparer.Ordinal);
            if (package.Pinout is not { Count: > 0 } && (numbers.Count == 0 || numbers.SetEquals(["A", "K"])))
            {
                // A pad under the body (an SP-Cap GX-L's centre terminal) is a second cathode.
                package.Pinout = new Dictionary<string, string>(StringComparer.Ordinal) { ["1"] = "A", ["2"] = "K" };
                for (int i = 0; i < (package.ExposedPads?.Count ?? 0); i++)
                {
                    package.Pinout[package.ExposedPads![i].Number?.Trim() ?? (3 + i).ToString(CultureInfo.InvariantCulture)] = "K";
                }
            }
            else if (package.Pinout is not { Count: > 0 })
            {
                issues.Info("pins", $"The pads stay numbered to match the pins ({string.Join(", ", numbers.Order(NaturalComparer.Instance))}): number the pins A and K to name a polarised capacitor's pads A and K.");
            }

            capacitorPads = package.Pinout is { Count: >= 2 } given && given.GetValueOrDefault("1")?.Trim() == "A" && given.GetValueOrDefault("2")?.Trim() == "K"
                && given.Where(kv => kv.Key is not "1" and not "2").All(kv => kv.Value.Trim() == "K");
        }

        string? baseName = Names.FootprintBase(definition, family, _profile.Naming, withPinout: !capacitorPads);
        if (string.IsNullOrWhiteSpace(baseName))
        {
            issues.Error("package.name", "The footprint needs a name: give package.name (the manufacturer's package name) or package.footprintName.");
            return null;
        }

        // Names write the drawing code short (POD-00000098 as POD-98; request 20261211-0515): the
        // description and the report keep it whole, so the drawing can still be found.
        string? fullCode = package.Code?.Trim() is { Length: > 0 } asGiven && Names.Code(package, _profile.Naming) != asGiven ? asGiven : null;
        if (fullCode is not null)
        {
            report.Add($"name: drawing code {fullCode} written {Names.Code(package, _profile.Naming)} in names (package.codeVerbatim keeps it as given)");
        }

        // The 3D body is the same whatever the pads are called, so its name leaves the pinout out.
        string modelName = Names.FootprintBase(definition, family, _profile.Naming, withPinout: false) ?? baseName;

        if (inputs?.BodyModel is not null && package.Body?.Model is not { Length: > 0 })
        {
            issues.Warning("package.body.model", "A body model was supplied but the definition names none in package.body.model: it is ignored.");
        }

        BodyResult? body = null;
        if (package.Body?.Model is { Length: > 0 } modelPath)
        {
            // A body modelled outside the generator replaces the template; the host supplies the file.
            if (inputs?.BodyModel is not byte[] model)
            {
                issues.Error("package.body.model", $"The body model '{modelPath}' was not supplied: the CLI reads it relative to the definition file (check that it is there); the web service takes it as the bodyModel upload.");
                return null;
            }

            if (package.Body.TopPads is { Count: > 0 })
            {
                issues.Error("package.body.topPads", "Top pads go on a template body: model them in the body model instead.");
                return null;
            }

            if (package.Body.LeadCombs is { Count: > 0 })
            {
                issues.Error("package.body.leadCombs", "Lead combs go on a template body: model them in the body model instead.");
                return null;
            }

            if (package.Body.TabSlots is { Count: > 0 })
            {
                issues.Error("package.body.tabSlots", "Tab slots go on a template body: model them in the body model instead.");
                return null;
            }

            body = ExternalBody.Load(model, modelPath.Trim(), modelName, geometry, issues);
            if (body is null)
            {
                return null;
            }

            report.AddRange(body.Notes.Select(n => $"body: {n}"));
        }
        else if (BodyGenerator.Supports(package.Family))
        {
            // Bodies built around the pads (custom outlines) take the manufacturer's, in IPC zero
            // orientation. The templates stand on the board: nothing of theirs reaches a pad under it.
            IReadOnlyList<Pad>? pads = definition.LandPatterns?.Manufacturer is ManufacturerLandPattern mfr
                ? [.. LandPatterns.FromManufacturer(geometry, WithFeetForBody(mfr), _profile.Footprint, new IssueList()).Pads.Where(p => !p.Bottom)]
                : null;
            body = BodyGenerator.Generate(package, modelName, issues, pads);
            report.AddRange(body?.Notes.Select(n => $"body: {n}") ?? []);
        }
        else
        {
            issues.Warning("package.family", $"No 3D body template for '{package.Family}': the footprints have no 3D body.");
        }

        if (!definition.Wants(OutputKind.PcbLib))
        {
            return new PackageOutputs(baseName, body, []);
        }

        Rotation? rotation = Orientation.Resolve(definition.Orientation, family.Pin1OnSide(package), new IssueList());
        if (rotation is null)
        {
            // The validator has already reported a missing orientation; report a mismatched one here.
            Orientation.Resolve(definition.Orientation, family.Pin1OnSide(package), issues);
            return null;
        }

        FootprintBody? footprintBody = body is null ? null : new FootprintBody(
            body.ModelName,
            body.OpaqueStepText ?? body.StepText,
            FootprintGraphics.BodyOutline(geometry),
            geometry.Standoff,
            Math.Max(body.Height, geometry.Height))
        {
            Colour = _profile.Footprint.BodyColour,

            // A translucent lens is a body of its own: Altium sets opacity per body (request
            // 20261214-0900). Its outline and heights are its own bounds.
            Lenses = [.. body.Lenses.Select(l => new FootprintBody(
                $"{body.ModelName} {l.Suffix}",
                l.StepText,
                [new Vec2(l.Min.X, l.Min.Y), new Vec2(l.Max.X, l.Min.Y), new Vec2(l.Max.X, l.Max.Y), new Vec2(l.Min.X, l.Max.Y)],
                l.Min.Z,
                l.Max.Z)
            {
                Colour = _profile.Footprint.BodyColour,
                Opacity = l.Opacity,
            })],
        };
        foreach (BodyLens lens in body?.Lenses ?? [])
        {
            report.Add(FormattableString.Invariant($"3D: the lens is a body of its own, {body!.ModelName} {lens.Suffix}, at opacity {lens.Opacity} (Altium sets opacity per body)"));
        }

        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(geometry, baseName, definition.LandPatterns?.Manufacturer, rotation.Value, _profile, issues, footprintBody, package.Pinout);
        if (body is not null && package.Family == "cfp" && package.Params is not null && package.Params.TryGetValue("leads", out System.Text.Json.JsonElement leads) && leads.ValueKind == System.Text.Json.JsonValueKind.String && leads.GetString() == "straight")
        {
            // Straight CFP leads stand in the air as shipped; the lands are for them formed (request
            // 20261221-2000 item 2), so the body's contacts are not checked against them.
            issues.Info("package.params.leads", "The 3D body shows the leads straight, as shipped; the lands are for them formed as E and L give them.");
        }
        else if (body is not null)
        {
            CheckTerminals(body, results, rotation.Value, issues);
        }

        string size = string.Create(CultureInfo.InvariantCulture, $"{geometry.BodyLength.Nominal:0.##} x {geometry.BodyWidth.Nominal:0.##} x {geometry.Height:0.##} mm");
        var footprints = results.Select(r => r.Footprint with
        {
            Description = $"{package.Description ?? family.TitleFor(package)}, {size}, {(r.HouseRule ? "house through-hole rule from the lead size" : VariantText(r.Footprint.Variant))}{(fullCode is null ? "" : $", drawing {fullCode}")}",
        }).ToList();
        foreach (FootprintResult r in results)
        {
            report.AddRange(r.Notes);
        }

        // A lead joined to an exposed pad is one piece of copper with it, so they must be one net:
        // the same designator, or pins of the same name, each keeping its datasheet number (Vishay
        // PowerPAK MLP: VIN 7 and 8 with paddle 29; request 20261214-1000). Otherwise the copper
        // shorts two nets.
        int joinErrors = issues.All.Count(i => i.Severity == IssueSeverity.Error);
        var pinNames = (definition.Pins ?? []).GroupBy(p => p.Number.Trim(), StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First().Name.Trim(), StringComparer.Ordinal);
        for (int i = 0; i < geometry.ExposedPads.Count; i++)
        {
            ExposedPad ep = geometry.ExposedPads[i];
            string Named(string position) => package.Pinout?.GetValueOrDefault(position)?.Trim() ?? position;
            string? Net(string position) => pinNames.GetValueOrDefault(Named(position));
            var shared = new List<string>();
            // With one pad per land the joined leads become the pad's own number, so they can't short:
            // only names given apart (pinout, checked when the pads are merged) can.
            foreach (string lead in ep.Joins.Where(l => Named(l) != Named(ep.Designator) && !_profile.Footprint.OnePadPerLand))
            {
                if (Net(lead) is string net && Net(ep.Designator) is string padNet && string.Equals(net, padNet, StringComparison.OrdinalIgnoreCase))
                {
                    shared.Add(Named(lead));
                    continue;
                }

                issues.Error($"package.exposedPads[{i}].joins", $"Lead {lead} ({Named(lead)}) is joined to exposed pad {ep.Designator} ({Named(ep.Designator)}), one piece of copper: give their pins the same name (one net, each keeping its number), or name the pads alike through package.pinout (e.g. both D); otherwise they short.");
            }

            if (shared.Count > 0 && !_profile.Footprint.OnePadPerLand)
            {
                report.Add($"pads {string.Join(", ", shared)} and {Named(ep.Designator)} are one piece of copper with their own numbers: wire their pins ({Net(ep.Designator)}) to one net, or the board shorts");
            }
        }

        if (issues.All.Count(i => i.Severity == IssueSeverity.Error) > joinErrors)
        {
            return null;
        }

        // One pad per land (request 20261214-2200, the library's rule #1229): numbers that share a
        // piece of copper become one pad, numbered with the lowest, instead of pads stacked on it.
        Dictionary<string, string>? pinout = package.Pinout;
        var folded = new Dictionary<string, string>(StringComparer.Ordinal);
        if (_profile.Footprint.OnePadPerLand && JoinedPads.Aliases(definition, geometry) is { Count: > 0 } aliases)
        {
            footprints = [.. footprints.Select(f => JoinedPads.Merge(f, aliases))];
            foreach (IGrouping<string, KeyValuePair<string, string>> g in aliases.GroupBy(a => a.Value, StringComparer.Ordinal).OrderBy(g => g.Key, NaturalComparer.Instance))
            {
                string foldedList = string.Join(", ", g.Select(x => x.Key).Order(NaturalComparer.Instance));
                report.Add($"pad{(g.Count() > 1 ? "s" : "")} {foldedList} {(g.Count() > 1 ? "are" : "is")} one land with pad {g.Key}: one pad, numbered {g.Key} (one pad per land); the symbol has one pin for {g.Key}");
            }

            string Named(string n) => package.Pinout?.GetValueOrDefault(n)?.Trim() ?? n;
            foreach ((string fold, string keep) in aliases)
            {
                if (Named(fold) != Named(keep))
                {
                    folded[Named(fold)] = Named(keep);
                }
            }

            pinout = JoinedPads.Pinout(pinout, aliases, issues);
            if (pinout is null && package.Pinout is not null)
            {
                return null;
            }
        }

        // One land, one pad: an exposed pad and its tabs, or other touching rectangles of one
        // number, become one polygon pad (request 20261215-0100).
        if (_profile.Footprint.OnePadPerLand)
        {
            footprints = [.. footprints.Select(JoinedPads.Unite)];
        }

        if (pinout is { Count: > 0 })
        {
            if (!ApplyPinout(pinout, footprints, issues))
            {
                return null;
            }

            report.Add($"pinout: {string.Join(", ", pinout.Select(p => $"{p.Key} = {p.Value.Trim()}"))}");
        }

        // Pads of different numbers on one land are a short or a stacked copy (request
        // 20261214-2200): reported, whatever made them.
        foreach (Footprint f in footprints)
        {
            WarnOverlappingPads(f, issues);
        }

        report.AddRange(BottomPads(footprints));
        if (definition.LandPatterns?.Manufacturer?.PasteApertures is { } apertures && apertures.Count(a => a.Side == PadSide.Bottom) is > 0 and int below)
        {
            report.Add($"bottom paste: {below} of the {apertures.Count} paste apertures, on the bottom of the board, placed as seen from the top");
        }

        report.AddRange(geometry.Keepouts.Select((k, i) => $"keep-out package.keepouts[{i}]: keeps out {k.BarsText}{k.LayerText}"));
        if (!geometry.SilkscreenOutline)
        {
            report.Add("silkscreen: the body outline is left off (package.silkscreenOutline); the assembly layer has it");
        }

        if (geometry.SilkscreenClearAreas.Count > 0)
        {
            report.Add($"silkscreen: its lines keep out of {geometry.SilkscreenClearAreas.Count} {(geometry.SilkscreenClearAreas.Count == 1 ? "area" : "areas")} (package.silkscreenClearAreas); the pin-1 mark and the assembly layer don't");
        }

        if (geometry.SilkscreenPin1Dot is { } dot)
        {
            report.Add(string.Create(CultureInfo.InvariantCulture, $"silkscreen: the definition puts the pin-1 dot at ({dot.X}, {dot.Y}) (package.silkscreenPin1Dot)"));
        }

        if (geometry.SilkscreenPin1Triangle is { } triangle)
        {
            report.Add(triangle == SilkscreenTriangle.None
                ? "silkscreen: no pin-1 triangle (package.silkscreenPin1Triangle); the assembly layer keeps its mark"
                : "silkscreen: the definition gives the pin-1 triangle's corner (package.silkscreenPin1Triangle)");
        }

        report.Add(string.Create(CultureInfo.InvariantCulture, $"orientation: pin 1 rotated {rotation.Value.Degrees:0.#}° from IPC zero orientation"));
        return new PackageOutputs(baseName, body, footprints) { Folded = folded };
    }

    /// <summary>
    /// Renames each footprint's pads by lead position (package.pinout). This comes last, once the
    /// pin-1 marks are drawn and the body's terminals checked by position, so those stay on
    /// position 1 whatever its letter. A position no footprint has is an error; a pad left
    /// unnamed keeps its number and is reported.
    /// </summary>
    private static bool ApplyPinout(Dictionary<string, string> pinout, List<Footprint> footprints, IssueList issues)
    {
        var positions = footprints.SelectMany(f => f.Pads).Select(p => p.Designator).Where(d => d.Length > 0).ToHashSet(StringComparer.Ordinal);
        var unknown = pinout.Keys.Where(k => !positions.Contains(k)).ToList();
        foreach (string key in unknown)
        {
            issues.Error($"package.pinout.{key}", $"The package has no pad '{key}': its pads are {string.Join(", ", positions.Order(StringComparer.Ordinal))}.");
        }

        if (unknown.Count > 0)
        {
            return false;
        }

        // Mechanical pads (MP) are no pins: they keep their name without a word.
        var unnamed = positions.Where(p => !pinout.ContainsKey(p) && p != PackageGeometry.MechanicalDesignator).ToList();
        if (unnamed.Count > 0)
        {
            issues.Warning("package.pinout", $"Pad{(unnamed.Count > 1 ? "s" : "")} {string.Join(", ", unnamed)} {(unnamed.Count > 1 ? "are" : "is")} not in the pinout and keep{(unnamed.Count > 1 ? "" : "s")} {(unnamed.Count > 1 ? "their numbers" : "its number")}.");
        }

        for (int i = 0; i < footprints.Count; i++)
        {
            footprints[i] = footprints[i] with
            {
                Pads = [.. footprints[i].Pads.Select(p => pinout.TryGetValue(p.Designator, out string? d) ? p with { Designator = d.Trim() } : p)],
            };
        }

        return true;
    }

    /// <summary>Warns when a body terminal's board contact is not on the pad of the same number.</summary>
    private static void CheckTerminals(BodyResult body, IReadOnlyList<FootprintResult> results, Rotation rotation, IssueList issues)
    {
        foreach (FootprintResult r in results)
        {
            foreach (BodyTerminal t in body.Terminals)
            {
                Vec2 at = rotation.Apply(new Vec2(t.X, t.Y));
                if (t.Dummy)
                {
                    // A dummy terminal is soldered but unconnected: it needs copper under it, any land.
                    Vec2 on = rotation.Apply(new Vec2(t.X, t.Y));
                    if (!r.Footprint.Pads.Any(p => p.Bounds.Contains(on, 1e-3)))
                    {
                        issues.Warning("package", $"{r.Footprint.Name}: the 3D body's dummy terminal {t.Name} contact at {on} is on no land.");
                    }

                    continue;
                }

                var pads = r.Footprint.Pads.Where(p => p.Designator == t.Name).ToList();
                if (pads.Count == 0)
                {
                    issues.Warning("package", $"{r.Footprint.Name}: the 3D body has terminal {t.Name} but the footprint has no pad {t.Name}.");
                }
                else if (!pads.Any(p => p.Bounds.Contains(at, 1e-3)))
                {
                    issues.Warning("package", $"{r.Footprint.Name}: the 3D body's terminal {t.Name} contact at {at} is off pad {t.Name}.");
                }
            }
        }
    }

    private static string VariantText(FootprintVariant variant) => variant switch
    {
        FootprintVariant.Manufacturer => "manufacturer recommended land pattern",
        FootprintVariant.IpcLeast => "IPC-7351 least density (L)",
        FootprintVariant.IpcNominal => "IPC-7351 nominal density (N)",
        _ => "IPC-7351 most density (M)",
    };

    private string Report(ComponentDefinition definition, IssueList issues, List<string> lines)
    {
        var sb = new StringBuilder();
        sb.Append(CultureInfo.InvariantCulture, $"ocgen {Version}, profile {_profile.Name} v{_profile.Version}, {_profile.Footprint.IpcDataSet}\n");
        sb.Append(CultureInfo.InvariantCulture, $"part: {definition.Part.Manufacturer} {definition.Part.PartNumber}\n");
        sb.Append('\n');
        if (issues.All.Count > 0)
        {
            sb.Append("issues:\n");
            foreach (Issue i in issues.All)
            {
                sb.Append("  ").Append(i).Append('\n');
            }

            sb.Append('\n');
        }

        foreach (string line in lines)
        {
            sb.Append(line).Append('\n');
        }

        return sb.ToString();
    }
}
