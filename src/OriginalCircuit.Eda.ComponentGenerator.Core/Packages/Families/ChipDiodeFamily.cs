using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Lead-less chip diodes (KYOCERA AVX SD0805, Comchip CDBU, MCC RB751S-40DP; request
/// 20261214-1500): a laminate or moulded block with a termination at each end and a cathode band,
/// no lens, its body the STEP library's ChipDiode. Read and landed as a top-mounted chip LED is: IPC-7351's chip rule (Tables 3-5 and 3-6,
/// split at 1608) or the bottom-only rule (Table 3-8), pin 1 the cathode on the left, its pads
/// named K and A.
/// </summary>
public sealed class ChipDiodeFamily : ChipLedFamily
{
    /// <inheritdoc/>
    public override string Id => "chip-diode";

    /// <inheritdoc/>
    public override string Title => "Chip diode";

    /// <inheritdoc/>
    public override string Description =>
        "Lead-less chip diode: a block with a termination at each end and a cathode band, no lens. " +
        "Drawn with the terminations at the left and right ends, pin 1 the cathode on the left (anodeFirst numbers the anode 1).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Length over the terminations (X)"),
        new("W", "Width (Y)"),
        new("A", "Height"),
        new("T", "Termination length along the underside, from each end"),
        new("T2", "Termination length along the top, from each end (for the 3D body; default T)", Required: false),
        new("G", "The space between the two terminations on the underside, when the drawing states it (REF or TYP taken as exact): it replaces the L − 2 × T tolerance stack in the IPC calculation where larger", Required: false),
        new("d", "Castellation diameter (for the 3D body; 0 for plain ends)", Required: false),
        new("c", "Plating thickness (for the 3D body)", Required: false),
        new("B", "Width of the cathode band printed across the top at the cathode end (for the 3D body; default 0.15 L, 0 for none)", Required: false),
        new("M", "Bottom mark size: the bar's width, the triangle's length or the tab's side (for the 3D body)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("anodeFirst", ParameterType.Boolean, "Whether pin 1 is the anode (on the left), as some makers number them; default false (pin 1 the cathode)"),
        new("pinFunctions", ParameterType.StringList, "What each pin is, in pin order (default K, A; A, K with anodeFirst): the pads take them as designators when they are distinct, 1 to 6 letters or digits"),
        new("wrapRound", ParameterType.Boolean, "Whether the terminations wrap round the ends (default true); otherwise they are pads on the underside only"),
        new("bottomMark", ParameterType.String, "The polarity mark on the underside, for the 3D body: bar, triangle, tab or none (the default)", Allowed: ["none", "bar", "triangle", "tab"]),
    ];

    /// <inheritdoc/>
    public override bool TakesEmitters => false;

    /// <inheritdoc/>
    public override bool TakesBoardHole => false;

    /// <inheritdoc/>
    public override bool TakesPlacedTerminals => false;

    /// <summary>Always two terminations.</summary>
    public override bool HasTwoTerminals(PackageDefinition package) => true;

    /// <summary>The IPC-7351 name for a chip diode: DIOC, L and W in tenths of a millimetre, X, A in hundredths ("DIOC2012X100").</summary>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Dims.TryGetValue("L", out Dimension l) && package.Dims.TryGetValue("W", out Dimension w) && package.Dims.TryGetValue("A", out Dimension a)
            ? string.Create(CultureInfo.InvariantCulture, $"DIOC{Math.Round(l.Nominal * 10):00}{Math.Round(w.Nominal * 10):00}X{Math.Round(a.Nominal * 100):0}")
            : null;
    }
}
