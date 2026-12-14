using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Metal-frame (J-lead) multilayer ceramic capacitors: one chip, or two stacked, held between two
/// metal frames whose feet bend inward under the body (TDK CKG MegaCap, KEMET KPS, Murata KRM;
/// request 20261214-2240). IPC zero orientation: the frames along X, pin 1 on the left. Not
/// polarised. Dimensions follow TDK's drawing (mlcc_commercial_megacap p.3).
/// </summary>
public sealed class MetalFrameCapacitorFamily : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "metal-frame-capacitor";

    /// <inheritdoc/>
    public override string Title => "Metal-frame MLCC (single or stacked)";

    /// <inheritdoc/>
    public override string Description =>
        "Ceramic capacitor of one or two stacked chips held between two metal frames, each frame's foot bent inward under the body (TDK CKG, KEMET KPS, Murata KRM). " +
        "Draw it with the frames at the left and right, pin 1 on the left. L, W, T the part over its frames, E each foot's length under the body from the end.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("L", "Overall length over the frames (X)"),
        new("W", "Width (Y)"),
        new("T", "Height (maximum), from the board"),
        new("E", "Frame foot length under the body, from the outer end (TDK's \"metal-frame width\")"),
        new("F", "Frame foot width across the part (Y; default W)", Required: false),
        new("c", "Frame thickness, for the 3D body", Required: false),
        new("A1", "The chips' standoff above the board, for the 3D body", Required: false),
        TwoTerminal.GapSpec("E"),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("stack", ParameterType.Integer, "Chips between the frames: 1 (default) or 2 stacked (TDK CKG..N)"),
    ];

    /// <inheritdoc/>
    public override string DesignatorPrefix => "C";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension l = reader.Positive("L"), w = reader.Positive("W"), t = reader.Positive("T"), e = reader.Positive("E");
        Dimension? f = reader.OptionalDim("F"), c = reader.OptionalDim("c"), a1 = reader.OptionalDim("A1");
        LeadedReading.Positive(reader, ("F", f), ("c", c));
        foreach (string name in new[] { "L", "E" })
        {
            reader.WantTolerance(name);
        }

        int stack = reader.Int("stack", 1);
        if (reader.Failed)
        {
            return null;
        }

        if (stack is not (1 or 2))
        {
            reader.Issues.Error(reader.ParamPath("stack"), "A metal-frame capacitor holds 1 chip or 2 stacked: stack must be 1 or 2.");
            return null;
        }

        if (e.Max * 2 >= l.Min)
        {
            reader.Issues.Error(reader.DimPath("E"), "The two feet (2 × E) must be shorter than the length L.");
            return null;
        }

        Dimension foot = f ?? w;
        if (foot.Nominal > w.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("F"), "The foot width F must not exceed the width W.");
            return null;
        }

        if (c is { } frame && frame.Max * 2 >= l.Min - (2 * e.Max))
        {
            reader.Issues.Error(reader.DimPath("c"), "The frames (2 × c) must leave room for the chips between them.");
            return null;
        }

        if (a1 is { } standoff && (standoff.Min < 0 || standoff.Max >= t.Min))
        {
            reader.Issues.Error(reader.DimPath("A1"), "The chips' standoff A1 must be zero or more and under the height T.");
            return null;
        }

        Dimension? gap = TwoTerminal.StatedGap(reader, l, e, "E", out bool badGap);
        if (badGap)
        {
            return null;
        }

        // IPC-7351 (2005) Table 3-11, inward flat ribbon L: the frames' feet fold under the body as
        // a moulded capacitor's terminations do, with a fillet up the frame's outer face.
        IReadOnlyList<LeadRow> rows = TwoTerminal.Rows(LeadType.InwardL, l.Scale(0.5), e, foot);
        if (gap is not null)
        {
            rows = [.. rows.Select(r => r with { InnerGap = gap })];
        }

        return new PackageGeometry(Id, l, w, t.Max, rows) { Standoff = 0, Polarised = false };
    }
}
