using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// Micro-X ceramic RF packages (Qorvo/RFMD NBB-300, DS131004 p.4; request 20261219-1400): a small
/// octagonal or round ceramic body with one flat strip lead out of each of its four sides, in a
/// cross, flush with the body's underside. IPC zero orientation: pin 1 the left lead, numbered
/// counter-clockwise (bottom, right, top), as a quad pack is; the origin is the body's centre.
/// The leads' lands are IPC-7351 flat lugs (IPC-7351 (2005) Table 3-12), the heel at the inner end
/// of each lead's exposed underside.
/// </summary>
public sealed class MicroXFamily : PackageFamily
{
    private static readonly string[] s_shapes = ["octagon", "round"];

    /// <inheritdoc/>
    public override string Id => "micro-x";

    /// <inheritdoc/>
    public override string Title => "Micro-X (ceramic body, one flat lead on each side)";

    /// <inheritdoc/>
    public override string Description =>
        "A small ceramic RF package with one flat strip lead out of each of its four sides, in a cross, flush with the body's underside (Qorvo/RFMD Micro-X). " +
        "Draw it with pin 1 the left lead; the others follow counter-clockwise (2 the bottom, 3 the right, 4 the top). " +
        "E is the span over the left and right lead tips, D over the top and bottom ones (default E), E1 the body across its flats (or its diameter), " +
        "b the width of leads 1 and 3, b2 of leads 2 and 4 (default b).";

    /// <inheritdoc/>
    public override bool Pin1OnSide(PackageDefinition package) => true;

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("E", "Span over the left and right lead tips (X) (NBB-300: 5.08)"),
        new("D", "Span over the top and bottom lead tips (Y) (default E)", Required: false),
        new("E1", "The body across its flats, or its diameter for a round body (NBB-300: 1.78)"),
        new("A", "Overall height (maximum) (NBB-300: 1.40)"),
        new("b", "Width of leads 1 and 3, left and right (NBB-300's RF leads: 0.51)"),
        new("b2", "Width of leads 2 and 4, bottom and top (NBB-300's ground leads: 1.02; default b)", Required: false),
        new("L", "Each lead's exposed underside from its tip (default the lead's length out of the body, (E − E1)/2)", Required: false),
        new("c", "Lead thickness, for the 3D body (NBB-300: 0.13)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("bodyShape", ParameterType.String, "The body's plan, for the 3D body and the outlines: octagon (the default, as the NBB-300 drawing shows) or round", Allowed: s_shapes),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension e = reader.Positive("E"), e1 = reader.Positive("E1"), a = reader.Positive("A"), b = reader.Positive("b");
        Dimension d = reader.OptionalDim("D") is not null ? reader.Positive("D") : e;
        Dimension b2 = reader.OptionalDim("b2") is not null ? reader.Positive("b2") : b;
        foreach (string name in new[] { "E", "E1", "b" })
        {
            reader.WantTolerance(name);
        }

        if (reader.Failed)
        {
            return null;
        }

        if (e.Nominal <= e1.Nominal + 1e-9 || d.Nominal <= e1.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath(e.Nominal <= e1.Nominal + 1e-9 ? "E" : "D"), FormattableString.Invariant($"The lead spans (E {e.Nominal}, D {d.Nominal}) must exceed the body (E1 {e1.Nominal}): the leads stand out of it."));
            return null;
        }

        if (b.Max >= e1.Nominal - 1e-9 || b2.Max >= e1.Nominal - 1e-9)
        {
            reader.Issues.Error(reader.DimPath(b.Max >= e1.Nominal - 1e-9 ? "b" : "b2"), FormattableString.Invariant($"A lead must be narrower than the body (E1 {e1.Nominal}) it leaves."));
            return null;
        }

        // The leads' exposed undersides: given, or the length out of the body, which is shorter
        // along whichever span is the smaller.
        Dimension lx, ly;
        if (reader.OptionalDim("L") is not null)
        {
            Dimension l = reader.Positive("L");
            if (reader.Failed)
            {
                return null;
            }

            if (l.Nominal > (Math.Min(e.Nominal, d.Nominal) / 2) + 1e-9)
            {
                reader.Issues.Error(reader.DimPath("L"), FormattableString.Invariant($"The leads' exposed undersides (L {l.Nominal}) can't reach past the body's centre: at most {Math.Min(e.Nominal, d.Nominal) / 2}."));
                return null;
            }

            (lx, ly) = (l, l);
        }
        else
        {
            lx = Dimension.Exact(Math.Round((e.Nominal - e1.Nominal) / 2, 6));
            ly = Dimension.Exact(Math.Round((d.Nominal - e1.Nominal) / 2, 6));
        }

        // Counter-clockwise from the left, as quad packs number (LeadLayout.Quad).
        List<LeadRow> rows =
        [
            new(PackageSide.Left, LeadType.FlatLug, e.Scale(0.5), lx, b, [new Lead("1", 0)]),
            new(PackageSide.Bottom, LeadType.FlatLug, d.Scale(0.5), ly, b2, [new Lead("2", 0)]),
            new(PackageSide.Right, LeadType.FlatLug, e.Scale(0.5), lx, b, [new Lead("3", 0)]),
            new(PackageSide.Top, LeadType.FlatLug, d.Scale(0.5), ly, b2, [new Lead("4", 0)]),
        ];
        return new PackageGeometry(Id, e1, e1, a.Max, rows);
    }
}
