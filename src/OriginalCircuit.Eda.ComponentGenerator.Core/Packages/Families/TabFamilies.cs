using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>Worst-case sums and differences of toleranced dimensions.</summary>
internal static class DimensionMath
{
    public static Dimension Sum(Dimension a, Dimension b) => new(a.Min + b.Min, a.Nominal + b.Nominal, a.Max + b.Max);

    public static Dimension Difference(Dimension a, Dimension b) => new(a.Min - b.Max, a.Nominal - b.Nominal, a.Max - b.Min);
}

/// <summary>
/// SOT-89 style packages (JEDEC TO-243): flat leads on the left, the centre one joined under the
/// body to a tab that stands out of the right side. IPC zero orientation: leads on the left with
/// pin 1 at the top, tab on the right. The tab is the centre lead's terminal and has its number.
/// </summary>
public sealed class Sot89Family : PackageFamily
{
    /// <inheritdoc/>
    public override string Id => "sot-89";

    /// <inheritdoc/>
    public override string Title => "SOT-89";

    /// <inheritdoc/>
    public override string Description =>
        "Flat leads on one side, the centre lead running under the body to a tab on the other. Draw it with the leads on the left (pin 1 at the top) and the tab on the right. " +
        "E is the overall length from lead tips to tab end, E1 the body, L how far the leads stand out of the body.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length along the row of leads (Y)"),
        new("E1", "Body width from the lead side to the tab side (X)"),
        new("E", "Overall length from the lead tips to the tab end (X; HE)"),
        new("A", "Height (maximum)"),
        new("e", "Lead pitch"),
        new("b", "Outer lead width"),
        new("b1", "Centre lead width"),
        new("b2", "Tab width (D1 on some drawings)"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "How far the leads stand out of the body"),
        new("L1", "The tab land's contact length from the tab end inwards, including the paddle under the body (default: the tab protrusion plus three quarters of E1)", Required: false),
        new("L2", "How far the tab stands out of the body, with leads on the tab side (default L3)", Required: false),
        new("L3", "How far the tab-side leads stand out of the body, with leads on the tab side (default L; Nisshinbo SOT-89-5: 0.85 against L 1.0)", Required: false),
        new("R", "The radius of the tab's two outer corners in plan, for the 3D body (Diodes SOT89-5: R0.2; default square)", Required: false),
        new("b3", "The width of the tab beyond the body edge, where it steps down to a stub, for the 3D body (Nisshinbo SOT-89-5: 0.4 against b2 1.6; default b2)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leads", ParameterType.Integer, "Number of leads (odd; the centre one carries the tab); default 3"),
        new("tabSideLeads", ParameterType.Boolean, "Two more leads on the tab side, either side of the tab and opposite the outer leads, numbered on counter-clockwise (SOT-89-5: 4 at the bottom right, 5 at the top right). E is then the overall length over the leads, and sets their tip-to-tip span; they stand out L3 (default L), the tab L2 (default L3). Three leads only"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e1 = reader.Positive("E1"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), b1 = reader.Positive("b1"), b2 = reader.Positive("b2"), l = reader.Positive("L");
        foreach (string name in new[] { "E", "b", "b1", "L" })
        {
            reader.WantTolerance(name);
        }

        int leads = reader.Int("leads", 3);
        if (leads < 3 || leads > 15 || leads % 2 == 0)
        {
            reader.Issues.Error(reader.ParamPath("leads"), "leads must be odd, between 3 and 15.");
            return null;
        }

        if (reader.Failed)
        {
            return null;
        }

        bool tabSide = reader.Bool("tabSideLeads");
        if (tabSide && leads != 3)
        {
            reader.Issues.Error(reader.ParamPath("tabSideLeads"), "Leads on the tab side go with three leads on the lead side (SOT-89-5).");
            return null;
        }

        Dimension? stub = reader.OptionalDim("L2");
        if (stub is not null && !tabSide)
        {
            reader.Issues.Error(reader.DimPath("L2"), "L2 is the tab's stand-out with leads on the tab side: give tabSideLeads, or E for the tab end.");
            return null;
        }

        Dimension? opposite = reader.OptionalDim("L3");
        if (opposite is not null && !tabSide)
        {
            reader.Issues.Error(reader.DimPath("L3"), "L3 is the tab-side leads' stand-out: give tabSideLeads.");
            return null;
        }

        if (reader.OptionalDim("b3") is { } narrow && (narrow.Min <= 0 || narrow.Nominal > b2.Nominal + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("b3"), "The tab's stub (b3) must be wider than zero and no wider than the tab (b2).");
            return null;
        }

        Dimension l3 = opposite ?? l;
        Dimension leadTip = DimensionMath.Sum(e1.Scale(0.5), l), tabSideTip = leadTip;
        if (tabSide)
        {
            // The leads on both sides set the tip-to-tip span, E, known far better than E1 + L + L3
            // stacked (Nisshinbo SOT-89-5: 4.35 ± 0.1 against 4.0 to 5.0; request 20261211-0600). Each
            // side's tip is half E, moved by half the difference in stand-out, so the two rows' spans
            // (twice their tips) have E's tolerance.
            double shift = (l.Nominal - l3.Nominal) / 2;
            leadTip = DimensionMath.Sum(e.Scale(0.5), Dimension.Exact(shift));
            tabSideTip = DimensionMath.Sum(e.Scale(0.5), Dimension.Exact(-shift));
            double stacked = e1.Nominal + l.Nominal + l3.Nominal;
            if (Math.Abs(e.Nominal - stacked) > 0.1 + 1e-9)
            {
                reader.Issues.Warning(reader.DimPath("E"), FormattableString.Invariant($"E ({e.Nominal}) is not E1 + L + L3 ({Math.Round(stacked, 3)}): with leads on both sides E is the length over them. The lands take their span from E."));
            }
        }

        Dimension tabTip = tabSide ? DimensionMath.Sum(e1.Scale(0.5), stub ?? l3) : DimensionMath.Difference(e, leadTip);
        Dimension protrusion = DimensionMath.Difference(tabTip, e1.Scale(0.5));

        if (protrusion.Nominal <= 0)
        {
            reader.Issues.Error(reader.DimPath("E"), "E must exceed E1 + L: the tab must stand out of the body.");
            return null;
        }

        if (b2.Nominal < b1.Nominal || (b2.Nominal / 2) + (b.Nominal / 2) >= pitch.Nominal)
        {
            reader.Issues.Error(reader.DimPath("b2"), "The tab must be at least as wide as the centre lead and clear of the outer leads (b2/2 + b/2 < e).");
            return null;
        }

        // The radius rounds the tab's outer corners: the stub's, where the tab steps down to one (b3).
        double rounded = reader.OptionalDim("b3")?.Nominal ?? b2.Nominal;
        if (reader.OptionalDim("R") is { } radius && (radius.Min < 0 || radius.Max >= rounded / 2))
        {
            reader.Issues.Error(reader.DimPath("R"), "The tab's corner radius must be at least zero and less than half the tab width (b2, or the stub's b3).");
            return null;
        }

        Dimension tabContact = reader.OptionalDim("L1") ?? DimensionMath.Sum(protrusion, e1.Scale(0.75));
        int centre = (leads + 1) / 2;
        var leadList = LeadLayout.Offsets(PackageSide.Left, leads, pitch.Nominal)
            .Select((o, i) => new Lead((i + 1).ToString(CultureInfo.InvariantCulture), o, i + 1 == centre ? b1 : null)).ToList();
        var tab = new Lead(centre.ToString(CultureInfo.InvariantCulture), 0);

        // IPC-7351 (2005) Table 3-12, flat lug leads, for the flat leads and the tab alike.
        List<LeadRow> rows =
        [
            new LeadRow(PackageSide.Left, LeadType.FlatLug, leadTip, l, b, leadList),
            new LeadRow(PackageSide.Right, LeadType.FlatLug, tabTip, tabContact, b2, [tab]) { IsTab = true },
        ];
        if (tabSide)
        {
            // Opposite leads 3 and 1, numbered on up the right side.
            rows.Add(new LeadRow(PackageSide.Right, LeadType.FlatLug, tabSideTip, l3, b, [new Lead("4", -pitch.Nominal), new Lead("5", pitch.Nominal)]));
        }

        return new PackageGeometry(Id, e1, d, a.Max, rows) { Standoff = 0 };
    }
}

