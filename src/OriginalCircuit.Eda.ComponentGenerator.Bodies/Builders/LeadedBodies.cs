using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Mech.STEP.Components;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;
using LeadLayout = OriginalCircuit.Eda.ComponentGenerator.Packages.LeadLayout;
using PlaceSide = OriginalCircuit.Eda.ComponentGenerator.Packages.PackageSide;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>Bodies for the dual-row, quad and no-lead families, mapped onto the STEP library's templates.</summary>
internal static class LeadedBodies
{
    public static PackageTemplate Soic(PackageDefinition p, string name, Palette palette) => Dual(new Soic(), p, name, 0.20);

    /// <summary>
    /// An SOJ (request 20261221-2330 item 1, STEP 2e25c97): J leads curled in under the body, E the
    /// span over their outer faces, Ej the spacing of the J's inner legs, b1 the shoulder above the
    /// underside.
    /// </summary>
    public static PackageTemplate Soj(PackageDefinition p, string name, Palette palette) =>
        Str(p, "leads") == "formed-under"

            // A TSOC's leads formed in under the body (request 20261222-0230 item 9, STEP e96ef09):
            // the foot T long from the lead's outer face.
            ? Dual(new Soj(), p, name, 0.22) with { Form = LeadForm.FormedUnder, L = D(p, "T"), ExitHeight = Opt(p, "Ae"), BendRadius = Opt(p, "R") }
            : Dual(new Soj { JSpan = Opt(p, "Ej") }, p, name, 0.22);

    public static PackageTemplate Sop(PackageDefinition p, string name, Palette palette) => Dual(new Sop { Kind = Str(p, "kind") ?? "SOP" }, p, name, 0.15);

    /// <summary>
    /// A ceramic dual flatpack (request 20261221-2000 item 2, STEP 489a33c): its leads formed into
    /// gull-wings on the board as E and L give them, or straight out of the sides as shipped, Es the
    /// span over their tips and Ae their centre line's height.
    /// </summary>
    public static PackageTemplate Cfp(PackageDefinition p, string name, Palette palette)
    {
        DualRowPackage t = Dual(new Cfp(), p, name, 0.15);
        return Str(p, "leads") == "straight"
            ? t with { E = D(p, "Es"), ExitHeight = Opt(p, "Ae") }
            : t with { Form = LeadForm.GullWing };
    }

    /// <summary>A metal can (request 20261221-1930 item 1, STEP 8661d81): header, key tab, can and the leads on their circle.</summary>
    public static PackageTemplate ToCan(PackageDefinition p, string name, Palette palette) => new ToCan
    {
        Name = name,
        CanDiameter = D(p, "D"), FlangeDiameter = D(p, "D1"), A = D(p, "A"), A1 = Opt(p, "A1"),
        TabWidth = Opt(p, "k"), TabLength = Opt(p, "k1"), TabAngle = Num(p, "tabAngle") is double tab ? new StepDim(tab) : null,
        Leads = p.Params is not null && p.Params.ContainsKey("leads") ? Int(p, "leads") : 3,
        PinCircle = D(p, "e"), LeadSpacing = Num(p, "leadSpacing") is double s ? new StepDim(s) : null,
        Pin1Angle = Num(p, "pin1Angle") is double a ? new StepDim(a) : null,
        LeadDiameter = D(p, "b"), L = D(p, "L"),
    };

    public static PackageTemplate Sot23(PackageDefinition p, string name, Palette palette) => Dual(new Sot23 { Kind = Str(p, "kind") ?? "SOT-23" }, p, name, 0.15);

    public static PackageTemplate SotFlat(PackageDefinition p, string name, Palette palette) => Dual(new SotFlatLead { Kind = Str(p, "kind") ?? "SOT-FL" }, p, name, 0.12);

