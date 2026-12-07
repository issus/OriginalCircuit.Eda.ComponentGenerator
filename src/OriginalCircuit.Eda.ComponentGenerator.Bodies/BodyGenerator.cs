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
public sealed record BodyTerminal(string Name, double X, double Y);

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

        if (LeadedBodies.Unsupported(package) is string reason)
        {
            issues.Warning("package.params.omit", $"No 3D body: {reason}.");
            return null;
        }

        try
        {
            Palette palette = PaletteFor(package, issues);
            var options = new ComponentBuildOptions(
                BuildVariant.Nominal,
                package.Body?.Simplified == true ? DetailLevel.Simplified : DetailLevel.Full,
                palette);
            ComponentModel model = factory is not null ? factory(package, modelName, palette).Build(options) : custom!(package, modelName, options, pads ?? []);
            string step = model.ToStep().ToText();
            string? padNumber = ExposedPadNumber(package);
            var terminals = model.Terminals.Select(t => new BodyTerminal(
                t.Function == "pad" && padNumber is not null ? padNumber : t.Name,
                Math.Round(t.Position.X, 6),
                Math.Round(t.Position.Y, 6))).ToList();
            var notes = new List<string>();
            notes.AddRange(model.Report.Assumptions.Select(a => $"assumed {a.Name} = {a.Used.ToString("0.####", CultureInfo.InvariantCulture)} mm{(a.Value.Note is string why ? $" ({why})" : "")}"));
            notes.AddRange(model.Report.Degradations.Select(d => $"simplified: {d}"));
            if (LeadedBodies.Missing(package) is string missing)
            {
                notes.Add($"simplified: {missing}");
            }

            foreach (string w in model.Report.Warnings)
            {
                issues.Warning("package", $"3D body: {w}");
            }

            return new BodyResult(modelName, step, Math.Round(model.ActualBounds.Max.Z, 6), terminals, notes);
        }
        catch (Exception ex) when (ex is ArgumentException or ModelingException or InvalidOperationException)
        {
            issues.Error("package", $"The 3D body could not be built: {ex.Message}");
            return null;
        }
    }

    /// <summary>The exposed pad number the definition gives, which may differ from the template's (one more than the last lead).</summary>
    private static string? ExposedPadNumber(PackageDefinition package) =>
        (package.Params is not null && package.Params.TryGetValue("exposedPadNumber", out System.Text.Json.JsonElement e) && e.ValueKind == System.Text.Json.JsonValueKind.String ? e.GetString() : null) ?? LeadedBodies.Centred(package)?.Number;

    /// <summary>Converts a definition dimension to a STEP template dimension.</summary>
    public static StepDim ToDim(Dimension d) =>
        d.GivenMin is null && d.GivenMax is null ? new StepDim(d.Nominal) : new StepDim(d.Nominal, d.Min, d.Max);

    private static Func<PackageDefinition, string, Palette, PackageTemplate>? TemplateFor(string family) => family switch
    {
        "chip-resistor" or "chip-capacitor" or "chip-inductor" => ChipBodies.Build,
        "soic" => LeadedBodies.Soic,
        "sop" => LeadedBodies.Sop,
        "sot-23" => LeadedBodies.Sot23,
        "sot-flat-lead" => LeadedBodies.SotFlat,
        "sot-143" => LeadedBodies.Sot143,
        "sot-223" => LeadedBodies.Sot223,
        "qfp" => LeadedBodies.Qfp,
        "qfn" or "dfn" => LeadedBodies.NoLead,
        "sod" or "do-214" => LeadedBodies.Sod,
        "moulded-capacitor" => LeadedBodies.MouldedCapacitor,
        "sot-89" => LeadedBodies.Sot89,
        "power-tab" => LeadedBodies.PowerTab,
        "chip-array" => LeadedBodies.ChipArray,
        "aluminium-electrolytic" => LeadedBodies.Electrolytic,
        "wound-inductor" => LeadedBodies.WoundInductor,
        "lga" => LeadedBodies.Lga,
        "crystal-2" or "crystal-4" => LeadedBodies.Crystal,
        "bga" => AreaArrayBodies.Bga,
        _ => null,
    };

    /// <summary>Families the STEP library has no template for, built from primitives with its custom builder.</summary>
    private static Func<PackageDefinition, string, ComponentBuildOptions, IReadOnlyList<Pad>, ComponentModel>? CustomFor(string family) => family switch
    {
        "pin-header" => ThroughHoleBodies.PinHeader,
        "custom" => ThroughHoleBodies.Custom,
        "radial" => ThroughHoleBodies.Radial,
        "axial" => ThroughHoleBodies.Axial,
        "to-220" => ThroughHoleBodies.To220,
        _ => null,
    };

    private static Palette PaletteFor(PackageDefinition package, IssueList issues)
    {
        if (package.Body?.Colour is not string hex)
        {
            return Palette.Default;
        }

        if (hex.Length != 7 || hex[0] != '#' || !hex.Skip(1).All(Uri.IsHexDigit))
        {
            issues.Error("package.body.colour", $"'{hex}' is not a colour: use #RRGGBB.");
            return Palette.Default;
        }

        // The body colour paints the moulding: epoxy, a resistor's overcoat, ceramic and ferrite.
        Appearance a = Appearance.FromHex(hex, "body");
        return Palette.Default with { Epoxy = a, Overcoat = a, Ceramic = a, Ferrite = a };
    }
}
