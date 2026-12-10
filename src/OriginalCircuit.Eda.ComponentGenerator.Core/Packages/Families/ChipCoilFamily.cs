using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Wire-wound chip inductors (RF chip coils: Murata LQW and JELF, Coilcraft CS): a ceramic former
/// shaped like a dumbbell, a flange at each end standing on its terminal and a winding round the
/// barrel between them, under an optional resin coat. IPC zero orientation: terminals along X, pin
/// 1 on the left. The lands are IPC-7351's chip lands, as for any chip inductor (INDC), or its
/// bottom-only lands where the terminations stay under the flanges.
/// </summary>
public sealed class ChipCoilFamily : PackageFamily
{
    private static readonly string[] s_terminations = ["wraparound", "bottom-only"];

    /// <inheritdoc/>
    public override string Id => "chip-coil";

    /// <inheritdoc/>
    public override string Title => "Wire-wound chip inductor (chip coil)";

    /// <inheritdoc/>
    public override string Description =>
        "Wire-wound chip inductor: a ceramic former with a flange on each terminal and the winding round the barrel between them (Murata LQW and JELF, Coilcraft CS). " +
        "Drawn with the terminals at the left and right ends, pin 1 on the left. L, W, H the part, T the terminal length from each end; " +
        "W1 the width over the winding when it stands out beyond the flanges.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Length over the terminals, along the terminal axis"),
        new("W", "Width of the former and terminals, across the terminal axis"),
        new("H", "Height above the board (T on Murata drawings)"),
        new("T", "Terminal length from each end, on the underside (e on Murata drawings)"),
        new("W1", "Width over the winding, when it stands out beyond the flanges (W* on Murata drawings; default W)", Required: false),
        new("c", "Terminal thickness under the flange, for the 3D body (default 0.2 × H)", Required: false),
        new("d", "Wire diameter, for the 3D body (default 0.1 × W)", Required: false),
        new("F", "Flange length along the terminal axis, for the 3D body (default T)", Required: false),
        new("Hc", "Thickness of the resin coat across the top, for the 3D body (default 0.25 × H; 0 for none: the flanges stand to the full height)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("terminations", ParameterType.String,
            "Which IPC-7351 lands: wraparound (the default: Tables 3-5 and 3-6, chip lands, for terminations that run up the flange ends) or bottom-only (Table 3-8, for terminations under the flanges only)",
            Allowed: s_terminations),
        new("turns", ParameterType.Integer, "The number of turns drawn on the 3D body (default as many as fit)"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "L";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <summary>
    /// "INDWW 0402_1005 - 0.5MM": a chip coil of one case size and height is its own body, apart
    /// from a multilayer chip inductor of the same size (IND 0402_1005 - 0.5MM).
    /// </summary>
    public override string? DefaultPackageName(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        if (!package.Dims.TryGetValue("L", out Dimension l) || !package.Dims.TryGetValue("W", out Dimension w))
        {
            return null;
        }

        string metric = ChipFamily.MetricCode(l.Nominal, w.Nominal);
        string size = ChipFamily.ImperialCode(metric) is string imperial ? $"{imperial}_{metric}" : metric;
        return package.Dims.TryGetValue("H", out Dimension h)
            ? string.Create(CultureInfo.InvariantCulture, $"INDWW {size} - {h.Max:0.0#}MM")
            : $"INDWW {size}";
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), h = reader.Positive("H"), t = reader.Positive("T");
        foreach (string name in new[] { "L", "W", "T" })
        {
            reader.WantTolerance(name);
        }

        Dimension? winding = reader.OptionalDim("W1"), thickness = reader.OptionalDim("c"), wire = reader.OptionalDim("d");
        Dimension? flange = reader.OptionalDim("F"), coat = reader.OptionalDim("Hc");
        if (reader.Failed)
        {
            return null;
        }

        // The checks the STEP template makes, reported against the dimensions.
        if (t.Nominal * 2 >= l.Nominal)
        {
            reader.Issues.Error(reader.DimPath("T"), $"The terminals (2 × T = {PackageReader.F(2 * t.Nominal)}) must be shorter than the length L ({PackageReader.F(l.Nominal)}).");
            return null;
        }

        if (t.Max * 2 >= l.Min)
        {
            reader.Issues.Warning(reader.DimPath("T"), $"The worst case stated is self-inconsistent: 2 × T max ({PackageReader.F(2 * t.Max)}) is not shorter than L min ({PackageReader.F(l.Min)}). The lands are calculated from it as given; check them against the manufacturer's pattern.");
        }

        double d = wire?.Nominal ?? 0.1 * w.Nominal;
        if (wire is { } given && given.Nominal <= 0)
        {
            reader.Issues.Error(reader.DimPath("d"), "The wire diameter d must be greater than zero.");
            return null;
        }

        if (winding is { } over && (over.Nominal <= 2 * d || over.Nominal > w.Nominal + (2 * d) + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("W1"), FormattableString.Invariant(
                $"The width over the winding W1 ({over.Nominal}) must be more than two wire diameters ({Math.Round(2 * d, 3)}) and at most W + 2 × d ({Math.Round(w.Nominal + (2 * d), 3)}): the barrel is W1 less two wires wide, and no wider than the flanges."));
            return null;
        }

        if (flange is { } f && (f.Nominal <= 0 || f.Nominal * 2 >= l.Nominal))
        {
            reader.Issues.Error(reader.DimPath("F"), "The flanges (2 × F) must be greater than zero and shorter than the length L.");
            return null;
        }

        double c = thickness?.Nominal ?? 0.2 * h.Nominal, top = coat?.Nominal ?? 0.25 * h.Nominal;
        if (thickness is { Nominal: <= 0 } || coat is { Nominal: < 0 } || c + top >= h.Nominal)
        {
            reader.Issues.Error(reader.DimPath(thickness is { Nominal: <= 0 } ? "c" : "Hc"), FormattableString.Invariant(
                $"The terminal thickness c ({Math.Round(c, 3)}) must be greater than zero, the coat Hc ({Math.Round(top, 3)}) at least zero, and the two together less than the height H ({h.Nominal})."));
            return null;
        }

        // The barrel stands a wire above the terminals and its top a wire below the coat (or one and
        // a half below the flange tops without one).
        double barrelTop = top > 0 ? h.Nominal - top - d : h.Nominal - (1.5 * d);
        if (barrelTop - (c + d) <= 0)
        {
            reader.Issues.Error(reader.DimPath("Hc"), FormattableString.Invariant(
                $"No room for the barrel: it stands on the terminals (c {Math.Round(c, 3)}) with a wire (d {Math.Round(d, 3)}) under it and another under the coat (Hc {Math.Round(top, 3)}), in a height H of {h.Nominal}."));
            return null;
        }

        if (reader.Int("turns", 1) < 1)
        {
            reader.Issues.Error(reader.ParamPath("turns"), "turns must be at least 1.");
            return null;
        }

        // IPC-7351 (2005): chip inductors (INDC) take the chip lands, Tables 3-5 and 3-6 split at
        // 1608 (0603); terminations kept under the flanges take Table 3-8's bottom-only lands.
        LeadType type = reader.String("terminations", "wraparound") == "bottom-only" ? LeadType.BottomOnly
            : l.Nominal >= 1.6 - 1e-9 ? LeadType.Chip : LeadType.ChipSmall;
        Dimension tip = l.Scale(0.5);
        LeadRow left = new(PackageSide.Left, type, tip, t, w, [new Lead("1", 0)]);
        LeadRow right = new(PackageSide.Right, type, tip, t, w, [new Lead("2", 0)]);

        // The body outline takes the winding where it stands out beyond the flanges.
        Dimension body = winding is { } wide && wide.Nominal > w.Nominal ? wide : w;
        return new PackageGeometry(Id, l, body, h.Max, [left, right]) { Polarised = false };
    }
}