    /// <summary>
    /// A flat-lead power package (request 20261212-2230): the STEP library's flat-lead dual-row
    /// template with each lead placed (the template numbers them in list order: placed terminals as
    /// listed, uniform rows by number) and its exposed pad off centre, one piece with the leads it
    /// joins. The template's L is how far a lead runs in under the moulding: the exposed underside
    /// less the stand-out.
    /// </summary>
    public static PackageTemplate FlatLead(PackageDefinition p, string name, Palette palette)
    {
        Packages.PackageGeometry g = Packages.PackageFamilies.Find("flat-lead")!.Describe(p, new Validation.IssueList())!;
        List<(Packages.LeadRow Row, Packages.Lead Lead)> ordered = p.Terminals is { Count: > 0 } placed
            ? [.. g.AllLeads.OrderBy(x => placed.FindIndex(t => (t.Number ?? (placed.IndexOf(t) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) == x.Lead.Designator))]
            : [.. g.AllLeads.OrderBy(x => int.Parse(x.Lead.Designator, System.Globalization.CultureInfo.InvariantCulture))];
        double standOut = (p.Dims["E"].Nominal - p.Dims["E1"].Nominal) / 2;
        double length = g.Rows.Max(r => r.TerminalLength.Nominal);

        // A terminal's own stand-out (terminals[].standOut, TO-277; request 20261217-1800, STEP
        // bcf5db6): its lead's tip sits at E1/2 + standOut and runs its own L, its exposed underside
        // less the stand-out, in under the moulding. Other leads keep the tips at ±E/2.
        var own = new Dictionary<string, double>(StringComparer.Ordinal);
        for (int i = 0; i < (p.Terminals?.Count ?? 0); i++)
        {
            if (p.Terminals![i].StandOut is double s)
            {
                own[p.Terminals[i].Number ?? (i + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)] = s;
            }
        }

        LeadPlacement Place((Packages.LeadRow Row, Packages.Lead Lead) x)
        {
            var at = new LeadPlacement(x.Row.Side == PlaceSide.Left ? PackageSide.Left : PackageSide.Right, x.Lead.Offset, BodyGenerator.ToDim(x.Lead.Width ?? x.Row.TerminalWidth));
            return own.TryGetValue(x.Lead.Designator, out double s)
                ? at with { StandOut = new StepDim(s), L = new StepDim(Math.Max(0.01, Math.Round(x.Row.TerminalLength.Nominal - s, 6))) }
                : at;
        }
        Packages.ExposedPad? pad = g.ExposedPads.FirstOrDefault();

        // Several pads, tabs, or a pad out past the moulding (TO-277A's tie bar and its ears;
        // request 20261214-2110) go to the template as a pad list; one plain pad inside the
        // moulding stays the D2 × E2 pad.
        double halfX = p.Dims["E1"].Nominal / 2, halfY = p.Dims["D"].Nominal / 2;
        bool listed = g.ExposedPads.Count > 1 || g.ExposedPads.Any(x => x.Widening || x.Tabs.Count > 0 || Math.Abs(x.Centre.X) + (x.Width.Nominal / 2) > halfX + 1e-9 || Math.Abs(x.Centre.Y) + (x.Height.Nominal / 2) > halfY + 1e-9);
        var number = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < ordered.Count; i++)
        {
            number[ordered[i].Lead.Designator] = i + 1;
        }

        return new SotFlatLead
        {
            Kind = "FLAT-LEAD",
            Name = name,
            D = D(p, "D"), E1 = D(p, "E1"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1") ?? new StepDim(0),
            Pitch = new StepDim(1),
            LeadWidth = BodyGenerator.ToDim(ordered[0].Lead.Width ?? ordered[0].Row.TerminalWidth),
            LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.25, "typical power lead frame thickness"),
            L = new StepDim(Math.Max(0.01, length - standOut)),
            Leads = [.. ordered.Select(Place)],
            Draft = p.Params is not null && p.Params.TryGetValue("draft", out JsonElement draft) && draft.TryGetDouble(out double degrees) ? new StepDim(degrees) : null,
            E2 = pad is null || listed ? null : BodyGenerator.ToDim(pad.Width),
            D2 = pad is null || listed ? null : BodyGenerator.ToDim(pad.Height),
            PadX = pad is null || listed ? null : new StepDim(pad.Centre.X),
            PadY = pad is null || listed ? null : new StepDim(pad.Centre.Y),
            PadJoins = pad is { Joins.Count: > 0 } && !listed ? [.. pad.Joins.Select(j => number[j])] : null,
            Pads = listed ? FlatLeadPads(g, ordered, number) : null,

            // A laser dot at pin 1 only when asked (body.pin1Dot or pin1MarkDiameter; onsemi DFNW5,
            // CASE 507BD, request 20261214-1130): most flat-lead drawings show none, and a diode's
            // corner dot fell at its anode end (request 20261214-2230). pin1Band marks the cathode.
            Pin1 = p.Body?.Pin1Dot == true || p.Body?.Pin1MarkDiameter is not null ? Pin1Mark.Dot : Pin1Mark.None,
            // A TOLL's source comb (request 20261214-1040), its leads as the template numbers them.
            LeadCombs = p.Body?.LeadCombs is { Count: > 0 } combs
                ? [.. combs.Select((comb, k) => new LeadComb([.. comb.Pins.Select(pin => number.TryGetValue(pin, out int n) ? n : throw new ArgumentException($"lead comb {k + 1}: there is no lead {pin}."))], comb.Length) { SlotLength = comb.SlotLength })]
                : null,
        };
    }

    /// <summary>
    /// The flat-lead template's pad list. Each pad joins the leads it lists and also any lead a
    /// piece of its pin joins that it touches, since pieces of one pin share their leads.
    /// </summary>
    private static List<FlatLeadPad> FlatLeadPads(Packages.PackageGeometry g, List<(Packages.LeadRow Row, Packages.Lead Lead)> ordered, Dictionary<string, int> number)
    {
        var leads = ordered.Select(x =>
        {
            double length = x.Row.TerminalLength.Nominal, width = (x.Lead.Width ?? x.Row.TerminalWidth).Nominal;
            // Each lead from its own tip (its row's, moved by a terminal's standOut) in its length.
            double tip = x.Row.TipDistance.Nominal;
            double inner = x.Row.Side == PlaceSide.Left ? -tip + length : tip - length;
            double outer = x.Row.Side == PlaceSide.Left ? -tip : tip;
            return (x.Lead.Designator, Rect: new Geometry.Rect2(new Geometry.Vec2(Math.Min(inner, outer), x.Lead.Offset - (width / 2)), new Geometry.Vec2(Math.Max(inner, outer), x.Lead.Offset + (width / 2))));
        }).ToList();
        var list = new List<FlatLeadPad>();
        foreach (Packages.ExposedPad pad in g.ExposedPads)
        {
            var pin = g.ExposedPads.Where(x => x.Designator == pad.Designator).SelectMany(x => x.Joins).ToHashSet(StringComparer.Ordinal);
            List<Geometry.Rect2> pieces = [FlatLeadPieceRects(pad)[0], .. pad.Tabs];
            var joins = pad.Joins
                .Concat(leads.Where(l => pin.Contains(l.Designator) && pieces.Any(r => Touches(r, l.Rect))).Select(l => l.Designator))
                .Distinct(StringComparer.Ordinal)
                .Select(j => number[j])
                .ToList();
            list.Add(new FlatLeadPad(pad.Centre.X, pad.Centre.Y, pad.Width.Nominal, pad.Height.Nominal)
            {
                Joins = joins.Count > 0 ? joins : null,
                Tabs = pad.Tabs.Count > 0 ? [.. pad.Tabs.Select(t => new FlatNoLeadTab(t.Centre.X, t.Centre.Y, t.Width, t.Height))] : null,
            });
        }

        return list;
    }

    /// <summary>
    /// The pad numbers of the flat-lead body's pad pieces, in the template's order: pads whose
    /// outlines (with their tabs) touch are one piece, numbered by the first of them.
    /// </summary>
    public static IReadOnlyList<string> FlatLeadPieceDesignators(Packages.PackageGeometry g)
    {
        IReadOnlyList<Packages.ExposedPad> pads = g.ExposedPads;
        int[] root = [.. Enumerable.Range(0, pads.Count)];
        int Find(int i) => root[i] == i ? i : root[i] = Find(root[i]);
        for (int i = 0; i < pads.Count; i++)
        {
            for (int j = i + 1; j < pads.Count; j++)
            {
                if (FlatLeadPieceRects(pads[i]).Any(a => FlatLeadPieceRects(pads[j]).Any(b => Touches(a, b))))
                {
                    (int ri, int rj) = (Find(i), Find(j));
                    root[Math.Max(ri, rj)] = Math.Min(ri, rj);
                }
            }
        }

        return [.. Enumerable.Range(0, pads.Count).Where(i => Find(i) == i).Select(i => pads[i].Designator)];
    }

