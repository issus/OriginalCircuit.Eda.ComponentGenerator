using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Modeling;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies;

/// <summary>A pin's contact with the board, as the body model places it.</summary>
/// <param name="Name">The pin number.</param>
/// <param name="X">The contact centroid X, in IPC zero orientation.</param>
/// <param name="Y">The contact centroid Y.</param>
public sealed record BodyTerminal(string Name, double X, double Y)
{
    /// <summary>Whether it is a dummy terminal (soldered, not connected), which needs copper under it but no pad of its own.</summary>
    public bool Dummy { get; init; }
}

/// <summary>
/// A translucent part of a body (an LED's tinted lens) as a model of its own. Altium sets opacity per
/// 3D body (BodyOpacity3D) and ignores a STEP file's transparency, so the PcbLib carries it as a
/// second body (request 20261214-0900).
/// </summary>
/// <param name="Suffix">What its model name adds to the body's ("lens", or "lens 2" for a second transparency).</param>
/// <param name="StepText">Its STEP text, placed as in the whole model.</param>
/// <param name="Opacity">How opaque Altium draws it: one less the solids' transparency.</param>
/// <param name="Min">Its bounds' lowest corner (x, y, z).</param>
/// <param name="Max">Its bounds' highest corner.</param>
public sealed record BodyLens(string Suffix, string StepText, double Opacity, (double X, double Y, double Z) Min, (double X, double Y, double Z) Max);

/// <summary>A generated 3D body.</summary>
/// <param name="ModelName">The model's name (also its file name without extension).</param>
/// <param name="StepText">The STEP (AP214) file text. Built in IPC zero orientation, origin at the body centre, Z = 0 on the seating plane.</param>
/// <param name="Height">The model's overall height.</param>
/// <param name="Terminals">Where each pin meets the board.</param>
/// <param name="Notes">The build report: assumed values, simplifications and warnings.</param>
public sealed record BodyResult(string ModelName, string StepText, double Height, IReadOnlyList<BodyTerminal> Terminals, IReadOnlyList<string> Notes)
{
    /// <summary>Where the body came from when it was modelled outside the generator (package.body.model); null for a template body.</summary>
    public ExternalModelInfo? External { get; init; }

    /// <summary>
    /// The model without its translucent parts, for the PcbLib's main body when <see cref="Lenses"/>
    /// has any; null when nothing is translucent. <see cref="StepText"/> keeps the whole model, for
    /// the standalone STEP file.
    /// </summary>
    public string? OpaqueStepText { get; init; }

    /// <summary>The translucent parts (an LED's tinted lens), each a model of its own for a PcbLib body with its opacity.</summary>
    public IReadOnlyList<BodyLens> Lenses { get; init; } = [];
}

/// <summary>Builds a package's 3D body with the STEP library's component templates.</summary>
public static class BodyGenerator
{
    /// <summary>Whether a family has a body template.</summary>
    public static bool Supports(string family) => TemplateFor(family) is not null || CustomFor(family) is not null;

