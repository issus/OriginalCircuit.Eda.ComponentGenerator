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
        new("b", "Termination width across Y, centred, where narrower than the body (for the 3D body; the lands follow IPC's chip rule on W; default W)", Required: false),
        new("B", "Width of the cathode band printed across the top at the cathode end (for the 3D body; default 0.15 L, 0 for none)", Required: false),
        new("B1", "The cathode band's offset: from the cathode end of the body to the band's near edge (for the 3D body; default the top termination plus 0.05)", Required: false),
        new("M", "Bottom mark size: the bar's width, the triangle's length or the tab's side (for the 3D body)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("anodeFirst", ParameterType.Boolean, "Whether pin 1 is the anode (on the left), as some makers number them; default false (pin 1 the cathode)"),
        new("pinFunctions", ParameterType.StringList, "What each pin is, in pin order (default K, A; A, K with anodeFirst): the pads take them as designators when they are distinct, 1 to 6 letters or digits"),
        new("wrapRound", ParameterType.Boolean, "Whether the terminations wrap round the ends (default true); otherwise they are pads on the underside only"),
        ChipSize.Parameter,
        new("bottomMark", ParameterType.String, "The polarity mark on the underside, for the 3D body: bar, triangle, tab or none (the default)", Allowed: ["none", "bar", "triangle", "tab"]),
        new("polarised", ParameterType.Boolean, "Whether the cathode is marked (default true). false for a part with no polarity, such as a bidirectional ESD diode: no bar on the silkscreen, no chamfer on the assembly outline, and no band on the body unless package.body.pin1Band asks for one (the bottom mark is as bottomMark gives it)"),
    ];

    /// <inheritdoc/>
    public override bool TakesEmitters => false;

    /// <inheritdoc/>
    public override bool TakesBoardHole => false;

    /// <inheritdoc/>
    public override bool TakesPlacedTerminals => false;

    /// <summary>Always two terminations.</summary>
    public override bool HasTwoTerminals(PackageDefinition package) => true;


    /// <summary>
    /// chip-led's reading, then the body's termination width (b) and band offset (B1), from
    /// request 20261214-1700. b runs at most the body's width, and the band (B1 + B) stays in the
    /// cathode half of the top.
    /// </summary>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        PackageGeometry? geometry = base.Build(reader);
        Dimension? b = reader.OptionalDim("b"), offset = reader.OptionalDim("B1"), band = reader.OptionalDim("B");
        if (geometry is null)
        {
            return null;
        }

        PackageDefinition p = reader.Package;
        if (b is { } width && (!(width.Nominal > 0) || width.Nominal > p.Dims["W"].Nominal + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("b"), "The termination width (b) must be greater than zero and at most the body's width W.");
            return null;
        }

        if (offset is { } o)
        {
            double l = p.Dims["L"].Nominal, bw = band?.Nominal ?? Math.Round(0.15 * l, 2);
            if (o.Nominal < 0)
            {
                reader.Issues.Error(reader.DimPath("B1"), "The band offset (B1) must be at least zero.");
                return null;
            }

            if (bw <= 0)
            {
                reader.Issues.Warning(reader.DimPath("B1"), "B1 places the cathode band, and B is 0 (no band): it is ignored.");
            }
            else if (o.Nominal + bw > (l / 2) + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("B1"), "The cathode band (B1 + B) must end by the middle of the top (L / 2).");
                return null;
            }
        }

        // An unpolarised part (a bidirectional ESD diode; request 20261217-0200) has no cathode mark.
        return reader.Bool("polarised", fallback: true) ? geometry : geometry with { Polarised = false };
    }
    /// <summary>The IPC-7351 name for a chip diode: DIOC, L and W in tenths of a millimetre, X, A in hundredths ("DIOC2012X100").</summary>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        return package.Dims.TryGetValue("L", out Dimension l) && package.Dims.TryGetValue("W", out Dimension w) && package.Dims.TryGetValue("A", out Dimension a)
            ? string.Create(CultureInfo.InvariantCulture, $"DIOC{Math.Round(l.Nominal * 10):00}{Math.Round(w.Nominal * 10):00}X{Math.Round(a.Nominal * 100):0}")
            : null;
    }
}