    private static List<Geometry.Rect2> FlatLeadPieceRects(Packages.ExposedPad pad) =>
        [Geometry.Rect2.Centred(pad.Centre, pad.Width.Nominal, pad.Height.Nominal), .. pad.Tabs];

    /// <summary>Whether two rectangles touch or overlap, within the template's 1e-4.</summary>
    private static bool Touches(Geometry.Rect2 a, Geometry.Rect2 b) =>
        a.Min.X <= b.Max.X + 1e-4 && b.Min.X <= a.Max.X + 1e-4 && a.Min.Y <= b.Max.Y + 1e-4 && b.Min.Y <= a.Max.Y + 1e-4;

    /// <summary>
    /// A DO-218 power diode (request 20261214-2140): the STEP library's DO-218 template, its
    /// moulding, heat-sink plate and J lead as the do-218 family reads them, with a band at the
    /// cathode's end on a polarised part. A2 defaults to 60 % of A when the drawing gives none.
    /// </summary>
    public static PackageTemplate Do218(PackageDefinition p, string name, Palette palette)
    {
        bool polarised = p.Params is not null && p.Params.TryGetValue("polarised", out JsonElement pol) && pol.ValueKind == JsonValueKind.True;
        return new OriginalCircuit.Mech.STEP.Components.Do218
        {
            Name = name,
            E = D(p, "E"), D = D(p, "D"), A = D(p, "A"), A1 = Opt(p, "A1"),
            H = D(p, "H"), E2 = D(p, "E2"), E3 = D(p, "E3"), D2 = D(p, "D2"),
            HeatSinkThickness = Opt(p, "c2"),
            LeadWidth = D(p, "b"), LeadThickness = Opt(p, "c"),
            A2 = Opt(p, "A2") ?? StepDim.Assumed(Math.Round(0.6 * p.Dims["A"].Nominal, 2), "60 % of A: the lead's top where it leaves the body"),
            L = D(p, "L"),
            Band = !polarised ? Do218Band.None : Str(p, "cathode") == "heatsink" ? Do218Band.HeatSink : Do218Band.Lead,
        };
    }