    /// <summary>
    /// Builds the body. Template failures (dimensions the template rejects or cannot model) are
    /// reported as errors at <c>package</c>, and the result is null.
    /// </summary>
    /// <param name="package">The package.</param>
    /// <param name="modelName">The model name.</param>
    /// <param name="issues">Collects problems.</param>
    /// <param name="pads">The manufacturer's pads in IPC zero orientation, for bodies built around them (custom outlines).</param>
    public static BodyResult? Generate(PackageDefinition package, string modelName, IssueList issues, IReadOnlyList<Pad>? pads = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(modelName);
        ArgumentNullException.ThrowIfNull(issues);
        Func<PackageDefinition, string, Palette, PackageTemplate>? factory = TemplateFor(package.Family);
        Func<PackageDefinition, string, ComponentBuildOptions, IReadOnlyList<Pad>, ComponentModel>? custom = CustomFor(package.Family);
        if (factory is null && custom is null)
        {
            issues.Error("package.family", $"No 3D body template for '{package.Family}'.");
            return null;
        }

        if (factory is null && package.Body?.TopPads is { Count: > 0 })
        {
            issues.Error("package.body.topPads", $"The {package.Family} body takes no top pads: only qfn, dfn and the dual-row leaded families do.");
            return null;
        }

        if (package.Family != "flat-lead" && package.Body?.LeadCombs is { Count: > 0 })
        {
            issues.Error("package.body.leadCombs", $"The {package.Family} body takes no lead combs: only flat-lead does.");
            return null;
        }

        for (int k = 0; k < (package.Body?.LeadCombs?.Count ?? 0); k++)
        {
            LeadCombDefinition comb = package.Body!.LeadCombs![k];
            if (comb.Pins.Count < 2 || comb.Pins.Distinct(StringComparer.Ordinal).Count() != comb.Pins.Count)
            {
                issues.Error($"package.body.leadCombs[{k}].pins", "A comb joins two or more different leads.");
                return null;
            }

            if (comb.SlotLength is double slot && !(slot > 0 && double.IsFinite(slot)))
            {
                issues.Error($"package.body.leadCombs[{k}].slotLength", "A comb's slotLength must be greater than zero.");
                return null;
            }

            if (comb.SlotLength is null ? !(comb.Length is double len && len > 0 && double.IsFinite(len)) : comb.Length is double l && !(l > 0 && double.IsFinite(l)))
            {
                issues.Error($"package.body.leadCombs[{k}].length", comb.SlotLength is null
                    ? "A comb's length must be greater than zero: how far it reaches out from the moulding (or give slotLength, for a comb under it)."
                    : "A comb's length must be greater than zero.");
                return null;
            }
        }

        if (factory is null && package.Body?.TabSlots is { Count: > 0 })
        {
            issues.Error("package.body.tabSlots", $"The {package.Family} body has no tab to slot: only power-tab takes tabSlots.");
            return null;
        }

        if (LeadedBodies.Unsupported(package) is (string path, string reason))
        {
            issues.Warning(path, $"No 3D body: {reason}.");
            return null;
        }

        try
        {
            Palette palette = PaletteFor(package, issues);
            CheckFlatLead(package, issues);
            var options = new ComponentBuildOptions(
                BuildVariant.Nominal,
                package.Body?.Simplified == true ? DetailLevel.Simplified : DetailLevel.Full,
                palette);
            ComponentModel model;
            try
            {
                model = factory is not null ? WithCornerRadius(WithTopRound(WithTabSlots(WithTopPads(WithNoLeadOptions(WithPin1At(WithPin1Mark(factory(package, modelName, palette), package, issues), package, issues), package, issues), package, issues), package, issues), package, issues), package, issues).Build(options) : custom!(package, modelName, options, pads ?? []);
            }
            catch (ArgumentException ex) when (package.Family is "qfn" or "dfn" && (package.ExposedPads is { Count: > 0 } || OriginalCircuit.Eda.ComponentGenerator.Packages.Families.NoLeadFamily.CornerPads(package).Count > 0))
            {
                // The template checks a pad list against the terminals more strictly than the
                // footprint needs (a joined pad must reach its terminals; others mustn't touch).
                // Rather than lose the body, draw it without the pads and say why.
                model = WithCornerRadius(WithTopRound(WithTabSlots(WithTopPads(WithNoLeadOptions(WithPin1At(WithPin1Mark(LeadedBodies.NoLead(package, modelName, withPads: false), package, issues), package, issues), package, issues), package, issues), package, issues), package, issues), package, issues).Build(options);
                issues.Warning("package.exposedPads", $"The 3D body is drawn without its exposed pads: {ex.Message}");
            }

            string step = model.ToStep().ToText();
            Dictionary<string, string> names = TerminalNames(package, model);
            var terminals = model.Terminals.Select(t => new BodyTerminal(
                names.GetValueOrDefault(t.Name, t.Name),
                Math.Round(t.Position.X, 6),
                Math.Round(t.Position.Y, 6)) { Dummy = t.Function == "dummy" }).ToList();
            var notes = new List<string>();
            notes.AddRange(model.Report.Assumptions.Select(a => $"assumed {a.Name} = {a.Used.ToString("0.####", CultureInfo.InvariantCulture)}{Unit(a.Unit)}{(a.Value.Note is string why ? $" ({why})" : "")}"));
            notes.AddRange(model.Report.Degradations.Select(d => $"simplified: {d}"));
            if (LeadedBodies.Missing(package) is string missing)
            {
                notes.Add($"simplified: {missing}");
            }

            // A body drawn at its parts' nominal heights tops out under the seated height's maximum,
            // which the template's envelope is built from: that shortfall at the top alone is a note,
            // not a warning (request 20261219-2300 item 6: TI ZCE, YFP). Other shortfalls still warn.
            string? lowTop = model.Report.Envelope.FirstOrDefault(e => e.Axis == "Z") is { } z && z.ActualMax < z.StatedMax && Math.Abs(z.ActualMin - z.StatedMin) <= 1e-6
                ? string.Create(CultureInfo.InvariantCulture, $"The part spans {z.ActualMin:0.####} to {z.ActualMax:0.####} in Z, short of the envelope {z.StatedMin:0.####} to {z.StatedMax:0.####}.")
                : null;
            foreach (string w in model.Report.Warnings)
            {
                if (w == lowTop)
                {
                    notes.Add(string.Create(CultureInfo.InvariantCulture, $"the body tops out at {model.Report.Envelope.First(e => e.Axis == "Z").ActualMax:0.####} mm, drawn at its nominal heights under the seated height's maximum"));
                    continue;
                }

                issues.Warning("package", $"3D body: {w}");
            }

            (string? opaque, IReadOnlyList<BodyLens> lenses) = SplitLenses(model.Part);
            return new BodyResult(modelName, step, Math.Round(model.ActualBounds.Max.Z, 6), terminals, notes) { OpaqueStepText = opaque, Lenses = lenses };
        }
        catch (Exception ex) when (ex is ArgumentException or ModelingException or InvalidOperationException)
        {
            issues.Error("package", $"The 3D body could not be built: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// The package's designators for the template's terminals, where they differ. The template
    /// numbers placed terminals in list order and exposed pads on from the last terminal; the
    /// package numbers them as the definition says (package.terminals[i].number, exposedPadNumber,
    /// package.exposedPads[i].number), which is what the footprint's pads carry.
    /// </summary>
    private static Dictionary<string, string> TerminalNames(PackageDefinition package, ComponentModel model)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        for (int i = 0; i < (package.Terminals?.Count ?? 0); i++)
        {
            string own = (i + 1).ToString(CultureInfo.InvariantCulture);
            names[own] = package.Terminals![i].Number ?? own;
        }

        // A die's bumps: a repeated pad number is named apart in the model ("S#2").
        IReadOnlyList<string> dieNames = AreaArrayBodies.DieTerminalNames(package);
        for (int i = 0; i < dieNames.Count; i++)
        {
            names[dieNames[i]] = package.Bumps![i].Number;
        }

        PackageGeometry? described = PackageFamilies.Find(package.Family)?.Describe(package, new IssueList());
        IReadOnlyList<ExposedPad> exposed = described?.ExposedPads ?? [];

        // The flat-lead body unions touching pads into one piece, a terminal each (request
        // 20261214-2110), named by the first pad of the piece.
        IReadOnlyList<string> padNames = package.Family == "flat-lead" && described is not null ? LeadedBodies.FlatLeadPieceDesignators(described) : [.. exposed.Select(x => x.Designator)];
        var padTerminals = model.Terminals.Where(t => t.Function == "pad").ToList();
        for (int k = 0; k < padTerminals.Count && k < padNames.Count; k++)
        {
            names[padTerminals[k].Name] = padNames[k];
        }

        // A pin header's template, turned into the footprint's orientation, numbers its rows from
        // the other side: each terminal takes the number of the pin at its place. The header's posts
        // and feet are alike from either side, so only the names move.
        if (package.Family == "pin-header" && described is not null)
        {
            var places = described.Points.Select(p => (p.Designator, Centre: p.Centre))
                // A foot's contact runs from under its post's inner side to the tip: TerminalLength (the
                // flat beyond the post) and the post's width b.
                .Concat(described.AllLeads.Select(x => (x.Lead.Designator, Centre: x.Row.TipCentre(x.Lead, x.Row.TipDistance.Nominal - ((x.Row.TerminalLength.Nominal + x.Row.TerminalWidth.Nominal) / 2)))))
                .ToList();
            foreach (var t in model.Terminals)
            {
                var at = new OriginalCircuit.Eda.ComponentGenerator.Geometry.Vec2(t.Position.X, t.Position.Y);
                // The nearest place: a foot's contact moves with its bend (FootBendRadius runs it from
                // the end of the bend), while every other pin is at least a pitch away.
                if (places.OrderBy(p => (p.Centre - at).Length).FirstOrDefault() is { Designator: string pin } nearest && (nearest.Centre - at).Length < 1.5)
                {
                    names[t.Name] = pin;
                }
            }
        }

        return names;
    }

    /// <summary>Converts a definition dimension to a STEP template dimension.</summary>
    public static StepDim ToDim(Dimension d) =>
        d.GivenMin is null && d.GivenMax is null ? new StepDim(d.Nominal) : new StepDim(d.Nominal, d.Min, d.Max);

    /// <summary>
    /// How far a through-hole lead reaches below the seating plane in a body (mm): cut as on a
    /// finished board, not its length as supplied (request 20261214-1200, Cree C503: "Leads should be
    /// 3mm long, not full length. They should be as they would be on a finished PCB").
    /// </summary>
    public const double BoardTail = 3.0;

    /// <summary>
    /// A through-hole lead length cut to <see cref="BoardTail"/> below the board. <paramref name="above"/>
    /// is how far above the board the length starts (a TO-92's L runs from the body's underside); a
    /// shorter given length is kept as it is.
    /// </summary>
    public static StepDim CutTail(StepDim given, double above = 0)
    {
        double limit = above + BoardTail;
        if (given.Nominal > limit + 1e-9)
        {
            return StepDim.Derived(Math.Round(limit, 6), string.Create(CultureInfo.InvariantCulture, $"cut to {BoardTail} mm below the board, as on a finished PCB (given {Math.Round(given.Nominal, 6)})"));
        }

        return given.Max is double max && max > limit ? given with { Max = limit } : given;
    }

    private static Func<PackageDefinition, string, Palette, PackageTemplate>? TemplateFor(string family) => family switch
    {
        "chip-resistor" or "chip-capacitor" or "chip-inductor" => ChipBodies.Build,
        "chip-coil" => ChipBodies.Coil,
        "chip-coil-4" => ChipBodies.Coil4,
        "soic" => LeadedBodies.Soic,
        "sop" => LeadedBodies.Sop,
        "soj" => LeadedBodies.Soj,
        "cfp" => LeadedBodies.Cfp,
        "to-can" => LeadedBodies.ToCan,
        "sot-23" => LeadedBodies.Sot23,
        "sot-flat-lead" => LeadedBodies.SotFlat,
        "flat-lead" => LeadedBodies.FlatLead,
        "micro-x" => LeadedBodies.MicroX,
        "rf-transformer" => RfTransformerBodies.Build,
        "do-218" => LeadedBodies.Do218,
        "sot-143" => LeadedBodies.Sot143,
        "sot-223" => LeadedBodies.Sot223,
        "qfp" => LeadedBodies.Qfp,
        "lccc" => LeadedBodies.Lccc,
        "qfn" or "dfn" => LeadedBodies.NoLead,
        "sod" or "do-214" => LeadedBodies.Sod,
        "moulded-capacitor" => LeadedBodies.MouldedCapacitor,
        "metal-frame-capacitor" => LeadedBodies.MetalFrameCapacitor,
        "sot-89" => LeadedBodies.Sot89,
        "power-tab" => LeadedBodies.PowerTab,
        "to-92" => LeadedBodies.To92,
        "dip" => LeadedBodies.Dip,
        "chip-array" => LeadedBodies.ChipArray,
        "aluminium-electrolytic" => LeadedBodies.Electrolytic,
        "wound-inductor" => LeadedBodies.WoundInductor,
        "lga" => LeadedBodies.Lga,
        "crystal-2" or "crystal-4" => LeadedBodies.Crystal,
        "bga" => AreaArrayBodies.Bga,
        "die" => AreaArrayBodies.Die,
        "chip-led" => LedBodies.ChipLed,
        "chip-diode" => LedBodies.ChipDiode,
        "melf" => ChipBodies.Melf,
        "plcc-led" => LedBodies.PlccLed,
        "pin-header" => ThroughHoleBodies.PinHeader,
        "to-220" => ThroughHoleBodies.To220,
        _ => null,
    };

    /// <summary>Families the STEP library has no template for, built from primitives with its custom builder.</summary>
    private static Func<PackageDefinition, string, ComponentBuildOptions, IReadOnlyList<Pad>, ComponentModel>? CustomFor(string family) => family switch
    {
        "custom" => ThroughHoleBodies.Custom,
        "radial" => ThroughHoleBodies.Radial,
        "axial" => ThroughHoleBodies.Axial,
        _ => null,
    };

    /// <summary>Relative luminance (sRGB weights, 0 black to 1 white) of a colour, to pick a mark that shows on it.</summary>
    private static double Luminance(Appearance c) => (0.2126 * c.Red) + (0.7152 * c.Green) + (0.0722 * c.Blue);

    private static Palette PaletteFor(PackageDefinition package, IssueList issues)
    {
        Appearance? Colour(string? hex, string path, string name)
        {
            if (hex is null)
            {
                return null;
            }

            if (hex.Length != 7 || hex[0] != '#' || !hex.Skip(1).All(Uri.IsHexDigit))
            {
                issues.Error(path, $"'{hex}' is not a colour: use #RRGGBB.");
                return null;
            }

            return Appearance.FromHex(hex, name);
        }

        // Altium draws a lens at one less its transparency (BodyOpacity3D): the STEP library's default
        // palette makes a clear lens 0.5 transparent, as the owner's reference LEDs (LED QTB IPC
        // 0402_1005) draw it, and a diffused one 0.25. Hand bodies use the same palette (request
        // 20261214-1050).
        Palette palette = Palette.Default;

        // A ceramic leadless chip carrier (qfn kind LCC; request 20261219-2130 item 1: ADI HMC520ALC4):
        // a ceramic body with gold-plated terminals, unless body.colour says otherwise.
        if (package.Family == "qfn" && package.Params is not null && package.Params.TryGetValue("kind", out System.Text.Json.JsonElement kind) && kind.ValueKind == System.Text.Json.JsonValueKind.String && kind.GetString() == "LCC")
        {
            palette = palette with { Epoxy = palette.CeramicPackage, Tin = palette.Gold };
        }

        // The terminals' plating as the datasheet gives it (requests 20261219-2200: gold TSON4 and
        // VSON4 photorelays; 20261221-2300 item 2). Tin is every template's terminal metal; an
        // rf-transformer colours its terminals itself, with its own default.
        if ((package.Body?.MatingFinish is not null || package.Body?.TailFinish is not null) && package.Family != "pin-header")
        {
            issues.Warning(package.Body!.MatingFinish is not null ? "package.body.matingFinish" : "package.body.tailFinish", $"Only a pin-header's posts take separate mating and tail finishes: the {package.Family} body uses terminalFinish.");
        }

        if (package.Body?.TerminalFinish is TerminalFinish finish && package.Family != "rf-transformer")
        {
            palette = palette with { Tin = RfTransformerBodies.Finish(finish, palette) };
        }

        // The body colour paints the moulding: epoxy, a tantalum capacitor's, a resistor's overcoat,
        // ceramic and ferrite (a black MnO2 tantalum such as Vishay TMCP), and an electrolytic's sleeve;
        // on a crystal, the ceramic base (request 20261224-0626).
        Appearance? body = Colour(package.Body?.Colour, "package.body.colour", "body");
        // On an rf-transformer it paints the base only: the core is ferrite, whatever the base.
        if (body is Appearance a)
        {
            palette = package.Family == "rf-transformer"
                ? palette with { PlasticBase = a }
                : package.Family is "crystal-2" or "crystal-4" ? palette with { CeramicPackage = a }
                : palette with { Epoxy = a, Tantalum = a, Overcoat = a, Ceramic = a, Ferrite = a, Sleeve = a };
        }

        if (Colour(package.Body?.StripeColour, "package.body.stripeColour", "polarity stripe") is Appearance stripe)
        {
            // The stripe colour paints an electrolytic sleeve's stripe and a printed polarity band: an
            // axial diode's, a moulded diode's and a chip diode's (request 20261214-1600).
            palette = palette with { SleeveStripe = stripe, Band = stripe };
        }

        if (Colour(package.Body?.MarkColour, "package.body.markColour", "polarity mark") is Appearance mark)
        {
            palette = palette with { PolarityMark = mark };
        }

        // The pin-1 mark (and any band printed on the top): the given colour, or on a light body
        // near-black in place of the default white, which would not show (request 20261217-0400
        // item 8: Mini-Circuits CD542, Sunlord SLBL).
        if (Colour(package.Body?.Pin1DotColour, "package.body.pin1DotColour", "pin-1 mark") is Appearance dot)
        {
            palette = palette with { Marking = dot };
        }
        else if (body is not null && Luminance(body) > 0.5)
        {
            palette = palette with { Marking = Appearance.FromHex("#1A1A1A", "dark marking") };
        }

        return palette;
    }

    /// <summary>
    /// The part split into its opaque bodies and its translucent ones, one model per transparency;
    /// (null, []) when nothing is translucent, or nothing is opaque (then the whole model stays one
    /// body). The solids keep their appearances and places, so each model lands where it sits in the
    /// whole one.
    /// </summary>
    internal static (string? Opaque, IReadOnlyList<BodyLens> Lenses) SplitLenses(Part part)
    {
        static bool Translucent(PartBody b) => b.Solid.Appearance is { Transparency: > 0 };
        var groups = part.Bodies.Where(Translucent).GroupBy(b => b.Solid.Appearance!.Transparency).OrderBy(g => g.Key).ToList();
        if (groups.Count == 0 || part.Bodies.All(Translucent))
        {
            return (null, []);
        }

        static Part Collect(string name, IEnumerable<PartBody> bodies) => bodies.Aggregate(new Part(name), (p, b) => p.Add(b.Name, b.Solid));
        string opaque = OriginalCircuit.Mech.STEP.Build.StepExporter.Export(Collect(part.Name, part.Bodies.Where(b => !Translucent(b)))).ToText();
        var lenses = new List<BodyLens>();
        for (int i = 0; i < groups.Count; i++)
        {
            string suffix = i == 0 ? "lens" : $"lens {i + 1}";
            Part lens = Collect($"{part.Name} {suffix}", groups[i]);
            OriginalCircuit.Mech.STEP.Geometry.Box3 box = groups[i].Aggregate(OriginalCircuit.Mech.STEP.Geometry.Box3.Empty, (a, b) => a.Union(b.Solid.Bounds));
            lenses.Add(new BodyLens(
                suffix,
                OriginalCircuit.Mech.STEP.Build.StepExporter.Export(lens).ToText(),
                Math.Round(1 - groups[i].Key, 3),
                (Math.Round(box.Min.X, 6), Math.Round(box.Min.Y, 6), Math.Round(box.Min.Z, 6)),
                (Math.Round(box.Max.X, 6), Math.Round(box.Max.Y, 6), Math.Round(box.Max.Z, 6))));
        }

        return (opaque, lenses);
    }

    /// <summary>
    /// The flat no-lead template with package.body.wettableFlank (a step cut out of each
    /// terminal's outer end) and package.body.cornerLeadChamfer (the row-end terminals' corners
    /// toward the package corners); a warning on any other body. The template refuses what its
    /// geometry can't take (a pull-back, a step as deep as the terminal's run, a chamfer as large
    /// as the terminal), reported as the body's error.
    /// </summary>
    /// <summary>
    /// Exposed metal on the top (package.body.topPads), for the templates that take it: the no-lead
    /// and dual-row bodies (request 20261214-1030). The template checks that each pad lies on the
    /// top and clear of the others.
    /// </summary>
    private static PackageTemplate WithTopPads(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        const string path = "package.body";
        BodyOptions? body = package.Body;
        if (body?.TopPads is not { Count: > 0 } pads)
        {
            if (body?.TopPadThickness is not null || body?.TopPadProtrusion is not null)
            {
                issues.Error($"{path}.{(body.TopPadThickness is not null ? "topPadThickness" : "topPadProtrusion")}", "Give topPads: there are no top pads to set in.");
            }

            return template;
        }

        if (template is not (FlatNoLead or DualRowPackage))
        {
            issues.Error($"{path}.topPads", $"The {package.Family} body takes no top pads: only qfn, dfn and the dual-row leaded families do.");
            return template;
        }

        bool ok = true;
        for (int i = 0; i < pads.Count; i++)
        {
            TopPadDefinition p = pads[i];
            if (!double.IsFinite(p.X) || !double.IsFinite(p.Y) || !(p.Width > 0 && double.IsFinite(p.Width)) || !(p.Height > 0 && double.IsFinite(p.Height)))
            {
                issues.Error($"{path}.topPads[{i}]", "A top pad needs a width and height greater than zero, and a finite x and y.");
                ok = false;
            }
            else if (p.CornerRadius is double r && !(r >= 0 && r < Math.Min(p.Width, p.Height) / 2))
            {
                issues.Error($"{path}.topPads[{i}].cornerRadius", FormattableString.Invariant($"The corner radius must be at least 0 and under half the pad's smaller side ({Math.Min(p.Width, p.Height) / 2})."));
                ok = false;
            }
        }

        if (body.TopPadThickness is double t && !(t > 0 && double.IsFinite(t)))
        {
            issues.Error($"{path}.topPadThickness", "The top pads' thickness must be greater than zero.");
            ok = false;
        }

        if (body.TopPadProtrusion is double proud && !(proud >= 0 && double.IsFinite(proud)))
        {
            issues.Error($"{path}.topPadProtrusion", "The top pads' protrusion can't be negative.");
            ok = false;
        }

        if (!ok)
        {
            return template;
        }

        List<TopPad> top = [.. pads.Select(p => new TopPad(p.X, p.Y, p.Width, p.Height) { CornerRadius = p.CornerRadius ?? 0 })];
        Dim? thickness = body.TopPadThickness is double tt ? new Dim(tt) : null;
        Dim? protrusion = body.TopPadProtrusion is double pp ? new Dim(pp) : null;
        return template switch
        {
            FlatNoLead noLead => noLead with { TopPads = top, TopPadThickness = thickness, TopPadProtrusion = protrusion },
            DualRowPackage dual => dual with { TopPads = top, TopPadThickness = thickness, TopPadProtrusion = protrusion },
            _ => template,
        };
    }

    /// <summary>
    /// Slots through a power-tab's tab (package.body.tabSlots), as an LFPAK's mounting base has
    /// (request 20261214-1030). The template checks that each lies on the tab.
    /// </summary>
    private static PackageTemplate WithTabSlots(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        const string path = "package.body.tabSlots";
        if (package.Body?.TabSlots is not { Count: > 0 } slots)
        {
            return template;
        }

        if (template is not PowerTabPackage tab)
        {
            issues.Error(path, $"The {package.Family} body has no tab to slot: only power-tab takes tabSlots.");
            return template;
        }

        bool ok = true;
        for (int i = 0; i < slots.Count; i++)
        {
            TabSlotDefinition s = slots[i];
            if (!double.IsFinite(s.X) || !double.IsFinite(s.Y) || !(s.Width > 0 && double.IsFinite(s.Width)) || !(s.Height > 0 && double.IsFinite(s.Height)))
            {
                issues.Error($"{path}[{i}]", "A slot needs a width and height greater than zero, and a finite x and y.");
                ok = false;
            }
            else if (s.CornerRadius is double r && !(r >= 0 && r <= (Math.Min(s.Width, s.Height) / 2) + 1e-9))
            {
                issues.Error($"{path}[{i}].cornerRadius", FormattableString.Invariant($"The corner radius must be at least 0 and at most half the slot's smaller side ({Math.Min(s.Width, s.Height) / 2})."));
                ok = false;
            }
        }

        return ok ? tab with { TabSlots = [.. slots.Select(s => new TabSlot(s.X, s.Y, s.Width, s.Height) { CornerRadius = s.CornerRadius ?? 0 })] } : template;
    }

    private static PackageTemplate WithNoLeadOptions(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        WettableFlank? flank = package.Body?.WettableFlank;
        double? chamfer = package.Body?.CornerLeadChamfer;
        if (flank is null && chamfer is null)
        {
            return template;
        }

        if (template is not FlatNoLead noLead)
        {
            issues.Warning(flank is not null ? "package.body.wettableFlank" : "package.body.cornerLeadChamfer", $"Only qfn and dfn bodies take wettable flanks and corner-lead chamfers: ignored on the {package.Family} body.");
            return template;
        }

        bool ok = true;
        if (flank is not null && !(flank.Depth > 0 && double.IsFinite(flank.Depth)))
        {
            issues.Error("package.body.wettableFlank.depth", "The wettable flank's depth must be greater than zero.");
            ok = false;
        }

        if (flank?.Height is double h && !(h > 0 && double.IsFinite(h)))
        {
            issues.Error("package.body.wettableFlank.height", "The wettable flank's height must be greater than zero.");
            ok = false;
        }

        if (chamfer is double c && !(c > 0 && double.IsFinite(c)))
        {
            issues.Error("package.body.cornerLeadChamfer", "The corner-lead chamfer must be greater than zero.");
            ok = false;
        }

        return !ok ? template : noLead with
        {
            WettableFlankDepth = flank is null ? null : new Dim(flank.Depth),
            WettableFlankHeight = flank?.Height is double height ? new Dim(height) : null,
            CornerChamfer = chamfer is double size ? new Dim(size) : null,
        };
    }

    /// <summary>
    /// The template with package.body.pin1MarkDiameter as its pin-1 dot, for the templates that
    /// draw one (no-lead, dual-row, quad flat, LGA, BGA, DIP, crystal); a warning on any other.
    /// </summary>
    /// <summary>
    /// Flat-lead body checks: its pin-1 mark must sit at a diode's cathode (request 20261214-2230),
    /// and it unions touching exposed pads into one piece of lead frame (request
    /// 20261214-2110), named by the first: pads of different numbers that touch are one piece
    /// there, which says so.
    /// </summary>
    private static void CheckFlatLead(PackageDefinition package, IssueList issues)
    {
        if (package.Family != "flat-lead")
        {
            return;
        }

        // A flat-lead body marks pin 1's end: the template's first lead, the first placed terminal.
        // On a diode (a pinout naming K) that must be the cathode, or the dot or band sits at the
        // anode end (Diodes PowerDI5; request 20261214-2230).
        if (package.Body is { } options && (options.Pin1Dot == true || options.Pin1MarkDiameter is not null || options.Pin1Band == true)
            && package.Pinout is { } names && names.Values.Any(v => v.Trim() == "K"))
        {
            string first = package.Terminals is [var t, ..] ? t.Number ?? "1" : "1";
            if (names.GetValueOrDefault(first)?.Trim() != "K")
            {
                string mark = options.Pin1Band == true ? "pin1Band" : options.Pin1Dot == true ? "pin1Dot" : "pin1MarkDiameter";
                issues.Error($"package.body.{mark}", $"The flat-lead body marks the end of its first lead ({first}, {names.GetValueOrDefault(first)?.Trim() ?? "unnamed"}), not the cathode: list the cathode's terminal (K) first in package.terminals, or leave the mark off.");
            }
        }

        if (package.ExposedPads is not { Count: > 1 })
        {
            return;
        }

        PackageGeometry? g = PackageFamilies.Find(package.Family)?.Describe(package, new IssueList());
        if (g is null || g.ExposedPads.Count != package.ExposedPads.Count)
        {
            return;
        }

        IReadOnlyList<string> pieces = LeadedBodies.FlatLeadPieceDesignators(g);
        int distinct = g.ExposedPads.Select(x => x.Designator).Distinct(StringComparer.Ordinal).Count();
        if (pieces.Count < distinct)
        {
            issues.Warning("package.exposedPads", "Exposed pads of different numbers touch: the flat-lead 3D body makes them one piece of lead frame, named by the first. Give the pieces of one pin the same number, and keep other pads apart.");
        }
    }

    /// <summary>
    /// package.body.topRound (request 20261217-1530: the owner's house rule asks for rounded moulded
    /// edges): the radius rounding the moulding's top perimeter on a gull-wing or flat-lead (dual-row,
    /// quad flat pack), qfn or dfn (the lid of a lidded one), DIP, sod, moulded-capacitor or DO-218
    /// body, in place of the template's default (in proportion to the body; square on a qfn or
    /// dfn). Other bodies warn and ignore it.
    /// </summary>
    private static PackageTemplate WithTopRound(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        if (package.Body?.TopRound is not double round)
        {
            return template;
        }

        if (!(round > 0) || !double.IsFinite(round))
        {
            issues.Error("package.body.topRound", "The top round is a radius greater than zero.");
            return template;
        }

        var r = new Dim(round);
        PackageTemplate? rounded = template switch
        {
            DualRowPackage t => t with { TopRound = r },
            QuadFlatPack t => t with { TopRound = r },
            Dip t => t with { TopRound = r },
            Sod t => t with { TopRound = r },
            MouldedCapacitor t => t with { TopRound = r },
            Do218 t => t with { TopRound = r },
            // A moulded BGA's cap (request 20261221-2330 item 2); a wafer-level die has none.
            Bga { Construction: not BgaConstruction.WaferLevel } t => t with { CapTopRound = r },
            // A qfn/dfn moulding (STEP 4c7f53a). On a lidded body the lid is the moulded top the
            // radius belongs to; the base's ledge round the lid is often too narrow to take it (MACOM
            // AQFN-12's is about 0.05), so the base keeps its square edge.
            FlatNoLead { BaseHeight: not null } t => t with { LidRound = r },
            FlatNoLead t => t with { TopRound = r },
            // An anti-vibration electrolytic's moulded holder (request 20261218-0800, STEP 26754f4):
            // its posts' top edges, their outer corners at three times the radius. The can is metal.
            AluminiumElectrolytic { AntiVibration: true } t => t with { HolderRound = r },
            // A chip array's ceramic edges (STEP 7becf22; request 20261219-2000: TDK HHM2293A1). A
            // concave array's notched long edges stay square.
            ChipArray t => t with { EdgeRound = r },
            _ => null,
        };
        if (rounded is null)
        {
            issues.Warning("package.body.topRound", $"The {package.Family} 3D body has no rounded top edge to set: topRound is ignored (gull-wing, flat-lead, qfn, dfn, DIP, sod, do-214, moulded-capacitor, do-218, moulded bga and chip-array bodies, and an anti-vibration electrolytic's holder).");
        }

        return rounded ?? template;
    }

    /// <summary>
    /// A punched no-lead body's corners chamfered in plan (body.cornerChamfer; STEP 7555a66, request
    /// 20261219-2230 item 1: TI RTK VQFN-20), and the placed terminals' rounded inner ends, which
    /// only the no-lead bodies draw (STEP 0f789ec, request 20261222-0130 item 2: ST UDFN-6).
    /// </summary>
    private static PackageTemplate WithCornerChamfer(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        if (template is not FlatNoLead && package.Terminals?.Any(t => t.RoundedEnd == true) == true)
        {
            issues.Warning("package.terminals", $"The {package.Family} 3D body draws its terminals' ends square: roundedEnd is ignored (qfn and dfn only).");
        }

        if (package.Body?.CornerChamfer is not double chamfer)
        {
            return template;
        }

        if (!(chamfer > 0) || !double.IsFinite(chamfer))
        {
            issues.Error("package.body.cornerChamfer", "The corner chamfer must be greater than zero.");
            return template;
        }

        if (template is not FlatNoLead flat)
        {
            issues.Warning("package.body.cornerChamfer", $"The {package.Family} 3D body has no corner chamfer to set: cornerChamfer is ignored (qfn and dfn only).");
            return template;
        }

        return flat with { BodyChamfer = new Dim(chamfer) };
    }

    /// <summary>
    /// The moulding's corners rounded in plan (body.cornerRadius; request 20261219-1800 item 2:
    /// Mini-Circuits CD542). The STEP dual-row template checks it fits the body.
    /// </summary>
    private static PackageTemplate WithCornerRadius(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        template = WithCornerChamfer(template, package, issues);
        if (package.Body?.CornerRadius is not double radius)
        {
            return template;
        }

        if (!(radius > 0) || !double.IsFinite(radius))
        {
            issues.Error("package.body.cornerRadius", "The corner radius is a radius greater than zero.");
            return template;
        }

        if (template is not DualRowPackage dual)
        {
            issues.Warning("package.body.cornerRadius", $"The {package.Family} 3D body has no corner radius to set: cornerRadius is ignored (the dual-row bodies only: soic, sop, sot-23, sot-flat-lead, flat-lead and the like).");
            return template;
        }

        return dual with { CornerRadius = new Dim(radius) };
    }

    /// <summary>
    /// A dual-row body's half-round pin-1 notch in the end nearer pin 1, as Allegro's MA/LA SOIC-16W
    /// draw it (R0.76; STEP 9630b16, request 20261221-1900 item 3). pin1Notch true, or a
    /// pin1NotchDiameter, cuts it; it is off by default. The default diameter is
    /// min(1.0, 0.4 × the body's smaller side), so it stays under the template's limit of half the
    /// width across the end. A dip's notch is handled with its dimple, in the pin-1 rules.
    /// </summary>
    private static PackageTemplate WithEndNotch(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        double? given = package.Body?.Pin1NotchDiameter;
        if (given is double bad && (!(bad > 0) || !double.IsFinite(bad)))
        {
            issues.Error("package.body.pin1NotchDiameter", "The pin-1 notch diameter must be greater than zero.");
            return template;
        }

        if (template is not DualRowPackage row)
        {
            if (given is not null && template is not Dip)
            {
                issues.Warning("package.body.pin1NotchDiameter", $"pin1NotchDiameter is for dip and dual-row bodies: the {package.Family} body ignores it.");
            }

            return template;
        }

        if (!(package.Body?.Pin1Notch ?? given is not null))
        {
            return template;
        }

        StepDim diameter = given is double d
            ? new StepDim(d)
            : StepDim.Derived(Math.Round(Math.Min(1.0, 0.4 * Math.Min(row.E1.Nominal, row.D.Nominal)), 3), "min(1.0, 0.4 × the body's smaller side)");
        return row with { NotchDiameter = diameter };
    }

    private static PackageTemplate WithPin1Mark(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        template = WithPin1Bevel(template, package, issues);
        template = WithEndNotch(template, package, issues);
        if (package.Body?.Pin1BandOffset is not null && package.Body.Pin1Band != true)
        {
            issues.Error("package.body.pin1BandOffset", "pin1BandOffset places the pin-1 band: give pin1Band true with it.");
        }

        if (package.Body?.Pin1BandWidth is not null && package.Body.Pin1Band != true)
        {
            issues.Error("package.body.pin1BandWidth", "pin1BandWidth sizes the pin-1 band: give pin1Band true with it.");
        }

        if (package.Body?.Pin1Band == true)
        {
            return WithPin1Band(template, package, issues);
        }

        if (package.Body?.Pin1MarkDiameter is not double diameter)
        {
            // An unpolarised part (params.polarised false: a bidirectional ESD diode; request
            // 20261217-0200) has no dot or band unless package.body asks for one.
            return Unpolarised(package) && package.Body?.Pin1Dot != true ? Unmarked(template) : template;
        }

        if (!(diameter > 0) || !double.IsFinite(diameter))
        {
            issues.Error("package.body.pin1MarkDiameter", "The pin-1 mark diameter must be greater than zero.");
            return template;
        }

        var dot = new Dim(diameter);
        PackageTemplate? marked = template switch
        {
            FlatNoLead t => t with { Pin1Diameter = dot },
            DualRowPackage t => t with { Pin1Diameter = dot },
            QuadFlatPack t => t with { Pin1Diameter = dot },
            Lga t => t with { Pin1Diameter = dot },
            Bga t => t with { Pin1Diameter = dot },
            Dip t => t with { Pin1Diameter = dot },
            CrystalPackage t => t with { Pin1Diameter = dot },
            PowerTabPackage t => t with { Pin1 = t.Pin1 ?? Pin1Mark.Dimple, Pin1Diameter = dot },
            ChipArray t => t with { Pin1 = t.Pin1 ?? Pin1Mark.Dot, Pin1Size = dot },
            RfTransformer t => t with { Pin1Diameter = dot },
            BumpedDie t => t with { Pin1 = Pin1Mark.Dot, Pin1Diameter = dot, Pin1Terminal = AreaArrayBodies.DieMarkTerminal(package) },
            _ => null,
        };
        if (marked is null)
        {
            issues.Warning("package.body.pin1MarkDiameter", $"The {package.Family} 3D body draws no pin-1 dot: pin1MarkDiameter is ignored.");
        }

        return marked ?? template;
    }

    /// <summary>
    /// The template marked by a printed band across the top at pin 1's end in place of its dot
    /// (package.body.pin1Band; flat no-lead and dual-row bodies), as two-terminal no-lead diodes
    /// mark their cathode (request 20261214-1500).
    /// </summary>
    /// <summary>
    /// The pin-1 mark moved off its corner (body.pin1MarkAt; request 20261219-1600 item 3: TTM Xinger's
    /// marker in the middle of a short side). The template checks the mark stays on the top.
    /// </summary>
    private static PackageTemplate WithPin1At(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        if (package.Body?.Pin1MarkAt is not { } at)
        {
            return template;
        }

        var centre = new OriginalCircuit.Mech.STEP.Geometry.Vec2(at.X, at.Y);
        PackageTemplate? placed = template switch
        {
            Lga t => t with { Pin1At = centre },
            FlatNoLead t => t with { Pin1At = centre },
            DualRowPackage t => t with { Pin1At = centre },
            Bga t => t with { Pin1At = centre },
            // Given in the footprint's frame: a clockwise part's template is turned a quarter turn
            // clockwise, so its frame is the footprint's turned back.
            RfTransformer t => t with { Pin1At = t.Rotation == RfTransformerBodies.ClockwiseTurn ? new OriginalCircuit.Mech.STEP.Geometry.Vec2(-at.Y, at.X) : centre },
            _ => null,
        };
        if (placed is null)
        {
            issues.Warning("package.body.pin1MarkAt", $"The {package.Family} 3D body can't move its pin-1 mark: pin1MarkAt is ignored (lga, qfn, dfn, bga, the dual-row bodies and rf-transformer only).");
            return template;
        }

        return placed;
    }

    private static PackageTemplate WithPin1Band(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        BodyOptions body = package.Body!;
        if (body.Pin1Dot == true || body.Pin1MarkDiameter is not null)
        {
            issues.Error("package.body.pin1Band", "The band replaces the pin-1 dot: leave out pin1Dot and pin1MarkDiameter.");
            return template;
        }

        Dim? width = null;
        if (body.Pin1BandWidth is double w)
        {
            if (!(w > 0) || !double.IsFinite(w))
            {
                issues.Error("package.body.pin1BandWidth", "The pin-1 band's width must be greater than zero.");
                return template;
            }

            width = new Dim(w);
        }

        Dim? offset = null;
        if (body.Pin1BandOffset is double o)
        {
            if (!(o >= 0) || !double.IsFinite(o))
            {
                issues.Error("package.body.pin1BandOffset", "The pin-1 band's offset must be at least zero.");
                return template;
            }

            offset = new Dim(o);
        }

        PackageTemplate? banded = template switch
        {
            FlatNoLead t => t with { Pin1 = Pin1Mark.Band, Pin1BandWidth = width, Pin1BandOffset = offset },
            DualRowPackage t => t with { Pin1 = Pin1Mark.Band, Pin1BandWidth = width, Pin1BandOffset = offset },

            // sod, do-214 and chip-diode: the cathode band, drawn even where the footprint is
            // unmarked (onsemi ESD5B5.0S, a bidirectional SOD-523 printed with a band; request
            // 20261217-0200). The moulded band sits at the end; it takes no offset.
            Sod t => t with { BandWidth = width },
            ChipDiode t => t with { BandWidth = width ?? t.BandWidth, BandOffset = offset ?? t.BandOffset },
            _ => null,
        };
        if (banded is null)
        {
            issues.Warning("package.body.pin1Band", $"The {package.Family} 3D body draws no pin-1 band (flat no-lead, dual-row, sod, do-214 and chip-diode bodies only): pin1Band is ignored.");
        }
        else if (banded is Sod && offset is not null)
        {
            issues.Warning("package.body.pin1BandOffset", $"The {package.Family} body's band sits at the cathode end: pin1BandOffset is ignored.");
        }

        return banded ?? template;
    }

    /// <summary>Whether the part is unpolarised: params.polarised false.</summary>
    private static bool Unpolarised(PackageDefinition package) =>
        package.Params is not null && package.Params.TryGetValue("polarised", out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.False;

    /// <summary>The template with no pin-1 dot or cathode band.</summary>
    private static PackageTemplate Unmarked(PackageTemplate template) => template switch
    {
        FlatNoLead t => t with { Pin1 = Pin1Mark.None },
        ChipDiode t => t with { BandWidth = new Dim(0) },
        _ => template,
    };

    /// <summary>
    /// The template with package.body.pin1Bevel, a bevelled pin-1 edge (dual-row bodies), and
    /// without its pin-1 dot when package.body.pin1Dot is false; a warning where the body has neither.
    /// </summary>
    private static PackageTemplate WithPin1Bevel(PackageTemplate template, PackageDefinition package, IssueList issues)
    {
        if (package.Body?.Pin1Bevel is double bevel)
        {
            if (!(bevel > 0) || !double.IsFinite(bevel))
            {
                issues.Error("package.body.pin1Bevel", "The pin-1 bevel must be greater than zero.");
            }
            else if (template is DualRowPackage dual)
            {
                template = dual with { Pin1Bevel = new Dim(bevel) };
            }
            else if (template is Dip bevelled)
            {
                // Toshiba DIP4: a bevel along the pin 1-2 edge beside the dimple (request
                // 20261219-2030 item 3; STEP e6cd573).
                template = bevelled with { Pin1Bevel = new Dim(bevel) };
            }
            else
            {
                issues.Warning("package.body.pin1Bevel", $"The {package.Family} 3D body has no bevelled pin-1 edge: pin1Bevel is ignored (dual-row and dip bodies only).");
            }
        }

        // A chip array has no mark unless asked: pin1Mark (dot or square, as Sunlord SLBL prints a
        // square) or pin1Dot true prints one at pin 1's corner (request 20261217-0400 item 8).
        if (template is ChipArray array && array.Pin1 is null && (package.Body?.Pin1Mark is not null || package.Body?.Pin1Dot == true))
        {
            return array with { Pin1 = package.Body?.Pin1Mark == Pin1MarkShape.Square ? Pin1Mark.Square : Pin1Mark.Dot };
        }

        // An rf-transformer has no mark unless asked: on its top hat, or else its core.
        // pin1Surface puts it on the base, top or underside, as MACOM's bottom views draw the dot on
        // the laminate's underside (STEP 851a354; request 20261222-0200), and implies a mark.
        if (template is RfTransformer rf && rf.Pin1 is null && (package.Body?.Pin1Mark is not null || package.Body?.Pin1Dot == true || package.Body?.Pin1Surface is not null || (package.Body?.Pin1MarkDiameter is not null && package.Body.Pin1Dot != false)))
        {
            return rf with
            {
                Pin1 = package.Body?.Pin1Mark == Pin1MarkShape.Square ? Pin1Mark.Square : Pin1Mark.Dot,
                Pin1Surface = package.Body?.Pin1Surface switch
                {
                    Pin1Surface.BaseTop => RfPin1Surface.BaseTop,
                    Pin1Surface.BaseUnderside => RfPin1Surface.BaseUnderside,
                    _ => RfPin1Surface.TopHatOrCore,
                },
            };
        }

        if (package.Body?.Pin1Surface is not null && template is not RfTransformer)
        {
            issues.Warning("package.body.pin1Surface", $"pin1Surface is for rf-transformer bodies: the {package.Family} body ignores it.");
        }

        if (package.Body?.Pin1Mark is not null && template is not ChipArray and not RfTransformer)
        {
            issues.Warning("package.body.pin1Mark", $"pin1Mark is for chip-array bodies: the {package.Family} body ignores it (pin1Dot and pin1MarkDiameter set its mark).");
        }

        // A sot-23 whose leads show pin 1's end (SOT-23-3 and SOT-23-5, params.omit): the template
        // leaves the mark off, but every body in the library marks pin 1, as the six-lead one does
        // with its dimple (request 20261217-1500: TI DBV0005A's pin 1 index area, onsemi TSOP-5's
        // pin 1 identifier). pin1Dot false leaves it off; pin1MarkDiameter sizes it.
        if (package.Body?.Pin1Dot != false && template is Sot23 sot && sot.Pin1 is null)
        {
            return sot with { Pin1 = Pin1Mark.Dimple };
        }

        // A dual-row body whose template has no mark of its own (sot-flat-lead) takes the moulded
        // dimple the soic and sop bodies have when pin1Dot or pin1MarkDiameter asks for one: the
        // diameter sized it, but with no mark nothing was drawn (Panasonic AQY221 SSOP4; request
        // 20261219-1200).
        if ((package.Body?.Pin1Dot == true || (package.Body?.Pin1MarkDiameter is not null && package.Body.Pin1Dot != false)) && template is SotFlatLead flat && flat.Pin1 is null)
        {
            return flat with { Pin1 = Pin1Mark.Dimple };
        }

        // A bumped die has no mark of its own; pin1Dot true gives it a dot at the corner of its top
        // nearest the marked pad, as EPC marks the gate (request 20261215-0100).
        if (package.Body?.Pin1Dot == true && template is BumpedDie die && die.Pin1 is null)
        {
            return die with { Pin1 = Pin1Mark.Dot, Pin1Terminal = AreaArrayBodies.DieMarkTerminal(package) };
        }

        // A dip body marks pin 1 with its end notch; a round pin-1 mark (pin1Dot true or
        // pin1MarkDiameter) is a moulded dimple by pin 1 in place of it, as Vishay's DIP-6 and DIP-8
        // drawings show (request 20261219-1000). pin1Notch sets the notch either way.
        if (template is Dip dip)
        {
            bool dimple = package.Body?.Pin1Dot == true || (package.Body?.Pin1MarkDiameter is not null && package.Body.Pin1Dot != false);
            bool notch = package.Body?.Pin1Notch ?? !dimple;
            return dip with { Pin1 = dimple ? Pin1Mark.Dimple : dip.Pin1, NotchDiameter = !notch ? new Dim(0) : package.Body?.Pin1NotchDiameter is double size ? new Dim(size) : dip.NotchDiameter };
        }

        if (package.Body?.Pin1Notch is not null && template is not DualRowPackage)
        {
            issues.Warning("package.body.pin1Notch", $"pin1Notch is for dip and dual-row bodies (soic, sop, sot-23 and the like): the {package.Family} body ignores it.");
        }

        // A power-tab body has no pin-1 mark of its own; pin1Dot true gives it the moulded dimple
        // LFPAK drawings show (request 20261214-1030).
        if (package.Body?.Pin1Dot == true && template is PowerTabPackage tab)
        {
            return tab with { Pin1 = Pin1Mark.Dimple };
        }

        if (package.Body?.Pin1Dot != false)
        {
            return template;
        }

        PackageTemplate? plain = template switch
        {
            FlatNoLead t => t with { Pin1 = Pin1Mark.None },
            DualRowPackage t => t with { Pin1 = Pin1Mark.None },
            QuadFlatPack t => t with { Pin1 = Pin1Mark.None },
            Lga t => t with { Pin1 = Pin1Mark.None },
            Bga t => t with { Pin1 = Pin1Mark.None },
            Dip t => t with { Pin1 = Pin1Mark.None },
            CrystalPackage t => t with { Pin1 = Pin1Mark.None },
            PowerTabPackage t => t with { Pin1 = Pin1Mark.None },
            BumpedDie t => t with { Pin1 = Pin1Mark.None },
            _ => null,
        };
        if (plain is null)
        {
            issues.Warning("package.body.pin1Dot", $"The {package.Family} 3D body draws no pin-1 dot: pin1Dot is ignored.");
        }

        return plain ?? template;
    }

    /// <summary>How a reported dimension's unit follows its value: " mm", "°" or nothing for a count.</summary>
    private static string Unit(DimensionUnit unit) => unit switch
    {
        DimensionUnit.Degree => "°",
        DimensionUnit.Count => "",
        _ => " mm",
    };
}
