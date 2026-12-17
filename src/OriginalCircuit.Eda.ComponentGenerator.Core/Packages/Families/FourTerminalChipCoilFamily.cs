using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Four-terminal wire-wound chips (request 20261217-0400: TDK ATB2012 baluns, TDK ACM and Murata
/// DLW common-mode chokes): a ferrite drum core, a flange at each end carrying two terminals at the
/// corners of its underside, the winding round the barrel between them and an optional ferrite plate
/// across the top. IPC zero orientation: the flanges at the left and right, pin 1 top left, numbered
/// counter-clockwise (1 and 2 on the left, 3 and 4 on the right). The lands are chip-coil's: IPC-7351's
/// chip lands (Tables 3-5 and 3-6) for terminations that run up the ends, or its bottom-only lands
/// (Table 3-8) for terminations kept under the flanges, two to each end.
/// </summary>
public sealed class FourTerminalChipCoilFamily : PackageFamily
{
    private static readonly string[] s_terminations = ["wraparound", "bottom-only"];

    /// <inheritdoc/>
    public override string Id => "chip-coil-4";

    /// <inheritdoc/>
    public override string Title => "Four-terminal wire-wound chip (balun, common-mode choke)";

    /// <inheritdoc/>
    public override string Description =>
        "Wire-wound chip with two terminals on each flange: a ferrite drum core wound between its flanges, with an optional ferrite plate across the top (TDK ATB and ACM, Murata DLW). " +
        "Drawn with the flanges at the left and right, pin 1 top left, numbered counter-clockwise: 1 and 2 down the left, 3 and 4 up the right. " +
        "L, W, H the part; T each terminal's length under its flange from the end, b its width; e the pitch between a flange's two terminals or g the gap between them (default: flush with the sides).";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Length over the flanges, along X"),
        new("W", "Width of the flanges, across them (Y)"),
        new("H", "Height above the board, over the top plate where there is one"),
        new("T", "Each terminal's length under its flange, from the end"),
        new("b", "Each terminal's width, across the flange (Y)"),
        new("e", "The centre-to-centre pitch of a flange's two terminals (give e or g; default the terminals flush with the sides, W - b)", Required: false),
        new("g", "The gap between a flange's two terminals, in place of e", Required: false),
        new("F", "Flange length along X, from the end, for the 3D body (default T)", Required: false),
        new("T1", "How far the terminals climb the end face, for the 3D body (default 0.25 × H)", Required: false),
        new("P", "Thickness of the ferrite plate across the top, for the 3D body (default 0: no plate)", Required: false),
        new("W1", "Width over the winding, for the 3D body (default W)", Required: false),
        new("d", "Wire diameter, for the 3D body (default 0.06 × W)", Required: false),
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

    /// <summary>"INDWW4 0805_2012 - 1.3MM": the case size and the largest height.</summary>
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
            ? string.Create(CultureInfo.InvariantCulture, $"INDWW4 {size} - {h.Max:0.0#}MM")
            : $"INDWW4 {size}";
    }

    /// <summary>The pitch of a flange's two terminals: e, or g + b, or W - b (flush with the sides).</summary>
    public static double Pitch(PackageDefinition package)
    {
        ArgumentNullException.ThrowIfNull(package);
        double b = package.Dims["b"].Nominal;
        return package.Dims.TryGetValue("e", out Dimension e) ? e.Nominal
            : package.Dims.TryGetValue("g", out Dimension g) ? g.Nominal + b
            : package.Dims["W"].Nominal - b;
    }

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        ArgumentNullException.ThrowIfNull(reader);
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), h = reader.Positive("H"), t = reader.Positive("T"), b = reader.Positive("b");
        foreach (string name in new[] { "L", "W", "T", "b" })
        {
            reader.WantTolerance(name);
        }

        Dimension? pitch = reader.OptionalDim("e"), gap = reader.OptionalDim("g"), flange = reader.OptionalDim("F");
        Dimension? rise = reader.OptionalDim("T1"), plate = reader.OptionalDim("P"), winding = reader.OptionalDim("W1"), wire = reader.OptionalDim("d");
        if (reader.Failed)
        {
            return null;
        }

        if (pitch is not null && gap is not null)
        {
            reader.Issues.Error(reader.DimPath("g"), "Give the terminals' pitch e or their gap g, not both.");
            return null;
        }

        double e = pitch?.Nominal ?? (gap is { } gg ? gg.Nominal + b.Nominal : w.Nominal - b.Nominal);
        if (!(e > b.Nominal) || e + b.Nominal > w.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath(pitch is not null ? "e" : gap is not null ? "g" : "b"), FormattableString.Invariant(
                $"A flange's two terminals ({b.Nominal} wide at {Math.Round(e, 4)} pitch) must be apart and within the width W ({w.Nominal})."));
            return null;
        }

        double f = flange?.Nominal ?? t.Nominal;
        if (t.Nominal * 2 >= l.Nominal || f * 2 >= l.Nominal || t.Nominal > f + 1e-9)
        {
            reader.Issues.Error(reader.DimPath(flange is not null && f * 2 >= l.Nominal ? "F" : "T"), FormattableString.Invariant(
                $"The flanges (F {f}) and the terminals under them (T {t.Nominal}) must each be shorter than half the length L ({l.Nominal}), and the terminals no longer than the flanges."));
            return null;
        }

        if (rise is { Nominal: <= 0 } || plate is { Nominal: < 0 } || (plate is { } pp && pp.Nominal >= h.Nominal) || winding is { Nominal: <= 0 } || wire is { Nominal: <= 0 })
        {
            string which = rise is { Nominal: <= 0 } ? "T1" : plate is not null && (plate.Value.Nominal < 0 || plate.Value.Nominal >= h.Nominal) ? "P" : winding is { Nominal: <= 0 } ? "W1" : "d";
            reader.Issues.Error(reader.DimPath(which), "T1, W1 and d must be greater than zero, and the plate P at least zero and less than the height H.");
            return null;
        }

        if (reader.Int("turns", 1) < 1)
        {
            reader.Issues.Error(reader.ParamPath("turns"), "turns must be at least 1.");
            return null;
        }

        // As chip-coil: IPC-7351 (2005) chip lands, Tables 3-5 and 3-6 split at 1608, or Table 3-8's
        // bottom-only lands for terminations kept under the flanges.
        LeadType type = reader.String("terminations", "wraparound") == "bottom-only" ? LeadType.BottomOnly
            : l.Nominal >= 1.6 - 1e-9 ? LeadType.Chip : LeadType.ChipSmall;
        Dimension tip = l.Scale(0.5);
        double half = Math.Round(e / 2, 9);
        LeadRow left = new(PackageSide.Left, type, tip, t, b, [new Lead("1", half), new Lead("2", -half)]);
        LeadRow right = new(PackageSide.Right, type, tip, t, b, [new Lead("3", -half), new Lead("4", half)]);
        Dimension body = winding is { } wide && wide.Nominal > w.Nominal ? wide : w;
        return new PackageGeometry(Id, l, body, h.Max, [left, right]);
    }
}