    /// <summary>
    /// A Micro-X ceramic RF package (request 20261219-1400: Qorvo/RFMD NBB-300): the STEP library's
    /// template numbers its leads as the family does, counter-clockwise from the left, b the width of
    /// leads 1 and 3 and b2 of 2 and 4. The leads' reach under the body, the lid split and pin 1's tip
    /// chamfer are the template's defaults: the NBB-300 drawing gives none of them.
    /// </summary>
    public static PackageTemplate MicroX(PackageDefinition p, string name, Palette palette)
    {
        StepDim b = D(p, "b");
        StepDim? b2 = Opt(p, "b2");
        return new OriginalCircuit.Mech.STEP.Components.MicroX
        {
            Name = name,
            BodyShape = Str(p, "bodyShape") == "round" ? MicroXBody.Round : MicroXBody.Octagon,
            BodyAcross = D(p, "E1"), A = D(p, "A"),
            LeadSpan = D(p, "E"), LeadSpanY = Opt(p, "D"),
            LeadWidth = b2 ?? b,
            PinWidths = b2 is null ? null : new Dictionary<int, StepDim> { [1] = b, [3] = b },
            LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.13, "typical Micro-X lead (NBB-300: 0.13)"),
        };
    }

    /// <summary>
    /// A metal-frame MLCC (request 20261214-2240): one chip or two stacked between frames whose
    /// feet fold under the body. F is the foot's width (default W, across the whole frame), c the
    /// frame's thickness and A1 the chips' standoff, each defaulted by the template when absent.
    /// </summary>
    public static PackageTemplate MetalFrameCapacitor(PackageDefinition p, string name, Palette palette) => new OriginalCircuit.Mech.STEP.Components.MetalFrameCapacitor
    {
        Name = name,
        L = D(p, "L"), W = D(p, "W"), T = D(p, "T"), FootLength = D(p, "E"),
        FootWidth = Opt(p, "F"), FrameThickness = Opt(p, "c"), Standoff = Opt(p, "A1"),
        Stack = Math.Max(1, Int(p, "stack")),
    };

    /// <summary>
    /// A sot-143 body. With params.widePin 2 (Infineon SOT343, the mirror image of JEDEC's) the leads
    /// are listed for the template in pin order, the wide one pin 2, e1 below pin 1.
    /// </summary>
    public static PackageTemplate Sot143(PackageDefinition p, string name, Palette palette)
    {
        double e = p.Dims["e"].Nominal, e1 = OriginalCircuit.Eda.ComponentGenerator.Packages.Families.Sot143Family.Pitch1(p);
        return Common(new Sot143
        {
            Pitch1 = Opt(p, "e1") ?? new StepDim(e1),
            LeadWidth1 = D(p, "b1"),
            Pitch = D(p, "e"),
            Leads = OriginalCircuit.Eda.ComponentGenerator.Packages.Families.Sot143Family.WidePin(p) == 2
                ? [new(PackageSide.Left, e / 2), new(PackageSide.Left, Math.Round((e / 2) - e1, 9), D(p, "b1")), new(PackageSide.Right, -e / 2), new(PackageSide.Right, e / 2)]
                : null,
        }, p, name, 0.12);
    }

    public static PackageTemplate Sot223(PackageDefinition p, string name, Palette palette) => Common(new Sot223
    {
        TabWidth = D(p, "b2"),
        PinsPerSide = Int(p, "pinsPerSide"),
        Pitch = D(p, "e"),
    }, p, name, 0.28);

    /// <summary>A leadless ceramic chip carrier (request 20261221-2000 item 1, STEP 46e06db): castellations and underside pads, a gold lid.</summary>
    public static PackageTemplate Lccc(PackageDefinition p, string name, Palette palette) => new Lccc
    {
        Name = name,
        D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1"),
        ND = Int(p, "nd"), NE = Int(p, "ne"), Pitch = D(p, "e"),
        LeadWidth = D(p, "b"), L = D(p, "L"), CastellationDiameter = Opt(p, "d"),
    };

    public static PackageTemplate Qfp(PackageDefinition p, string name, Palette palette) => new QuadFlatPack
    {
        Name = name,
        Kind = Str(p, "kind") ?? "QFP",
        D = D(p, "D"), D1 = D(p, "D1"), E = D(p, "E"), E1 = D(p, "E1"), A = D(p, "A"), A1 = Opt(p, "A1"),
        Pitch = D(p, "e"), LeadWidth = D(p, "b"), LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.15, "typical QFP lead frame"), L = D(p, "L"),
        ND = Int(p, "nd"), NE = Int(p, "ne"), D2 = PadD2(p), E2 = PadE2(p),
    };

    public static PackageTemplate NoLead(PackageDefinition p, string name, Palette palette) => NoLead(p, name, withPads: true);

    /// <summary>
    /// A qfn or dfn body. Terminals placed one by one (package.terminals) and a list of exposed pads
    /// (package.exposedPads, with their offsets, corners and joined leads) map onto the template's
    /// own lists, in top view as the definition gives them; otherwise the uniform rows and D2 × E2.
    /// Without <paramref name="withPads"/> the listed pads are left off (when the template refuses them).
    /// </summary>
    public static FlatNoLead NoLead(PackageDefinition p, string name, bool withPads)
    {
        bool qfn = p.Family == "qfn";
        var t = new FlatNoLead
        {
            Name = name,
            Kind = Str(p, "kind") ?? (qfn ? "QFN" : "DFN"),
            D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1"), A3 = Opt(p, "A3"),
            PullBack = Opt(p, "L1"),
            TerminalRise = Opt(p, "L3"),
            TerminalRiseWidth = Opt(p, "b3"),

            // A lidded body (MACOM AQFN-12; request 20261217-0400): a full D × E base Ab high under a
            // lid Dl × El at its top, drafted out to the base by params.lidDraft.
            BaseHeight = Opt(p, "Ab"),
            LidD = Opt(p, "Dl"),
            LidE = Opt(p, "El"),
            LidDraft = Num(p, "lidDraft") is double draft ? new StepDim(draft) : null,
        };
        IReadOnlyList<int> omit = IntList(p, "omit");
        if (p.Terminals is null && omit.Count > 0)
        {
            // The template has no empty places, so a package with omitted places gives it the
            // filled ones as placed terminals, in pin order (its numbering of placed terminals).
            return Placed(t with { Terminals = OmittedRows(p, qfn, omit) }, p, withPads);
        }

        // An empty list: no edge terminals, every pin an exposed pad (request 20261215-0100).
        t = p.Terminals is { } placed
            ? t with { Terminals = [.. placed.Select(x => Terminal(x, p.Dims["E"].Nominal, p.Dims["D"].Nominal, p.Dims.TryGetValue("L1", out Dimension pb) ? pb.Nominal : 0))] }
            : t with
            {
                Pitch = D(p, "e"), LeadWidth = D(p, "b"), L = D(p, "L"),
                ND = qfn ? Int(p, "nd") : Int(p, "pinsPerSide"), NE = qfn ? Int(p, "ne") : 0,
            };
        return Placed(t, p, withPads);
    }

    private static FlatNoLead Placed(FlatNoLead t, PackageDefinition p, bool withPads)
    {
        IReadOnlyList<ExposedPadDefinition> corners = OriginalCircuit.Eda.ComponentGenerator.Packages.Families.NoLeadFamily.CornerPads(p);
        if (p.ExposedPads is { Count: > 0 } list)
        {
            return withPads ? t with { Pads = [.. list.Concat(corners).Select(x => Pad(x, p))] } : t;
        }

        // A chamfer at a corner other than pin 1's (ST SPT02-236DDB's notch at the A2 end; request
        // 20261214-2120): the template's D2 × E2 pad cuts pin 1's corner, so the pad joins the list
        // with the corner it names.
        // Every corner chamfered (NXP QFN48 98ASA00616D; request 20261219-2345 item 1).
        if (Str(p, "exposedPadChamferCorner") == "all" && withPads && PadChamfer(p) is StepDim all
            && p.Dims.TryGetValue("D2", out Dimension ad2) && p.Dims.TryGetValue("E2", out Dimension ae2))
        {
            var pad = new ExposedPadDefinition
            {
                Width = ae2, Height = ad2,
                Corners = [.. new[] { PadCorner.TopLeft, PadCorner.TopRight, PadCorner.BottomLeft, PadCorner.BottomRight }.Select(c => new CornerDefinition { Corner = c, Shape = CornerShape.Chamfer, Size = all.Nominal })],
            };
            return t with { Pads = [.. new[] { pad }.Concat(corners).Select(x => Pad(x, p))] };
        }

        if (PadChamferCorner(p) is PadCorner corner && corner != PadCorner.TopLeft && withPads
            && p.Dims.TryGetValue("D2", out Dimension cd2) && p.Dims.TryGetValue("E2", out Dimension ce2))
        {
            var pad = new ExposedPadDefinition { Width = ce2, Height = cd2, Chamfer = PadChamfer(p)?.Nominal, ChamferCorner = corner };
            return t with { Pads = [.. new[] { pad }.Concat(corners).Select(x => Pad(x, p))] };
        }

        if (corners.Count == 0 || !withPads)
        {
            return t with { D2 = Opt(p, "D2"), E2 = Opt(p, "E2"), PadChamfer = PadChamfer(p) };
        }

        // Corner pads (TI RGE0024P A1-A4): the template takes a pad list or the one D2 x E2 pad, so
        // the centre pad joins the list, chamfered as params.exposedPadChamfer says.
        var centre = p.Dims.TryGetValue("D2", out Dimension d2) && p.Dims.TryGetValue("E2", out Dimension e2)
            ? new ExposedPadDefinition { Width = e2, Height = d2, Chamfer = PadChamfer(p)?.Nominal }
            : null;
        return t with { Pads = [.. (centre is null ? corners : [centre, .. corners]).Select(x => Pad(x, p))] };
    }

    /// <summary>The corner params.exposedPadChamferCorner names, when given.</summary>
    private static PadCorner? PadChamferCorner(PackageDefinition p) => Str(p, "exposedPadChamferCorner") switch
    {
        "top-left" => PadCorner.TopLeft,
        "top-right" => PadCorner.TopRight,
        "bottom-left" => PadCorner.BottomLeft,
        "bottom-right" => PadCorner.BottomRight,
        _ => null,
    };

    /// <summary>The D2 by E2 pad's pin-1 chamfer (params.exposedPadChamfer), when given.</summary>
    private static StepDim? PadChamfer(PackageDefinition p) =>
        p.Params is not null && p.Params.TryGetValue("exposedPadChamfer", out System.Text.Json.JsonElement c) && c.ValueKind == System.Text.Json.JsonValueKind.Number ? new StepDim(c.GetDouble()) : null;

    /// <summary>
    /// The filled places of uniform rows with omitted places, as placed terminals: each a b × L
    /// rectangle with its outer end on the body edge, at the place's offset along its side, as the
    /// footprint numbers and places them (LeadLayout, down the left, along the bottom, up the right,
    /// back along the top).
    /// </summary>
    private static List<FlatNoLeadTerminal> OmittedRows(PackageDefinition p, bool qfn, IReadOnlyList<int> omit)
    {
        double e = p.Dims["E"].Nominal, d = p.Dims["D"].Nominal, pitch = p.Dims["e"].Nominal, b = p.Dims["b"].Nominal, l = p.Dims["L"].Nominal;
        var places = qfn ? LeadLayout.Quad(Int(p, "nd"), Int(p, "ne"), pitch) : LeadLayout.Dual(Int(p, "pinsPerSide"), pitch);
        var skipped = new HashSet<int>(omit);
        return [.. places.Where((_, i) => !skipped.Contains(i + 1)).Select(x => x.Side switch
        {
            PlaceSide.Left => new FlatNoLeadTerminal(PackageSide.Left, (-e / 2) + (l / 2), x.Offset, l, b),
            PlaceSide.Right => new FlatNoLeadTerminal(PackageSide.Right, (e / 2) - (l / 2), x.Offset, l, b),
            PlaceSide.Top => new FlatNoLeadTerminal(PackageSide.Top, x.Offset, (d / 2) - (l / 2), b, l),
            _ => new FlatNoLeadTerminal(PackageSide.Bottom, x.Offset, (-d / 2) + (l / 2), b, l),
        })];
    }

    /// <summary>A placed terminal as the template takes it: a rectangle in top view, its exit end on the body edge.</summary>
    private static FlatNoLeadTerminal Terminal(TerminalDefinition t, double e, double d, double pullBack = 0)
    {
        // A pulled-back terminal (L1) starts that far in from its edge, where the template wants it.
        double l = t.Length.Nominal, b = t.Width.Nominal;
        e -= 2 * pullBack;
        d -= 2 * pullBack;
        FlatNoLeadTerminal x = t.Side switch
        {
            TerminalSide.Left => new(PackageSide.Left, (-e / 2) + (l / 2), t.Offset, l, b),
            TerminalSide.Right => new(PackageSide.Right, (e / 2) - (l / 2), t.Offset, l, b),
            TerminalSide.Top => new(PackageSide.Top, t.Offset, (d / 2) - (l / 2), b, l),
            _ => new(PackageSide.Bottom, t.Offset, (-d / 2) + (l / 2), b, l),
        };
        return x with { Corners = Corners(t.Corners, null, 0), RoundedEnd = t.RoundedEnd == true };
    }

    /// <summary>A listed exposed pad as the template takes it, its joined leads given as the template's terminal numbers and its tabs (tie-bar tabs) unioned with it.</summary>
    private static FlatNoLeadPad Pad(ExposedPadDefinition x, PackageDefinition p) => new(x.X, x.Y, x.SquareSize().X.Nominal, x.SquareSize().Y.Nominal)
    {
        Rotation = x.IsTurned() ? x.Rotation!.Value : 0,
        Corners = Corners(x.Corners, x.Chamfer is null ? null : x.ChamferCorner ?? PadCorner.TopLeft, x.Chamfer ?? 0),
        Joins = x.Joins is { Count: > 0 } joins ? [.. joins.Select(j => TerminalIndex(p, j))] : null,
        Tabs = x.Tabs is { Count: > 0 } tabs ? [.. tabs.Select(t => new FlatNoLeadTab(t.X, t.Y, t.Width.Nominal, t.Height.Nominal))] : null,
    };

    /// <summary>
    /// The template's number for a lead position: the template numbers placed terminals in list
    /// order, and uniform rows by position as the footprint does.
    /// </summary>
    private static int TerminalIndex(PackageDefinition p, string designator) => p.Terminals is { Count: > 0 } placed
        ? Enumerable.Range(0, placed.Count).First(k => (placed[k].Number ?? (k + 1).ToString(System.Globalization.CultureInfo.InvariantCulture)) == designator) + 1
        : int.Parse(designator, System.Globalization.CultureInfo.InvariantCulture);

    private static List<LandCorner>? Corners(List<CornerDefinition>? corners, PadCorner? chamfered, double chamfer)
    {
        var list = new List<LandCorner>();
        if (chamfered is PadCorner c)
        {
            list.Add(new LandCorner(Corner(c), LandCornerShape.Chamfer, chamfer));
        }

        list.AddRange((corners ?? []).Select(x => new LandCorner(Corner(x.Corner), x.Shape switch
        {
            CornerShape.Round => LandCornerShape.Round,
            CornerShape.Notch => LandCornerShape.Notch,
            _ => LandCornerShape.Chamfer,
        }, x.Size) { SizeY = x.Shape == CornerShape.Chamfer ? x.SizeY : null }));
        return list.Count > 0 ? list : null;
    }

    private static PackageCorner Corner(PadCorner c) => c switch
    {
        PadCorner.TopLeft => PackageCorner.TopLeft,
        PadCorner.TopRight => PackageCorner.TopRight,
        PadCorner.BottomLeft => PackageCorner.BottomLeft,
        _ => PackageCorner.BottomRight,
    };

    /// <summary>The lead frame thickness a do-214 body assumes where the drawing gives none.</summary>
    private const double AssumedJBendLead = 0.2;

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
            // A1 (measured to the lead's underside or the body's lowest point) is left to the template,
            // whether the lead thickness is given or assumed (MCC SL310A: A1 0.051-0.203 on the assumed
            // 0.2 lead; request 20261214-2100).
            A1 = do214 && p.Dims.TryGetValue("A1", out Dimension a1) && a1.Nominal < (p.Dims.TryGetValue("c", out Dimension c) ? c.Nominal : AssumedJBendLead) ? null : Opt(p, "A1"),
            LeadWidth = D(p, "b"), L = D(p, "L"), Form = form,
            LeadThickness = Opt(p, "c") ?? StepDim.Assumed(do214 ? AssumedJBendLead : 0.12, "typical lead frame thickness for the family"),

            // An unpolarised part (bidirectional TVS) has no cathode band.
            BandWidth = Bool(p, "polarised", true) ? null : 0,
        };
    }

    public static PackageTemplate MouldedCapacitor(PackageDefinition p, string name, Palette palette)
    {
        CapacitorDielectric dielectric = Str(p, "dielectric") switch { "polymer" => CapacitorDielectric.Polymer, "niobium" => CapacitorDielectric.Niobium, _ => CapacitorDielectric.Tantalum };

        // Chips stacked in an end frame at each end (Vishay T54 M2, E2…6E; request 20261216-2310).
        if (Packages.Families.MouldedCapacitorFamily.Stacked(p))
        {
            return new StackedCapacitor
            {
                Name = name,
                Dielectric = Str(p, "dielectric") is null ? CapacitorDielectric.Polymer : dielectric,
                L = D(p, "L"), W = D(p, "W"), H = D(p, "H"), F = D(p, "F"), S = D(p, "S"),
                Rows = Int(p, "rows") is > 0 and var rows ? rows : 1,
                Columns = Int(p, "columns") is > 0 and var columns ? columns : 1,
                Chips = Str(p, "chips") == "plain" ? StackedChip.Plain : StackedChip.PlatedCap,
                FrameThickness = Opt(p, "c"),
            };
        }

        string? terminations = Str(p, "terminations");
        return new MouldedCapacitor
        {
            Name = name,
            Dielectric = dielectric,
            CaseCode = Str(p, "caseCode"),
            // Plated caps run the full width: the template takes no other F (F still sizes the lands).
            L = D(p, "L"), W = D(p, "W"), H = D(p, "H"), F = terminations == "plated-cap" ? D(p, "W") : D(p, "F"), S = D(p, "S"),
            Terminations = terminations switch
            {
                "bottom-only" => CapacitorTerminations.BottomOnly,
                "plated-cap" => CapacitorTerminations.PlatedCap,
                "l-shape" => CapacitorTerminations.LShape,
                _ => CapacitorTerminations.Wraparound,
            },
            TerminationThickness = Opt(p, "c"),
            NotchWidth = Opt(p, "B"),
            NotchDepth = Opt(p, "D"),

            // A centre terminal (one exposed pad on the X axis): the template's length is along X.
            CentreTerminalLength = CentrePad(p) is { } centre ? BodyGenerator.ToDim(centre.Width) : null,
            CentreTerminalWidth = CentrePad(p) is { } across ? BodyGenerator.ToDim(across.Height) : null,
            CentreTerminalOffset = CentrePad(p) is { X: not 0 } off ? new StepDim(off.X) : null,
        };
    }

    /// <summary>A moulded capacitor's centre terminal: its one exposed pad, when that lies on the X axis.</summary>
    private static ExposedPadDefinition? CentrePad(PackageDefinition p) => p.ExposedPads is [{ Y: 0 } pad] ? pad : null;

    public static PackageTemplate Sot89(PackageDefinition p, string name, Palette palette) => new Sot89
    {
        Name = name,
        D = D(p, "D"), E1 = D(p, "E1"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"),
        LeadWidth = D(p, "b"), CentreLeadWidth = D(p, "b1"), TabWidth = D(p, "b2"), L = D(p, "L"),
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.4, "typical SOT-89 lead frame"),
        Leads = Int(p, "leads") is > 0 and var n ? n : 3,
        TabSideLeads = Bool(p, "tabSideLeads", false) ? 2 : 0,
        TabProtrusion = Opt(p, "L2") ?? Opt(p, "L3"),
        TabSideLeadLength = Opt(p, "L3"),
        TabStubWidth = Opt(p, "b3"),
        TabCornerRadius = Opt(p, "R"),
    };

    /// <summary>A dip body: empty places keep their numbers in the footprint, so the template numbers by place too.</summary>
    public static PackageTemplate Dip(PackageDefinition p, string name, Palette palette) => new Dip
    {
        Name = name,
        Kind = Str(p, "kind") ?? "PDIP",
        D = D(p, "D"), E1 = D(p, "E1"), A = D(p, "A"), A1 = Opt(p, "A1"), A2 = D(p, "A2"),
        // A wide lead form leaves the body at eF and meets the board at eA, where the holes are.
        Pitch = D(p, "e"), RowSpacing = Opt(p, "eF") ?? D(p, "eA"), SplayedRowSpacing = p.Dims.ContainsKey("eF") ? D(p, "eA") : null,
        LeadWidth = D(p, "b"), ShoulderWidth = D(p, "b1"), EndShoulderWidth = Opt(p, "b3"), LeadThickness = p.Dims.ContainsKey("c") ? D(p, "c") : BodyGenerator.ToDim(Packages.Families.DipFamily.Ms001LeadThickness), L = BodyGenerator.CutTail(D(p, "L")),
        PinsPerSide = Int(p, "pinsPerSide"),
        Omit = IntList(p, "omit") is { Count: > 0 } omit ? omit : null,
        NumberByPlace = true,
    };

    public static PackageTemplate PowerTab(PackageDefinition p, string name, Palette palette) => new PowerTabPackage
    {
        Name = name,
        Kind = Str(p, "kind") ?? "TO-252",
        D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"),
        // Given L1 (the leads' length from the body) for H, the template's H is D + L1 + L3.
        H = Opt(p, "H") ?? new StepDim(p.Dims["D"].Nominal + p.Dims["L1"].Nominal + p.Dims["L3"].Nominal),
        LeadWidth = D(p, "b"), L = D(p, "L"),
        ExitHeight = Opt(p, "A2"),
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(0.5, "typical power package lead frame"),
        // Given H and L1 without L3, the tab stands out H − D − L1 (request 20261214-1030).
        TabWidth = D(p, "b3"), TabProtrusion = Opt(p, "L3") ?? new StepDim(p.Dims["H"].Nominal - p.Dims["D"].Nominal - p.Dims["L1"].Nominal), TabLength = D(p, "D1"),
        TabEndWidth = Opt(p, "b4"),
        TabPlateWidth = Opt(p, "E2"),
        TabThickness = Opt(p, "c2") ?? StepDim.Assumed(0.5, "typical power package tab"),
        Leads = Int(p, "leads"),
        CutLead = Int(p, "cutLead") is > 0 and var cut ? cut : null,
        StubLength = Opt(p, "L2"),
        TabPin = Str(p, "tabPin"),
    };

    /// <summary>
    /// A TO-92 (to-92): e1 is the formed leads' pitch between neighbours, as the template reads it.
    /// The template's L runs from the body's underside, A1 above the board (its default 0, or 3.0 with
    /// formed leads), so the leads are cut to A1 + 3.0 (request 20261214-1200).
    /// </summary>
    public static PackageTemplate To92(PackageDefinition p, string name, Palette palette)
    {
        StepDim? formed = Str(p, "form") == "formed" ? Opt(p, "e1") : null;
        double a1 = p.Dims.TryGetValue("A1", out Dimension given) ? given.Nominal : formed is null ? 0 : 3.0;
        return new To92
        {
            Name = name,
            E = D(p, "E"), D = D(p, "D"), A = D(p, "A"), A1 = Opt(p, "A1"), E1 = Opt(p, "E1"), D1 = Opt(p, "D1"),
            Pitch = D(p, "e"), FormedPitch = formed,
            LeadWidth = D(p, "b"), LeadThickness = D(p, "c"), L = BodyGenerator.CutTail(D(p, "L"), a1),
            Leads = Int(p, "leads") is > 0 and var leads ? leads : 3,
        };
    }
    public static PackageTemplate ChipArray(PackageDefinition p, string name, Palette palette) => new ChipArray
    {
        Name = name,
        Style = Str(p, "style") == "concave" ? ChipArrayStyle.Concave : ChipArrayStyle.Convex,
        D = D(p, "D"), E = D(p, "E"), A = D(p, "A"), Pitch = D(p, "e"), PinsPerSide = Int(p, "pinsPerSide"),
        // b1 (the end terminations' width) and L1 (the top length; L is the underside's), request
        // 20261214-1300. A flat terminal type is the template's convex strip on a straight edge.
        LeadWidth = D(p, "b"), L = D(p, "L"), EndLeadWidth = Opt(p, "b1"), TopLength = Opt(p, "L1"),
    };

    public static PackageTemplate Electrolytic(PackageDefinition p, string name, Palette palette) => new AluminiumElectrolytic
    {
        Name = name,
        D = D(p, "D"), H = D(p, "H"), A = D(p, "A"), C = D(p, "C"), W = D(p, "W"), P = D(p, "P"),
        // No vent unless asked: many series show none (request 20261216-2340).
        Vent = Str(p, "vent") switch { "cross" => VentShape.Cross, "y" => VentShape.Y, "k" => VentShape.K, _ => VentShape.None },
        VentWidth = Opt(p, "Wv"),
        TopMarkInset = p.Params is not null && p.Params.TryGetValue("topMarkInset", out JsonElement inset) && inset.ValueKind == JsonValueKind.Number ? new StepDim(inset.GetDouble()) : null,
        B = Opt(p, "B"),

        // The anti-vibration form: its holder and four dummy terminals, placed as the family lands
        // them (its defaults are the template's), so the body and the lands agree.
        AntiVibration = Packages.Families.AluminiumElectrolyticFamily.AntiVibration(p),
        DummySpan = Packages.Families.AluminiumElectrolyticFamily.Dummies(p) is { } span ? BodyGenerator.ToDim(span.Span) : null,
        DummyWidth = Packages.Families.AluminiumElectrolyticFamily.Dummies(p) is { } width ? BodyGenerator.ToDim(width.Width) : null,
        DummyLength = Packages.Families.AluminiumElectrolyticFamily.Dummies(p) is { } length ? BodyGenerator.ToDim(length.Length) : null,
        DummyGap = Packages.Families.AluminiumElectrolyticFamily.Dummies(p) is { } gap ? BodyGenerator.ToDim(gap.Gap) : null,
        HolderHeight = Packages.Families.AluminiumElectrolyticFamily.AntiVibration(p) ? Opt(p, "Hh") : null,
    };

    public static PackageTemplate WoundInductor(PackageDefinition p, string name, Palette palette) => new WireWoundInductor
    {
        Name = name,
        Style = Str(p, "style") switch { "unshielded" => InductorStyle.Unshielded, "semi-shielded" => InductorStyle.SemiShielded, _ => InductorStyle.Shielded },
        L = D(p, "L"), W = D(p, "W"), H = D(p, "H"), TerminalWidth = D(p, "b"), TerminalLength = D(p, "T"),
        FlangeRadius = Opt(p, "R"), BaseHeight = Opt(p, "H1"), TopFlangeHeight = Opt(p, "H2"), WireNotchWidth = Opt(p, "S"), WireNotchDepth = Opt(p, "S1"),
        CornerNotchWidth = Opt(p, "N"), CornerNotchDepth = Opt(p, "N1"),
        CornerNotchFlanges = Str(p, "notchFlanges") switch { "bottom" => CornerNotchFlanges.Bottom, "top" => CornerNotchFlanges.Top, _ => CornerNotchFlanges.Both },
        TopFlangeLength = Opt(p, "L2"), TopFlangeWidth = Opt(p, "W2"), TopFlangeRadius = Opt(p, "R2"),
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
            SealRingThickness = Opt(p, "Ts"), LidThickness = Opt(p, "Tl"), LidInset = Opt(p, "Sl"), LidCornerRadius = Opt(p, "Rl"),

            // The ring reaches as far out as a lid nearer the edge than the template's own 0.05.
            SealRingInset = p.Dims.TryGetValue("Sl", out Dimension inset) && inset.Nominal < 0.05 ? inset.Nominal : null,
            ChamferedPad = four && Int(p, "chamferedPad") is > 0 and var pad ? pad : null,
            Pin1 = Str(p, "mark") switch { "none" => Pin1Mark.None, "dot" => Pin1Mark.Dot, _ => null },
        };
    }

    /// <summary>Whether the template can model the definition (the quad templates have no omitted places).</summary>
    public static (string Path, string Reason)? Unsupported(PackageDefinition p) => p switch
    {
        { Family: "qfp" or "lga" } when IntList(p, "omit").Count > 0 => ("package.params.omit", "the STEP template cannot leave lead places empty (omit), so the footprints have no 3D body"),
        _ => null,
    };

    /// <summary>
    /// What the template body leaves out that the footprint has, or null. The no-lead template draws
    /// every listed pad; the others (soic, sop, qfp, lga) draw one centred pad, without corner shapes.
    /// </summary>
    public static string? Missing(PackageDefinition p) => p switch
    {
        { Family: "qfn" or "dfn" } => null,
        { Family: "flat-lead", ExposedPads.Count: > 1 } => "the body draws the first exposed pad only: the STEP flat-lead template takes one (the footprints have them all)",
        { Family: "flat-lead" } when p.ExposedPads?.Any(x => x.IsTurned() || x.Tabs is { Count: > 0 } || x.Chamfer is not null || x.Corners is { Count: > 0 }) == true =>
            "the exposed pad is drawn square and plain: the STEP flat-lead template takes no turn, tabs, chamfer or corners (the footprints have them)",
        { Family: "flat-lead" } => null,
        { ExposedPads: { } listed } when listed.Any(x => x.Tabs is { Count: > 0 }) =>
            $"the exposed pads' tabs aren't drawn: the STEP {p.Family} template's pads are rectangles (the footprints have them)",
        { ExposedPads.Count: > 0 } when Centred(p) is null =>
            $"the body has no exposed pads on its underside: the STEP {p.Family} template draws one centred pad (D2 × E2) square to the body, not off-centre, turned, joined or several pads (the footprints have them)",
        { ExposedPads: [{ Chamfer: not null } or { Corners.Count: > 0 }] } =>
            $"the exposed pad's chamfer and corners aren't drawn: the STEP {p.Family} template's pad is a plain rectangle",
        _ => null,
    };

    /// <summary>
    /// The one exposed pad of a package's exposedPads list when the templates can draw it as D2 × E2:
    /// centred and joined to no leads. Null if there is no list, or it has pads they can't draw.
    /// </summary>
    internal static ExposedPadDefinition? Centred(PackageDefinition p) =>
        p.ExposedPads is [ExposedPadDefinition only] && only.X == 0 && only.Y == 0 && only.Joins is null or { Count: 0 } && !Turned(p) ? only : null;

    /// <summary>Whether any listed exposed pad is turned off the body's axes.</summary>
    private static bool Turned(PackageDefinition p) => p.ExposedPads?.Any(x => x.IsTurned()) == true;

    private static StepDim? PadD2(PackageDefinition p) => Opt(p, "D2") ?? (Centred(p) is { } c ? BodyGenerator.ToDim(c.SquareSize().Y) : null);

    private static StepDim? PadE2(PackageDefinition p) => Opt(p, "E2") ?? (Centred(p) is { } c ? BodyGenerator.ToDim(c.SquareSize().X) : null);

    private static DualRowPackage Dual(DualRowPackage t, PackageDefinition p, string name, double c) => Common(t with
    {
        Pitch = D(p, "e"),
        PinsPerSide = Int(p, "pinsPerSide"),
        Omit = IntList(p, "omit") is { Count: > 0 } omit ? omit : null,
        D2 = PadD2(p), E2 = PadE2(p),
        // params.numbering "places": the leads keep their place numbers, as the footprint numbers them
        // (request 20261219-1030).
        NumberByPlace = Str(p, "numbering") == "places" ? true : null,
    }, p, name, c) with
    {
        // Without A1, a soic or sop's A2 gives the standoff A - A2 (request 20261221-2000 item 6).
        A1 = Opt(p, "A1") ?? (p.Dims.TryGetValue("A2", out Dimension a2) ? StepDim.Assumed(Math.Max(0, Math.Round(p.Dims["A"].Max - a2.Max, 4)), "A - A2") : null),
    };

    private static DualRowPackage Common(DualRowPackage t, PackageDefinition p, string name, double c) => t with
    {
        Name = name,
        D = D(p, "D"), E1 = D(p, "E1"), E = D(p, "E"), A = D(p, "A"), A1 = Opt(p, "A1"),
        // J leads (soj) have no L: the template does not use it there.
        LeadWidth = D(p, "b"), L = p.Dims.ContainsKey("L") ? D(p, "L") : t.L,
        LeadThickness = Opt(p, "c") ?? StepDim.Assumed(c, "typical lead frame thickness for the family"),

        // The moulding's side draft (Mini-Circuits CD542's vertical sides: 0; request 20261217-0400).
        Draft = Num(p, "draft") is double draft ? new StepDim(draft) : t.Draft,
        DraftBelow = Num(p, "draftBelow") is double below ? new StepDim(below) : t.DraftBelow,
        ShoulderWidth = Opt(p, "b1") ?? t.ShoulderWidth,
        LeadAngle = Num(p, "leadAngle") is double angle ? new StepDim(angle) : t.LeadAngle,
    };

    private static StepDim D(PackageDefinition p, string key) => BodyGenerator.ToDim(p.Dims[key]);

    private static StepDim? Opt(PackageDefinition p, string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;

    private static int Int(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.TryGetInt32(out int v) ? v : 0;

    private static double? Num(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double v) ? v : null;

    private static string? Str(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static bool Bool(PackageDefinition p, string key, bool fallback) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind is JsonValueKind.True or JsonValueKind.False ? e.GetBoolean() : fallback;

    private static IReadOnlyList<int> IntList(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? e.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32()).ToList()
            : [];
}
