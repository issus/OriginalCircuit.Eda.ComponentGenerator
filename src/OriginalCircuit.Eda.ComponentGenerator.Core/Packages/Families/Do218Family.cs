using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// DO-218 power diodes and TVS (Vishay SM8S/SM6S, Panjit SM5S/SM8S, Bourns 15KPA-SD; request
/// 20261214-2140). A moulded body with a metal heat-sink plate on its underside, set in from one end
/// and often wider than the moulding (its ears stand out of the long sides). One J-bend lead is
/// folded under the other end. Drawn with the heat sink on the left and the lead on the right, as
/// the makers draw it. The lead is pad 1 and the heat sink pad 2 (Vishay's Lead 1 and Lead 2). The
/// origin is the moulding's centre.
/// </summary>
public sealed class Do218Family : PackageFamily
{
    private static readonly string[] s_cathodes = ["lead", "heatsink"];

    /// <inheritdoc/>
    public override string Id => "do-218";

    /// <inheritdoc/>
    public override string Title => "DO-218 (heat-sink plate and one J-bend lead)";

    /// <inheritdoc/>
    public override string Description =>
        "Power diodes and TVS in DO-218AB/AC: a heat-sink plate under the body, set in from the left end and possibly wider than the moulding, and one J-bend lead folded under the right end. " +
        "Pad 1 is the lead, pad 2 the heat sink. Name them through package.pinout (A1/A2, or A/K).";

    /// <inheritdoc/>
    public override string DesignatorPrefix => "D";

    /// <inheritdoc/>
    public override bool IsTwoTerminal => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("E", "Moulding length along X (Vishay 13.3-13.7)"),
        new("D", "Moulding width along Y (Vishay 8.3-8.7)"),
        new("A", "Height (maximum)"),
        new("H", "Overall length from the moulding's left (heat-sink) end to the lead tip (Vishay 15.0-16.0)"),
        new("D2", "Heat-sink width along Y; may be wider than the moulding (Vishay 9.5-10.5)"),
        new("E2", "Heat-sink length along X (Vishay 8.7-9.3)"),
        new("E3", "From the moulding's left end to the heat sink's right end (Vishay 9.7-10.3): the heat sink is set in E3 − E2 from the left end"),
        new("b", "Lead width (Y) (Vishay 2.4-3.0)"),
        new("L", "The J lead's foot on the board, from its tip inwards (Vishay 1.5-2.5)"),
        new("A1", "Moulding standoff above the seating plane, for the 3D body (Vishay 0.10 nominal; default 0.1)", Required: false),
        new("A2", "Height of the lead's top where it leaves the body, for the 3D body (Vishay 2.5-3.5; default 60 % of A)", Required: false),
        new("c", "Lead thickness, for the 3D body (default 0.5)", Required: false),
        new("c2", "Heat-sink thickness, for the 3D body (default 40 % of A)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("polarised", ParameterType.Boolean, "Whether the part is unidirectional, its cathode marked (a bar on the silkscreen, a band on the body); default false, as for bidirectional TVS"),
        new("cathode", ParameterType.String, "Which terminal is the cathode on a polarised part (required with polarised): lead (pad 1) or heatsink (pad 2)", Allowed: s_cathodes),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension e = reader.Positive("E"), d = reader.Positive("D"), a = reader.Positive("A"), h = reader.Positive("H");
        Dimension d2 = reader.Positive("D2"), e2 = reader.Positive("E2"), e3 = reader.Positive("E3");
        Dimension b = reader.Positive("b"), l = reader.Positive("L");
        if (reader.Failed)
        {
            return null;
        }

        if (h.Nominal <= e.Nominal)
        {
            reader.Issues.Error(reader.DimPath("H"), FormattableString.Invariant($"The overall length H ({h.Nominal}) must exceed the moulding E ({e.Nominal}): the lead stands out of its right end."));
        }

        if (e3.Nominal > e.Nominal + 1e-9 || e2.Nominal > e3.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("E3"), FormattableString.Invariant($"The heat sink's right end E3 ({e3.Nominal}) must be within the moulding (E {e.Nominal}) and at least the heat sink's length (E2 {e2.Nominal}) from the left end."));
        }

        if (b.Nominal > d.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("b"), FormattableString.Invariant($"The lead (b {b.Nominal}) can't be wider than the moulding (D {d.Nominal})."));
        }

        if (h.Nominal - l.Nominal <= e3.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("L"), FormattableString.Invariant($"The lead's foot (L {l.Nominal} in from its tip at {h.Nominal}) would reach the heat sink (its right end at E3 {e3.Nominal})."));
        }

        foreach ((string name, double limit) in new[] { ("A1", a.Nominal), ("A2", a.Nominal) })
        {
            if (reader.OptionalDim(name) is { } x && (x.Min < 0 || x.Nominal >= limit))
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be at least zero and below the height (A).");
            }
        }

        foreach (string name in new[] { "c", "c2" })
        {
            if (reader.OptionalDim(name) is { } x && (x.Min <= 0 || x.Nominal >= a.Nominal))
            {
                reader.Issues.Error(reader.DimPath(name), $"{name} must be greater than zero and below the height (A).");
            }
        }

        bool polarised = reader.Bool("polarised");
        string? cathode = reader.String("cathode");
        if (polarised && cathode is null)
        {
            reader.Issues.Error(reader.ParamPath("cathode"), "A polarised DO-218 needs its cathode: lead (pad 1) or heatsink (pad 2), from the datasheet.");
        }
        else if (!polarised && cathode is not null)
        {
            reader.Issues.Error(reader.ParamPath("cathode"), "cathode marks a polarised part: set polarised true too.");
        }

        if (reader.Failed)
        {
            return null;
        }

        // From the moulding's centre: the lead tip is H − E/2 out on the right, the heat sink's outer
        // (left) end E/2 − (E3 − E2) out on the left. Tolerances stack worst case, as power-tab's do.
        Dimension half = e.Scale(0.5);
        Dimension leadTip = DimensionMath.Difference(h, half);
        Dimension sinkTip = DimensionMath.Sum(DimensionMath.Difference(half, e3), e2);

        // The lead: IPC-7351 (2005) Table 3-4, J leads. The heat sink lies flat on the board under the
        // body, which the 2005 standard has no table for: Table 3-12 (flat lug), as power-tab's tab.
        return new PackageGeometry(Id, e, d, a.Max,
        [
            new LeadRow(PackageSide.Left, LeadType.FlatLug, sinkTip, e2, d2, [new Lead("2", 0)]) { IsTab = true },
            new LeadRow(PackageSide.Right, LeadType.JLead, leadTip, l, b, [new Lead("1", 0)]),
        ])
        {
            Standoff = reader.OptionalDim("A1")?.Nominal ?? 0.1,
            Polarised = polarised,
            PolarityDesignator = cathode == "heatsink" ? "2" : "1",
        };
    }
}