/// <summary>
/// Power packages with a heat-sink tab (DPAK / TO-252, D²PAK / TO-263 and their multi-lead forms):
/// gull-wing leads on the left, the tab on the seating plane under the body standing out of the
/// right side. A lead place can be cut to a stub (the centre lead of the three-lead forms); the
/// tab then takes its number. Symbols follow the JEDEC drawings: D and H along X, E along Y.
/// </summary>
public sealed class PowerTabFamily : PackageFamily
{
    private static readonly string[] s_kinds = ["TO-252", "TO-263", "TO-268", "DPAK", "D2PAK", "D3PAK"];

    /// <inheritdoc/>
    public override string Id => "power-tab";

    /// <inheritdoc/>
    public override string Title => "DPAK / D²PAK (TO-252 / TO-263)";

    /// <inheritdoc/>
    public override string Description =>
        "Gull-wing leads on one side and a heat-sink tab on the other. Draw it with the leads on the left (place 1 at the top) and the tab on the right. " +
        "D is the body length from the lead side to the tab side, H the overall length from lead tips to tab end (or L1 the leads' length from the body), L3 how far the tab stands out of the body, D1 the tab's exposed underside.";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Body length from the lead side to the tab side (X)"),
        new("E", "Body width along the row of leads (Y)"),
        new("H", "Overall length from the lead tips to the tab end (X). Give H or L1, or both without L3", Required: false),
        new("L1", "The leads' length from the body edge to their tips, instead of H, where the drawing gives that (LTC DD-Pak: .143 +.012/-.020 in). The lead tips are then D/2 + L1 from the centre", Required: false),
        new("A2", "Height of the leads' centre line where they leave the body, for the 3D body (LTC DD-Pak: .095-.115 in; default 40 % of A)", Required: false),
        new("A", "Height (maximum)"),
        new("e", "Lead pitch"),
        new("b", "Lead width"),
        new("c", "Lead thickness (for the 3D body)", Required: false),
        new("L", "Foot length (JEDEC L)"),
        new("b3", "Tab width (Y; E1 on some drawings)"),
        new("c2", "Tab thickness (for the 3D body)", Required: false),
        new("E2", "The tab's width where it leaves the body, where it is wider than its exposed underside b3, for the 3D body (TI KTT: about the body's width, 9.65-10.67, against b3 6.22; default b3)", Required: false),
        new("b4", "The width of the tab's end, where its corners are chamfered, for the 3D body (LTC DD-Pak: .256 in, 15° chamfers; default E2, square; the corners are chamfered at 15° to the end edge)", Required: false),
        new("L3", "How far the tab stands out of the body. Left out when H and L1 are both given, it is H − D − L1 (Nexperia LFPAK56: the drawing gives the leads from the body and H overall)", Required: false),
        new("D1", "Length of the tab's exposed underside, from its end inwards"),
        new("L2", "How far a cut lead's stub stands out of the body, for the 3D body (ST D2PAK: 1.30-1.75; default 1 mm or less)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("leads", ParameterType.Integer, "Number of lead places, including a cut one", Required: true),
        new("cutLead", ParameterType.Integer, "The place (1 at the top) whose lead is cut to a stub, if any"),
        new("tabPin", ParameterType.String, "The tab's pin number (default: the cut lead's number, else one past the last lead)"),
        new("kind", ParameterType.String, "The package name for the 3D model", Allowed: s_kinds),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A");
        Dimension? h = reader.OptionalDim("H") is null ? null : reader.Positive("H");
        Dimension? l1 = reader.OptionalDim("L1") is null ? null : reader.Positive("L1");
        bool hasL3 = reader.Package.Dims.ContainsKey("L3");
        if (h is null && l1 is null)
        {
            reader.Issues.Error(reader.DimPath("H"), "Give H, the overall length, or L1, the leads' length from the body.");
        }
        else if (h is not null && l1 is not null && hasL3)
        {
            reader.Issues.Error(reader.DimPath("L1"), "H, L1 and L3 together say the length twice: give two of them.");
        }
        else if (!hasL3 && (h is null || l1 is null))
        {
            reader.Issues.Error(reader.DimPath("L3"), "Give L3, how far the tab stands out of the body, or both H and L1 to derive it.");
        }

        Dimension pitch = reader.Positive("e"), b = reader.Positive("b"), l = reader.Positive("L");
        Dimension b3 = reader.Positive("b3"), d1 = reader.Positive("D1");

        // With H and L1, the tab stands out what is left: L3 = H − D − L1 (Nexperia LFPAK56, SOT669;
        // request 20261214-1030), its tolerance the worst case of theirs.
        Dimension l3 = hasL3 || h is null || l1 is null ? reader.Dim("L3") : DimensionMath.Difference(DimensionMath.Difference(h.Value, d), l1.Value);
        if (!hasL3 && h is not null && l1 is not null && !reader.Failed && l3.Nominal <= 0)
        {
            reader.Issues.Error(reader.DimPath("H"), FormattableString.Invariant($"H must exceed D + L1: the tab would stand out {l3.Nominal:0.###} mm."));
        }

        // The tab may stand flush with the body at its least (TO-263-5L: L3 0 to 1.67; request
        // 20261214-1070), but must stand out at its most.
        if (reader.Package.Dims.ContainsKey("L3") && (l3.Min < 0 || l3.Max <= 0))
        {
            reader.Issues.Error(reader.DimPath("L3"), $"L3 can't be negative, and must be greater than zero at its maximum (got {l3}).");
        }
        foreach (string name in new[] { "H", "L1", "b", "L", "D1" })
        {
            reader.WantTolerance(name);
        }

        int leads = reader.Int("leads", -1);
        if (leads is < 2 or > 16)
        {
            reader.Issues.Error(reader.ParamPath("leads"), "leads must be between 2 and 16.");
            return null;
        }

        int cut = reader.Int("cutLead", 0);
        if (cut < 0 || cut > leads)
        {
            reader.Issues.Error(reader.ParamPath("cutLead"), $"cutLead must be a lead place between 1 and {leads}.");
            return null;
        }

        if (reader.Failed)
        {
            return null;
        }

        // Derived from H and L1, the tab's tip is H less the leads' tip, so D's tolerance counts once.
        bool derived = !hasL3 && h is not null && l1 is not null;
        Dimension tabTip = derived ? DimensionMath.Difference(h!.Value, DimensionMath.Sum(d.Scale(0.5), l1!.Value)) : DimensionMath.Sum(d.Scale(0.5), l3);
        // From L1 the tips carry half D's tolerance and L1's; from H, D's would count twice (H â D/2 â L3;
        // LTC DWG 05-08-1461, request 20261211-0620).
        Dimension leadTip = l1 is { } fromBody ? DimensionMath.Sum(d.Scale(0.5), fromBody) : DimensionMath.Difference(h!.Value, tabTip);
        if (leadTip.Nominal <= d.Nominal / 2)
        {
            reader.Issues.Error(reader.DimPath("H"), "H must exceed D + L3: the leads must stand out of the body.");
            return null;
        }

        if (d1.Nominal > tabTip.Nominal * 2)
        {
            reader.Issues.Error(reader.DimPath("D1"), "The tab's exposed underside D1 must fit within the body and tab.");
            return null;
        }

        if (reader.OptionalDim("A2") is { } exit && (exit.Min <= 0 || exit.Max >= a.Nominal))
        {
            reader.Issues.Error(reader.DimPath("A2"), "The leads' exit height A2 must be above the seating plane and below the top of the body (A).");
            return null;
        }

        // The tab plate (E2) may be wider than its exposed underside (b3), up to the body's width
        // (TI KTT; request 20261211-2215); the end chamfer narrows from the plate.
        Dimension plate = reader.OptionalDim("E2") ?? b3;
        if (reader.OptionalDim("E2") is { } wide && (wide.Nominal < b3.Nominal - 1e-9 || wide.Nominal > e.Nominal + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("E2"), "The tab plate E2 must be at least as wide as its exposed underside (b3) and no wider than the body (E).");
            return null;
        }

        if (reader.OptionalDim("b4") is { } end && (end.Min <= 0 || end.Nominal > plate.Nominal + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("b4"), "The tab's end width b4 must be wider than zero and no wider than the tab (E2, else b3).");
            return null;
        }

        // The body chamfers the tab's corners at 15° to the end edge (LTC DD-Pak), back from its end:
        // the chamfers must stay out of the moulding.
        if (reader.OptionalDim("b4") is { } narrowed && (plate.Nominal - narrowed.Nominal) / 2 * Math.Tan(15 * Math.PI / 180) > l3.Nominal + 1e-9)
        {
            reader.Issues.Error(reader.DimPath("b4"), "The tab's chamfers, at 15° from the tab's width down to b4, would run back further than the tab stands out (L3).");
            return null;
        }

        if (reader.OptionalDim("L2") is { } stubLength && (cut == 0 || stubLength.Min <= 0 || stubLength.Nominal >= leadTip.Nominal - (d.Nominal / 2)))
        {
            reader.Issues.Error(reader.DimPath("L2"), cut == 0 ? "L2 is a cut lead's stub: give cutLead." : "The stub (L2) must stand out more than zero and less than the leads.");
            return null;
        }

        string tabPin = reader.String("tabPin") ?? (cut > 0 ? cut : leads + 1).ToString(CultureInfo.InvariantCulture);
        var leadList = LeadLayout.Offsets(PackageSide.Left, leads, pitch.Nominal)
            .Select((o, i) => (Place: i + 1, Offset: o))
            .Where(x => x.Place != cut)
            .Select(x => new Lead(x.Place.ToString(CultureInfo.InvariantCulture), x.Offset)).ToList();

        // Leads: IPC-7351 (2005) Table 3-2, gull-wing. The 2005 standard has no table for the tab;
        // it lies flat on the board under the body, so Table 3-12 (flat lug) is used.
        return new PackageGeometry(Id, d, e, a.Max,
        [
            new LeadRow(PackageSide.Left, LeadType.GullWing, leadTip, l, b, leadList),
            new LeadRow(PackageSide.Right, LeadType.FlatLug, tabTip, d1, b3, [new Lead(tabPin, 0)]) { IsTab = true },
        ]) { Standoff = 0, Notes = derived ? [FormattableString.Invariant($"tab: L3 (its stand-out) = H − D − L1 = {Math.Round(l3.Nominal, 4)}; its tip from the centre {tabTip}.")] : [] };
    }
}
