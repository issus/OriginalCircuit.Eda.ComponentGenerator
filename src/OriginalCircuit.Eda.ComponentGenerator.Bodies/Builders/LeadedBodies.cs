using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Mech.STEP.Components;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>Bodies for the dual-row, quad and no-lead families, mapped onto the STEP library's templates.</summary>
internal static class LeadedBodies
{
    public static PackageTemplate Soic(PackageDefinition p, string name, Palette palette) => Dual(new Soic(), p, name, 0.20);

    public static PackageTemplate Sop(PackageDefinition p, string name, Palette palette) => Dual(new Sop { Kind = Str(p, "kind") ?? "SOP" }, p, name, 0.15);

    public static PackageTemplate Sot23(PackageDefinition p, string name, Palette palette) => Dual(new Sot23 { Kind = Str(p, "kind") ?? "SOT-23" }, p, name, 0.15);

    public static PackageTemplate SotFlat(PackageDefinition p, string name, Palette palette) => Dual(new SotFlatLead { Kind = Str(p, "kind") ?? "SOT-FL" }, p, name, 0.12);

    public static PackageTemplate Sot143(PackageDefinition p, string name, Palette palette) => Common(new Sot143
    {
        Pitch1 = D(p, "e1"),
        LeadWidth1 = D(p, "b1"),
        Pitch = D(p, "e"),
    }, p, name, 0.12);

    public static PackageTemplate Sot223(PackageDefinition p, string name, Palette palette) => Common(new Sot223
    {
        TabWidth = D(p, "b2"),
        PinsPerSide = Int(p, "pinsPerSide"),
        Pitch = D(p, "e"),
    }, p, name, 0.28);

    public static PackageTemplate Qfp(PackageDefinition p, string name, Palette palette) => new QuadFlatPack
    {
        Name = name,
        Kind = Str(p, "kind") ?? "QFP",
        D = D(p, "D"), D1 = D(p, "D1"), E = D(p, "E"), E1 = D(p, "E1"), A = D(p, "A"), A1 = Opt(p, "A1"),
        Pitch = D(p, "e"), LeadWidth = D(p, "b"), LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.15, "typical QFP lead frame"), L = D(p, "L"),
        ND = Int(p, "nd"), NE = Int(p, "ne"), D2 = PadD2(p), E2 = PadE2(p),
    };

    public static PackageTemplate NoLead(PackageDefinition p, string name, Palette palette)
    {
        bool qfn = p.Family == "qfn";
        return new FlatNoLead
        {
            Name = name,
            Kind = Str(p, "kind") ?? (qfn ? "QFN" : "DFN"),
            D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1"), A3 = Opt(p, "A3"),
            Pitch = D(p, "e"), LeadWidth = D(p, "b"), L = D(p, "L"),
            ND = qfn ? Int(p, "nd") : Int(p, "pinsPerSide"), NE = qfn ? Int(p, "ne") : 0,
            D2 = PadD2(p), E2 = PadE2(p), PadChamfer = PadChamfer(p),
        };
    }

    public static PackageTemplate Sod(PackageDefinition p, string name, Palette palette)
    {
        bool do214 = p.Family == "do-214";
        LeadForm form = do214 ? LeadForm.JBend : Str(p, "form") == "flat" ? LeadForm.Flat : LeadForm.GullWing;
        return new Sod
        {
            Name = name,
            Kind = Str(p, "kind") ?? (do214 ? "SMA" : "SOD"),
            E1 = D(p, "E1"), D = D(p, "D"), E = D(p, "E"), A = D(p, "A"),

            // J-bend leads fold under the body, which the template seats on them; a drawing's smaller
            // A1 (measured to the lead's underside or the body's lowest point) is left to the template.
            A1 = do214 && p.Dims.TryGetValue("A1", out Dimension a1) && p.Dims.TryGetValue("c", out Dimension c) && a1.Nominal < c.Nominal ? null : Opt(p, "A1"),
            LeadWidth = D(p, "b"), L = D(p, "L"), Form = form,
            LeadThickness = Opt(p, "c") ?? StepDim.Assumed(do214 ? 0.2 : 0.12, "typical lead frame thickness for the family"),
        };
    }

    public static PackageTemplate MouldedCapacitor(PackageDefinition p, string name, Palette palette) => new MouldedCapacitor
    {
        Name = name,
        Dielectric = Str(p, "dielectric") switch { "polymer" => CapacitorDielectric.Polymer, "niobium" => CapacitorDielectric.Niobium, _ => CapacitorDielectric.Tantalum },
        CaseCode = Str(p, "caseCode"),
        L = D(p, "L"), W = D(p, "W"), H = D(p, "H"), F = D(p, "F"), S = D(p, "S"),
    };

    public static PackageTemplate Sot89(PackageDefinition p, string name, Palette palette) => new Sot89
    {
        Name = name,
        D = D(p, "D"), E1 = D(p, "E1"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"),
        LeadWidth = D(p, "b"), CentreLeadWidth = D(p, "b1"), TabWidth = D(p, "b2"), L = D(p, "L"),
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.4, "typical SOT-89 lead frame"),
        Leads = Int(p, "leads") is > 0 and var n ? n : 3,
    };

    public static PackageTemplate PowerTab(PackageDefinition p, string name, Palette palette) => new PowerTabPackage
    {
        Name = name,
        Kind = Str(p, "kind") ?? "TO-252",
        D = D(p, "D"), E = D(p, "E"), H = D(p, "H"), A = D(p, "A"), Pitch = D(p, "e"),
        LeadWidth = D(p, "b"), L = D(p, "L"),
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.5, "typical power package lead frame"),
        TabWidth = D(p, "b3"), TabProtrusion = D(p, "L3"), TabLength = D(p, "D1"),
        TabThickness = Opt(p, "c2") ?? StepDim.Assumed(0.5, "typical power package tab"),
        Leads = Int(p, "leads"),
        CutLead = Int(p, "cutLead") is > 0 and var cut ? cut : null,
        TabPin = Str(p, "tabPin"),
    };

    public static PackageTemplate ChipArray(PackageDefinition p, string name, Palette palette) => new ChipArray
    {
        Name = name,
        Style = Str(p, "style") == "concave" ? ChipArrayStyle.Concave : ChipArrayStyle.Convex,
        D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"), PinsPerSide = Int(p, "pinsPerSide"),
        LeadWidth = D(p, "b"), L = D(p, "L"),
    };

    public static PackageTemplate Electrolytic(PackageDefinition p, string name, Palette palette) => new AluminiumElectrolytic
    {
        Name = name,
        D = D(p, "D"), H = D(p, "H"), A = D(p, "A"), C = D(p, "C"), W = D(p, "W"), P = D(p, "P"),
    };

    public static PackageTemplate WoundInductor(PackageDefinition p, string name, Palette palette) => new WireWoundInductor
    {
        Name = name,
        Style = Str(p, "style") == "unshielded" ? InductorStyle.Unshielded : InductorStyle.Shielded,
        L = D(p, "L"), W = D(p, "W"), H = D(p, "H"), TerminalWidth = D(p, "b"), TerminalLength = D(p, "T"),
    };

    public static PackageTemplate Lga(PackageDefinition p, string name, Palette palette) => new Lga
    {
        Name = name,
        D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"),
        ND = Int(p, "nd"), NE = Int(p, "ne"), LeadWidth = D(p, "b"), L = D(p, "L"), EdgeInset = Opt(p, "L1"),
        D2 = PadD2(p), E2 = PadE2(p),
    };

    /// <summary>A ceramic crystal or oscillator: the template takes the drawing's top view and builds it in IPC zero orientation, as the family describes it.</summary>
    public static PackageTemplate Crystal(PackageDefinition p, string name, Palette palette)
    {
        bool four = p.Family == "crystal-4";
        return new CrystalPackage
        {
            Name = name,
            Pads = four ? 4 : 2,
            L = D(p, "L"), W = D(p, "W"), A = D(p, "A"), A1 = Opt(p, "A1"),
            PadLength = D(p, "Lp"), PadWidth = D(p, "Wp"), PitchX = D(p, "eL"), PitchY = four ? D(p, "eW") : null,
            CornerCastellation = Opt(p, "R"), Pin1Chamfer = Opt(p, "C"),
            Pin1 = Str(p, "mark") switch { "none" => Pin1Mark.None, "dot" => Pin1Mark.Dot, _ => null },
        };
    }

    /// <summary>Whether the template can model the definition (the quad templates have no omitted places).</summary>
    public static (string Path, string Reason)? Unsupported(PackageDefinition p) => p switch
    {
        { Family: "dfn", Terminals.Count: > 0 } => ("package.terminals", "the STEP template places terminals at one size and pitch, not one by one, so the footprints have no 3D body (give body.model for one)"),
        { Family: "qfp" or "qfn" or "dfn" or "lga" } when IntList(p, "omit").Count > 0 => ("package.params.omit", "the STEP template cannot leave lead places empty (omit), so the footprints have no 3D body"),
        _ => null,
    };

    /// <summary>
    /// What the template body leaves out that the footprint has, or null: the STEP library's soic and
    /// sop templates have no exposed pad yet, so the body of a PowerPAD part shows a plain underside.
    /// </summary>
    public static string? Missing(PackageDefinition p) => p switch
    {
        { Family: "soic" or "sop" } when p.Dims.ContainsKey("D2") || p.ExposedPads is { Count: > 0 } =>
            "the body has no exposed pad on its underside: the STEP library's soic and sop templates don't model one yet (the footprints have it)",
        { ExposedPads.Count: > 0 } when Centred(p) is null =>
            "the body has no exposed pads on its underside: the STEP template draws one centred pad (D2 × E2), not off-centre, joined or several pads (the footprints have them)",
        _ => null,
    };

    /// <summary>
    /// The one exposed pad of a package's exposedPads list when the templates can draw it as D2 × E2:
    /// centred and joined to no leads. Null if there is no list, or it has pads they can't draw.
    /// </summary>
    internal static ExposedPadDefinition? Centred(PackageDefinition p) =>
        p.ExposedPads is [ExposedPadDefinition only] && only.X == 0 && only.Y == 0 && only.Joins is null or { Count: 0 } ? only : null;

    private static StepDim? PadD2(PackageDefinition p) => Opt(p, "D2") ?? (Centred(p) is { } c ? BodyGenerator.ToDim(c.Height) : null);

    private static StepDim? PadE2(PackageDefinition p) => Opt(p, "E2") ?? (Centred(p) is { } c ? BodyGenerator.ToDim(c.Width) : null);

    /// <summary>The template's pad chamfer: it chamfers pin 1's corner only.</summary>
    private static StepDim? PadChamfer(PackageDefinition p) =>
        Centred(p) is { Chamfer: double c, ChamferCorner: null or PadCorner.TopLeft } ? new StepDim(c) : null;

    private static DualRowPackage Dual(DualRowPackage t, PackageDefinition p, string name, double c) => Common(t with
    {
        Pitch = D(p, "e"),
        PinsPerSide = Int(p, "pinsPerSide"),
        Omit = IntList(p, "omit") is { Count: > 0 } omit ? omit : null,
    }, p, name, c);

    private static DualRowPackage Common(DualRowPackage t, PackageDefinition p, string name, double c) => t with
    {
        Name = name,
        D = D(p, "D"), E1 = D(p, "E1"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1"),
        LeadWidth = D(p, "b"), L = D(p, "L"),
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(c, "typical lead frame thickness for the family"),
    };

    private static StepDim D(PackageDefinition p, string key) => BodyGenerator.ToDim(p.Dims[key]);

    private static StepDim? Opt(PackageDefinition p, string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;

    private static int Int(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.TryGetInt32(out int v) ? v : 0;

    private static string? Str(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static IReadOnlyList<int> IntList(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? e.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32()).ToList()
            : [];
}
