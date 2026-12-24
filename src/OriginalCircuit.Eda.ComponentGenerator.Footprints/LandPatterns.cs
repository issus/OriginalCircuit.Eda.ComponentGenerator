using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>The copper of a land pattern: its pads and any openings drawn apart from them.</summary>
/// <param name="Pads">The pads.</param>
/// <param name="Openings">Paste and solder mask openings drawn separately from the pads (exposed pad windowpanes, the openings of solder-mask-defined pads).</param>
public sealed record LandPattern(IReadOnlyList<Pad> Pads, IReadOnlyList<FootprintGraphic> Openings);

/// <summary>Fused leads in a land pattern.</summary>
public static class SharedLands
{
    /// <summary>
    /// The land pattern with each fused lead's land written once more for each of its further
    /// numbers (one piece of copper, the paste opening with the first), unless the pattern already
    /// has a pad of that number (request 20261214-1120); and the package's non-plated peg holes
    /// (request 20261217-1400), in every land pattern.
    /// </summary>
    public static LandPattern Apply(PackageGeometry package, LandPattern lands)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(lands);
        return WithHoles(package, WithSharedNumbers(package, lands));
    }

    /// <summary>
    /// The non-plated holes as pads with no number: no copper beyond the hole (the pad is the
    /// hole's size), unplated, round or a round-ended slot, with no paste.
    /// </summary>
    private static LandPattern WithHoles(PackageGeometry package, LandPattern lands)
    {
        if (package.Holes.Count == 0)
        {
            return lands;
        }

        IEnumerable<Pad> holes = package.Holes.Select(h => new Pad("", h.Centre, h.SlotLength ?? h.Diameter, h.Diameter, h.SlotLength is null ? PadShape.Circle : PadShape.Obround)
        {
            Drill = new PadDrill(h.Diameter, Plated: false, h.SlotLength),
            Rotation = h.Rotation,
            Role = PadRole.Mechanical,
            PasteEnabled = false,
        });
        return lands with { Pads = [.. lands.Pads, .. holes] };
    }

    private static LandPattern WithSharedNumbers(PackageGeometry package, LandPattern lands)
    {
        if (package.SharedNumbers.Count == 0)
        {
            return lands;
        }

        var have = lands.Pads.Select(p => p.Designator).ToHashSet(StringComparer.Ordinal);
        var pads = new List<Pad>();
        foreach (Pad pad in lands.Pads)
        {
            pads.Add(pad);
            if (package.SharedNumbers.GetValueOrDefault(pad.Designator) is { } more)
            {
                foreach (string n in more.Where(have.Add))
                {
                    pads.Add(pad with { Designator = n, PasteEnabled = false });
                }
            }
        }

        return lands with { Pads = pads };
    }
}

/// <summary>Builds pads in the package's IPC zero orientation.</summary>
public static class LandPatterns
{
    /// <summary>The least share of its terminal's nominal length a heel-trimmed land must still cover before it is warned about.</summary>
    private const double MinTrimmedCoverage = 0.5;

    /// <summary>Lands compared by identity: one entry per row of a pattern.</summary>
    private static readonly IEqualityComparer<RowLand> SameLand = ReferenceEqualityComparer.Instance;

    /// <summary>A pad in the profile's shape.</summary>
    public static Pad StyledPad(string designator, Vec2 centre, double width, double height, FootprintStyle style, PadShape? shape = null, double? cornerRatio = null)
    {
        ArgumentNullException.ThrowIfNull(style);
        PadShape s = shape ?? style.PadShape;
        double ratio = cornerRatio ?? style.PadCornerRatio;
        double shorter = Math.Min(width, height);
        if (s == PadShape.RoundedRectangle && cornerRatio is null && shorter > 0)
        {
            ratio = Math.Min(ratio, style.PadMaxCornerRadius / shorter);
        }

        return new Pad(designator, new Vec2(Snap.Clean(centre.X), Snap.Clean(centre.Y)), Snap.Clean(width), Snap.Clean(height), s)
        {
            CornerRatio = Math.Round(Math.Clamp(ratio, 0, 0.5), 4),
        };
    }

    /// <summary>
    /// How far any board hole reaches toward a row of lands, from the body centre along the row's
    /// outward direction, within the band across the row its lands cover; null if none reaches into
    /// that band. The holes are convex, so the furthest point is a corner inside the band or where an
    /// edge crosses one of its sides.
    /// </summary>
    private static double? HoleReach(PackageGeometry package, RowLand land)
    {
        Vec2 outward = land.Row.Side.Outward(), along = land.Row.Side.Along();
        double lo = land.Row.Leads.Min(l => land.Placed(l).Offset - (land.Widths[l.Designator] / 2));
        double hi = land.Row.Leads.Max(l => land.Placed(l).Offset + (land.Widths[l.Designator] / 2));
        double? reach = null;
        foreach (IReadOnlyList<Vec2> hole in package.BoardHoles)
        {
            for (int i = 0; i < hole.Count; i++)
            {
                Vec2 a = hole[i], b = hole[(i + 1) % hole.Count];
                double sa = Vec2.Dot(a, along), sb = Vec2.Dot(b, along);
                if (sa >= lo - 1e-9 && sa <= hi + 1e-9)
                {
                    reach = Math.Max(reach ?? double.MinValue, Vec2.Dot(a, outward));
                }

                foreach (double edge in new[] { lo, hi })
                {
                    if ((sa - edge) * (sb - edge) < 0)
                    {
                        Vec2 cross = a + ((b - a) * ((edge - sa) / (sb - sa)));
                        reach = Math.Max(reach ?? double.MinValue, Vec2.Dot(cross, outward));
                    }
                }
            }
        }

        return reach;
    }

    /// <summary>
    /// Where the lead lands would cut an exposed pad's land to less than half the pad, the lands
    /// facing it give up their heels first (request 20261217-0400: Skyworks MCM-6 and MLPD-6, whose
    /// IPC heel goals left the pad 0.3 mm or a 0.15 mm strip 0.05 mm): each is cut back to keep the
    /// profile's spacing from the whole pad, but never past its terminal's inner end, so it still
    /// covers the terminal. The pad's land then shrinks only for what is left.
    /// </summary>
    private static void CutHeelsForExposedPads(PackageGeometry package, IpcLandPattern pattern, List<Pad> pads, FootprintStyle style, IssueList? issues)
    {
        var rows = new Dictionary<string, RowLand>(StringComparer.Ordinal);
        foreach (RowLand land in pattern.Rows.Where(r => !r.Row.IsTab))
        {
            foreach (Lead lead in land.Row.Leads)
            {
                rows.TryAdd(lead.Designator, land);
            }
        }

        double spacing = style.MinExposedPadSpacing;
        var cut = new SortedSet<string>(StringComparer.Ordinal);
        foreach (ExposedPad ep in package.ExposedPads.Where(e => !e.Turned && !e.Widening && Math.Abs(e.Rotation) < 1e-9))
        {
            var joins = package.ExposedPads.Where(x => x.Designator == ep.Designator).SelectMany(x => x.Joins).ToHashSet(StringComparer.Ordinal);
            Pad trial = ExposedPadLand(ep, [.. pads.Where(p => !joins.Contains(p.Designator))], style).Pad;
            if (trial.Width >= (ep.Width.Nominal / 2) - 1e-9 && trial.Height >= (ep.Height.Nominal / 2) - 1e-9)
            {
                continue;
            }

            Rect2 whole = Rect2.Centred(ep.Centre, ep.Width.Nominal, ep.Height.Nominal);
            for (int i = 0; i < pads.Count; i++)
            {
                Pad p = pads[i];
                if (joins.Contains(p.Designator) || p.Drill is not null || !rows.TryGetValue(p.Designator, out RowLand? land))
                {
                    continue;
                }

                // Only a land facing the pad across its row: their extents along the row overlap.
                Vec2 outward = land.Row.Side.Outward(), along = land.Row.Side.Along(), origin = land.Row.Origin;
                (double Lo, double Hi) Span(Rect2 r, Vec2 axis)
                {
                    double a = Vec2.Dot(r.Min - origin, axis), b = Vec2.Dot(r.Max - origin, axis);
                    return (Math.Min(a, b), Math.Max(a, b));
                }

                (double padLo, double padHi) = Span(whole, along);
                (double landLo, double landHi) = Span(p.Bounds, along);
                if (landHi <= padLo + 1e-9 || landLo >= padHi - 1e-9)
                {
                    continue;
                }

                (double inner, double outer) = Span(p.Bounds, outward);
                double needed = Span(whole, outward).Hi + spacing;
                double keep = Math.Min(needed, land.Row.TipDistance.Nominal - land.Row.TerminalLength.Nominal);
                if (keep <= inner + 1e-9 || keep >= outer - 1e-9)
                {
                    continue;
                }

                double length = Snap.Clean(outer - keep);
                Vec2 centre = p.Centre + (outward * ((keep - inner) / 2));
                centre = new Vec2(Snap.Clean(centre.X), Snap.Clean(centre.Y));
                pads[i] = land.Row.Side is PackageSide.Left or PackageSide.Right
                    ? p with { Centre = centre, Width = length }
                    : p with { Centre = centre, Height = length };
                cut.Add(p.Designator);
            }
        }

        if (cut.Count > 0)
        {
            issues?.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: the lands of leads {string.Join(", ", cut)} are cut back at the heel, no further than their terminals, to make room for the exposed pad's land."));
        }
    }

    /// <summary>
    /// An exposed pad's land that keeping the profile's spacing from the lead lands would leave
    /// nothing (Nexperia SOT1255-2, whose triangular pads come 0.075 mm from the corner
    /// terminals; request 20261222-0000): where its full-size land would still touch no other
    /// land, it is kept at its nominal size, with the drawing's own gap and a warning, rather than
    /// failing. A land that would overlap another is left to fail as before.
    /// </summary>
    private static (Pad Pad, bool Kept) KeptAtNominal(ExposedPad ep, Pad pad, ref IReadOnlyList<FootprintGraphic> apertures, IReadOnlyList<Pad> others, FootprintStyle style, string variant, IssueList? issues)
    {
        if ((pad.Width > 1e-6 && pad.Height > 1e-6) || ep.Widening || ep.Turned || ep.Tabs.Count > 0)
        {
            return (pad, false);
        }

        (Pad whole, IReadOnlyList<FootprintGraphic> paste) = ExposedPadLand(ep, [], style);
        Pad shaped = ShapedLand(whole, ep.LandCorners);
        IReadOnlyList<Vec2> outline = shaped.PlacedOutline ?? shaped.Bounds.Corners;
        var gaps = others.Select(o => (Pad: o, Gap: Polygon2.Distance(outline, o.PlacedOutline ?? o.Bounds.Corners))).ToList();
        if (!(whole.Width > 1e-6 && whole.Height > 1e-6) || gaps.Any(g => g.Gap <= 1e-6 || Polygon2.Overlaps(outline, g.Pad.PlacedOutline ?? g.Pad.Bounds.Corners)))
        {
            return (pad, false);
        }

        (Pad nearest, double gap) = gaps.MinBy(g => g.Gap);
        issues?.Warning("package", FormattableString.Invariant($"{variant}: exposed pad {ep.Designator}'s land is kept at its nominal {whole.Width} x {whole.Height}: keeping {style.MinExposedPadSpacing} mm from the lead lands would leave it nothing, the drawing's terminals being closer than that. It comes {Snap.Clean(Math.Round(gap, 3))} mm from pad {nearest.Designator}'s land: check the board house can make that, or give the manufacturer's land pattern."));
        apertures = paste;
        return (whole, true);
    }

    /// <summary>The pads of an IPC density level's land pattern, including exposed pads.</summary>
    public static LandPattern FromIpc(PackageGeometry package, IpcLandPattern pattern, FootprintStyle style, IssueList? issues = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(style);
        if (pattern.Grid is GridLand gridLand && package.Grid is BallGrid grid)
        {
            // An area array: the same round land under every ball.
            return new LandPattern([.. package.Points.Select(b => StyledPad(b.Designator, b.Centre, gridLand.Diameter, gridLand.Diameter, style, PadShape.Circle))], []);
        }

        var pads = new List<Pad>();
        var trims = new List<string>();
        var holeTrims = new List<string>();
        Dictionary<(int Row, string Lead), double> corner = CornerInners(pattern, style);
        for (int row = 0; row < pattern.Rows.Count; row++)
        {
            RowLand land = pattern.Rows[row];
            bool alongY = land.Row.Side is PackageSide.Left or PackageSide.Right;
            string side = land.Row.Side.ToString().ToLowerInvariant();
            double tip = land.Row.TipDistance.Nominal, terminal = land.Row.TerminalLength.Nominal;
            double Covered(double inner) => Math.Min(land.Outer, tip) - Math.Max(inner, tip - terminal);

            // Each lead's inner extent: a tab's from its own rule, a lead's from the corner trim.
            var inners = land.Row.Leads.ToDictionary(
                l => l.Designator,
                l => land.Row.IsTab ? TabInner(land, pattern, style) : corner[(row, l.Designator)],
                StringComparer.Ordinal);
            var trimmed = inners.Where(i => i.Value > land.Inner + 1e-9).ToList();
            if (trimmed.Count > 0)
            {
                double most = trimmed.Max(i => i.Value);
                string which = trimmed.Count == inners.Count ? "" : FormattableString.Invariant($", {trimmed.Count} of {inners.Count} lands");
                trims.Add(FormattableString.Invariant($"{side} {Snap.Clean(most - land.Inner)} mm{which}"));

                // A land trimmed until it barely covers its terminal will not hold the joint.
                double covered = Covered(most);
                if (!land.Row.IsTab && terminal > 0 && covered < (terminal * MinTrimmedCoverage) - 1e-9)
                {
                    string lands = trimmed.Count == inners.Count ? $"the {side} lands" : $"{side} lands {string.Join(", ", trimmed.Select(i => i.Key))}";
                    issues?.Warning("package", FormattableString.Invariant($"{pattern.Variant.Id()}: {lands}, trimmed at the heel to clear the lands of neighbouring rows, cover only {Snap.Clean(Math.Max(covered, 0))} mm of the {Snap.Clean(terminal)} mm terminals: check the land pattern, or give the manufacturer's."));
                }
            }

            if (HoleReach(package, land) is double reach && reach > inners.Values.Min() + 1e-9)
            {
                // A hole through the board under the part (a reverse-mount LED's lens hole): the
                // copper stops at its edge, as the makers' patterns draw it.
                double edge = Snap.Up(reach, 0.01);
                holeTrims.Add(FormattableString.Invariant($"{side} {Snap.Clean(edge - inners.Values.Min())} mm"));
                foreach (string designator in inners.Keys.ToList())
                {
                    inners[designator] = Math.Max(inners[designator], edge);
                }

                if (edge >= land.Outer - 0.05)
                {
                    issues?.Error("package.boardHole", FormattableString.Invariant($"{pattern.Variant.Id()}: the board hole reaches under the whole of the {side} lands."));
                }

                // The hole may leave too little land under the terminal to hold the joint.
                double covered = Covered(edge);
                if (terminal > 0 && covered < (terminal * MinTrimmedCoverage) - 1e-9)
                {
                    issues?.Warning("package.boardHole", FormattableString.Invariant($"{pattern.Variant.Id()}: the {side} lands, trimmed at the heel to stop at the board hole, cover only {Snap.Clean(Math.Max(covered, 0))} mm of the {Snap.Clean(terminal)} mm terminals: check the hole and the land pattern."));
                }
            }

            foreach (Lead lead in land.Row.Leads)
            {
                double inner = inners[lead.Designator];
                double length = Snap.Clean(land.Outer - inner), width = land.Widths[lead.Designator];
                Vec2 centre = land.Row.TipCentre(land.Placed(lead), (land.Outer + inner) / 2);
                pads.Add(alongY
                    ? StyledPad(lead.Designator, centre, length, width, style)
                    : StyledPad(lead.Designator, centre, width, length, style));
            }
        }

        if (trims.Count > 0)
        {
            issues?.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: lands trimmed at the heel to keep {style.MinPadSpacing} mm from the lands of neighbouring rows ({string.Join(", ", trims)})."));
        }

        if (holeTrims.Count > 0)
        {
            issues?.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: lands trimmed at the heel to stop at the board hole ({string.Join(", ", holeTrims)})."));
        }

        CutHeelsForExposedPads(package, pattern, pads, style, issues);

        // Lands shaped by their terminals' corners (corners[].land; request 20261222-0000): the
        // exposed pads keep clear of them by their shapes, and they are drawn so at the end.
        var leadCorners = new Dictionary<string, IReadOnlyList<CornerDefinition>>(StringComparer.Ordinal);
        foreach (Lead lead in pattern.Rows.SelectMany(r => r.Row.Leads).Where(l => l.LandCorners.Count > 0))
        {
            leadCorners.TryAdd(lead.Designator, lead.LandCorners);
        }

        Pad Shaped(Pad p) => p.Role != PadRole.ExposedPad && leadCorners.TryGetValue(p.Designator, out IReadOnlyList<CornerDefinition>? c) ? ShapedLand(p, c) : p;

        // Terminal tabs (a hot-rod QFN's bars and fingers; request 20261221-1930) run out past the
        // body edge by the toe the lead lands take beyond it.
        Rect2 bodyRect = package.BodyRect;
        double toe = pads.Select(p => Math.Max(Math.Max(p.Bounds.Max.X - bodyRect.Max.X, bodyRect.Min.X - p.Bounds.Min.X), Math.Max(p.Bounds.Max.Y - bodyRect.Max.Y, bodyRect.Min.Y - p.Bounds.Min.Y))).DefaultIfEmpty(0).Max();

        var paste = new List<FootprintGraphic>();
        var exposed = new List<Pad>();
        var pasteOwner = new List<string>();
        string? owner = null;
        foreach (ExposedPad ep in package.ExposedPads)
        {
            while (pasteOwner.Count < paste.Count)
            {
                pasteOwner.Add(owner!);
            }

            owner = ep.Designator;
            if (ep.Turned)
            {
                // A turned pad's tabs (Toshiba DFN5B's stem; request 20261212-0030) keep clear of the
                // lead lands as they are cut back beside the pad.
                Pad turned = TurnedPadLand(ep, pads, style, pattern.Variant.Id(), issues);
                exposed.AddRange(WithTabs(ep, turned, [.. pads, .. exposed], paste, style, pattern.Variant.Id(), issues, bodyRect, toe));
                continue;
            }

            // An exposed pad keeps clear of the lead lands and of the exposed pads before it, but
            // not of the leads it is one piece with, nor of an earlier piece of the same pin (pads that
            // share a number; request 20261214-2110).
            var joined = ep.Joins.ToHashSet(StringComparer.Ordinal);
            bool piece = ep.Designator != PackageGeometry.MechanicalDesignator;
            var pinJoins = piece ? package.ExposedPads.Where(x => x.Designator == ep.Designator).SelectMany(x => x.Joins).ToHashSet(StringComparer.Ordinal) : joined;
            List<Pad> others = [.. pads.Where(p => !pinJoins.Contains(p.Designator)).Select(Shaped), .. exposed.Where(p => !piece || p.Designator != ep.Designator)];
            (Pad pad, IReadOnlyList<FootprintGraphic> apertures) = ExposedPadLand(ep, others, style, byShape: leadCorners.Count > 0);
            (pad, bool kept) = KeptAtNominal(ep, pad, ref apertures, others, style, pattern.Variant.Id(), issues);
            pad = ShapedLand(pad, ep.LandCorners);
            string what = ep.Widening ? $"lead {ep.Designator}'s wider part" : $"exposed pad {ep.Designator}";
            if (ep.Widening && pads.FirstOrDefault(p => p.Designator == ep.Designator) is Pad own)
            {
                // A lead's wider part under the moulding (request 20261216-0100) is part of its land:
                // the lead's role and paste, joined into one pad with it.
                pad = pad with { Role = own.Role, PasteEnabled = own.PasteEnabled, PasteExpansion = own.PasteExpansion };
                apertures = [];
            }
            bool room = pad.Width > 1e-6 && pad.Height > 1e-6;
            if (issues is not null && room && !kept && (Math.Abs(pad.Width - ep.Width.Nominal) > 1e-6 || Math.Abs(pad.Height - ep.Height.Nominal) > 1e-6))
            {
                issues.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: {what} land reduced from {ep.Width.Nominal} x {ep.Height.Nominal} to {pad.Width} x {pad.Height} to keep {style.MinExposedPadSpacing} mm from the other lands."));
                if (pad.Width < ep.Width.Nominal / 2 || pad.Height < ep.Height.Nominal / 2)
                {
                    issues.Warning("package", FormattableString.Invariant($"{pattern.Variant.Id()}: {what}'s land is less than half the pad ({pad.Width} x {pad.Height} of {ep.Width.Nominal} x {ep.Height.Nominal}): check the land pattern, or give the manufacturer's."));
                }
            }

            var met = new List<string>();
            for (int i = 0; i < pads.Count; i++)
            {
                if (!joined.Contains(pads[i].Designator))
                {
                    continue;
                }

                // The lead runs in to the nearest piece of the pad: its main land or one of its
                // tabs (Vishay PowerPAK MLP's GL arm, a tab its lead 25 meets; request 20261214-1000).
                Pad lead = pads[i];
                List<Pad> runs = [.. new[] { pad }.Concat(ep.Tabs.Select(t => pad with { Centre = t.Centre, Width = t.Width, Height = t.Height, Rotation = 0 }))
                    .Select(target => JoinedLand(lead, target))
                    .OfType<Pad>()];

                // A run that would come nearer another land than the lead did, or than the profile's
                // spacing, is no join (AOS QFN3x3-18L-EP2: lead 6 run in over the heels of 4 and 5;
                // request 20261214-2210).
                Pad? nearest = runs
                    .Where(r => Enumerable.Range(0, pads.Count).All(k => k == i || pinJoins.Contains(pads[k].Designator) || pads[k].Designator == ep.Designator
                        || Gap(r.Bounds, pads[k].Bounds) >= Math.Min(Gap(lead.Bounds, pads[k].Bounds), style.MinPadSpacing) - 1e-9))
                    .MinBy(r => (r.Width * r.Height) - (lead.Width * lead.Height));
                if (nearest is Pad run)
                {
                    pads[i] = run;
                    met.Add(run.Designator);
                }
                else if (runs.Count > 0)
                {
                    issues?.Warning("package", FormattableString.Invariant($"{pattern.Variant.Id()}: lead {pads[i].Designator}'s land can't run in to exposed pad {ep.Designator}'s land without coming nearer than {style.MinPadSpacing} mm to another land, so it is not joined to it: the copper is joined on the board, or give the manufacturer's land pattern."));
                }
                else
                {
                    issues?.Warning("package", FormattableString.Invariant($"{pattern.Variant.Id()}: lead {pads[i].Designator}'s land does not face exposed pad {ep.Designator}'s land, so it is not joined to it: check the pad's position and joins."));
                }
            }

            string joinedNote = FormattableString.Invariant($"{pattern.Variant.Id()}: the lands of leads {string.Join(", ", met)} run in to join exposed pad {ep.Designator}.");
            if (met.Count > 0 && !ep.Widening && issues?.All.Any(i => i.Message == joinedNote) != true)
            {
                issues?.Info("package", joinedNote);
            }

            if (ep.Designator == PackageGeometry.MechanicalDesignator)
            {
                // A mechanical pad (a QFN's corner pads): soldered, connected to nothing.
                pad = pad with { Role = PadRole.Mechanical };
            }

            paste.AddRange(apertures);
            exposed.AddRange(WithTabs(ep, pad, others, paste, style, pattern.Variant.Id(), issues, bodyRect, toe));
        }

        while (pasteOwner.Count < paste.Count)
        {
            pasteOwner.Add(owner!);
        }

        // Pieces of one pin (TO-277A's heat sink and tie bar; request 20261214-2150) each lay out
        // their own paste grid, so where they meet a later piece's openings would fall on an earlier
        // piece's: those are dropped, leaving one opening wherever the pieces overlap.
        int dropped = DropOverlappingPaste(paste, pasteOwner);
        if (dropped > 0)
        {
            issues?.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: {dropped} paste opening(s) dropped where pieces of one exposed pad overlap another piece's openings."));
        }

        for (int i = 0; i < pads.Count; i++)
        {
            pads[i] = Shaped(pads[i]);
        }

        pads.AddRange(exposed);
        return new LandPattern(pads, paste);
    }

    /// <summary>
    /// Drops each paste opening that overlaps an earlier opening of the same exposed pad number
    /// (another piece of the pin), returning how many went. Mechanical pads, which repeat a number
    /// without being one piece, are left alone.
    /// </summary>
    private static int DropOverlappingPaste(List<FootprintGraphic> paste, List<string> owners)
    {
        var kept = new List<(string Owner, Rect2 Box)>();
        int dropped = 0;
        for (int i = 0, k = 0; k < owners.Count; k++)
        {
            FootprintGraphic g = paste[i];
            if (g is not FootprintPolygon { Points.Count: > 2 } polygon || owners[k] == PackageGeometry.MechanicalDesignator)
            {
                i++;
                continue;
            }

            Rect2 box = Rect2.Bounding(polygon.Points);
            if (kept.Any(x => x.Owner == owners[k] && Math.Min(x.Box.Max.X, box.Max.X) - Math.Max(x.Box.Min.X, box.Min.X) > 1e-6 && Math.Min(x.Box.Max.Y, box.Max.Y) - Math.Max(x.Box.Min.Y, box.Min.Y) > 1e-6))
            {
                paste.RemoveAt(i);
                dropped++;
                continue;
            }

            kept.Add((owners[k], box));
            i++;
        }

        return dropped;
    }

    /// <summary>
    /// An exposed pad's land with its tabs' lands (tie-bar tabs out to the body edge, request
    /// 20261211-0250; a turned pad's stem, request 20261212-0030). The tabs are one piece of copper
    /// with the pad, so they carry its designator and keep clear of the lead lands and the other
    /// exposed pads (<paramref name="others"/>), but not of their own pad.
    /// </summary>
    private static List<Pad> WithTabs(ExposedPad ep, Pad pad, List<Pad> others, List<FootprintGraphic> paste, FootprintStyle style, string variant, IssueList? issues, Rect2 body = default, double toe = 0)
    {
        var pieces = new List<Pad> { pad };
        for (int index = 0; index < ep.Tabs.Count; index++)
        {
            Rect2 tab = ep.Tabs[index];
            if (toe > 1e-9 && ep.TerminalTabs.Contains(index))
            {
                // Out past each body edge the tab reaches.
                tab = new Rect2(
                    new Vec2(tab.Min.X - (Math.Abs(tab.Min.X - body.Min.X) < 1e-6 ? toe : 0), tab.Min.Y - (Math.Abs(tab.Min.Y - body.Min.Y) < 1e-6 ? toe : 0)),
                    new Vec2(tab.Max.X + (Math.Abs(tab.Max.X - body.Max.X) < 1e-6 ? toe : 0), tab.Max.Y + (Math.Abs(tab.Max.Y - body.Max.Y) < 1e-6 ? toe : 0)));
            }

            var piece = new ExposedPad(ep.Designator, tab.Centre, Dimension.Exact(tab.Width), Dimension.Exact(tab.Height));
            (Pad land, IReadOnlyList<FootprintGraphic> tabPaste) = ExposedPadLand(piece, others, style, snap: false);
            if (land.Width <= 1e-6 || land.Height <= 1e-6)
            {
                issues?.Warning("package", FormattableString.Invariant($"{variant}: exposed pad {ep.Designator}'s tab at ({Snap.Clean(tab.Centre.X)}, {Snap.Clean(tab.Centre.Y)}) has no room beside the lead lands, so it has no land: check the tab and the land pattern."));
                continue;
            }

            // A tab cut narrower than the profile's least tab land is no land (Nisshinbo DFN6-75's bar
            // tabs cut to 0.05 mm strips; request 20261217-0400): it is left off, and said so.
            double narrowest = Math.Min(land.Width, land.Height);
            if (narrowest < style.MinTabLandWidth - 1e-9 && narrowest < Math.Min(tab.Width, tab.Height) - 1e-6)
            {
                issues?.Warning("package", FormattableString.Invariant($"{variant}: exposed pad {ep.Designator}'s tab at ({Snap.Clean(tab.Centre.X)}, {Snap.Clean(tab.Centre.Y)}), cut to {land.Width} x {land.Height} to keep {style.MinExposedPadSpacing} mm from the lead lands, is narrower than the profile's {style.MinTabLandWidth} mm least tab land, so it has no land: give the manufacturer's land pattern for it."));
                continue;
            }

            if (Math.Abs(land.Width - tab.Width) > 1e-6 || Math.Abs(land.Height - tab.Height) > 1e-6)
            {
                issues?.Info("package", FormattableString.Invariant($"{variant}: exposed pad {ep.Designator}'s tab at ({Snap.Clean(tab.Centre.X)}, {Snap.Clean(tab.Centre.Y)}) reduced from {Snap.Clean(tab.Width)} x {Snap.Clean(tab.Height)} to {land.Width} x {land.Height} to keep {style.MinExposedPadSpacing} mm from the other lands."));
            }

            if (!ep.Turned && !Meets(pad.Bounds, land.Bounds) && Reattached(ep, tab, pad.Bounds, land, others, style) is Pad stretched)
            {
                // The pad's land was cut back or snapped away from a tab that met it: the tab runs
                // on to meet it again where that keeps clear of the other lands (Infineon PQFN-35;
                // request 20261214-1070).
                land = stretched;
            }

            // A turned pad's land is its own outline, so a tab must overlap that, not its bounds;
            // tabs square to the body meet the pad or each other along an edge.
            if (!pieces.Where((q, k) => k == 0 && ep.Turned ? Polygon2.Overlaps(q.PlacedOutline ?? q.Bounds.Corners, land.Bounds.Corners) : Meets(q.Bounds, land.Bounds)).Any())
            {
                issues?.Warning("package", FormattableString.Invariant($"{variant}: exposed pad {ep.Designator}'s tab at ({Snap.Clean(tab.Centre.X)}, {Snap.Clean(tab.Centre.Y)}), cut back to keep clear of the lead lands, no longer meets the pad's land: check the land pattern."));
            }

            pieces.Add(land with { Role = pad.Role });
            paste.AddRange(tabPaste);
        }

        return pieces;
    }

    /// <summary>
    /// A tab's land run on across the gap to its pad's land, when the tab met the pad as drawn and the
    /// pad's land was cut back or snapped away from it; null when the tab did not meet the pad, lies
    /// across from it in neither axis, or the run would come closer than the profile's spacing to
    /// another land.
    /// </summary>
    private static Pad? Reattached(ExposedPad ep, Rect2 tab, Rect2 padLand, Pad land, List<Pad> others, FootprintStyle style)
    {
        Rect2 drawn = Rect2.Centred(ep.Centre, ep.Width.Nominal, ep.Height.Nominal);
        if (!Meets(drawn, tab))
        {
            return null;
        }

        Rect2 b = land.Bounds;
        bool acrossX = b.Min.Y < padLand.Max.Y - 1e-6 && b.Max.Y > padLand.Min.Y + 1e-6;
        bool acrossY = b.Min.X < padLand.Max.X - 1e-6 && b.Max.X > padLand.Min.X + 1e-6;
        Rect2 run;
        if (acrossY && b.Min.Y >= padLand.Max.Y - 1e-6)
        {
            run = b with { Min = b.Min with { Y = padLand.Max.Y } };
        }
        else if (acrossY && b.Max.Y <= padLand.Min.Y + 1e-6)
        {
            run = b with { Max = b.Max with { Y = padLand.Min.Y } };
        }
        else if (acrossX && b.Min.X >= padLand.Max.X - 1e-6)
        {
            run = b with { Min = b.Min with { X = padLand.Max.X } };
        }
        else if (acrossX && b.Max.X <= padLand.Min.X + 1e-6)
        {
            run = b with { Max = b.Max with { X = padLand.Min.X } };
        }
        else
        {
            return null;
        }

        if (others.Any(o => Gap(o.Bounds, run) < style.MinExposedPadSpacing - 1e-6))
        {
            return null;
        }

        return land with { Centre = new Vec2(Snap.Clean(run.Centre.X), Snap.Clean(run.Centre.Y)), Width = Snap.Clean(run.Width), Height = Snap.Clean(run.Height) };
    }

    /// <summary>
    /// A turned exposed pad's land (a diamond under TI's X2SON): the pad's own outline at its nominal
    /// size, as a polygon pad. Rather than shrink it, each lead land that comes within the profile's
    /// exposed-pad spacing of it is cut back along the pad's nearest edge, offset by that spacing:
    /// the cut keeps the side of the line away from the pad, so every point left is at least the
    /// spacing from the pad (the pad lies wholly on its own side of each of its edges). The edge
    /// chosen is the one that leaves the most land. A cut land becomes a polygon pad.
    /// The pad's tabs (Toshiba DFN5B's stem) keep their size the same way: the lead lands are cut
    /// back from each tab as from the pad.
    /// </summary>
    private static Pad TurnedPadLand(ExposedPad ep, List<Pad> pads, FootprintStyle style, string variant, IssueList? issues)
    {
        IReadOnlyList<Vec2> outline = ep.Outline;
        Rect2 extent = Rect2.Bounding(outline);
        Pad land = StyledPad(ep.Designator, ep.Centre, extent.Width, extent.Height, style, PadShape.Rectangle) with
        {
            Shape = PadShape.Polygon,
            Outline = [.. outline.Select(p => new Vec2(Snap.Clean(p.X - ep.Centre.X), Snap.Clean(p.Y - ep.Centre.Y)))],
            Width = Snap.Clean(extent.Width),
            Height = Snap.Clean(extent.Height),
            Role = PadRole.ExposedPad,
            PasteEnabled = true,
        };

        var cut = new List<string>();
        IReadOnlyList<Vec2>[] copper = [outline, .. ep.Tabs.Select(t => t.Corners)];
        for (int i = 0; i < pads.Count; i++)
        {
            double original = Math.Abs(Polygon2.SignedArea(pads[i].PlacedOutline ?? pads[i].Bounds.Corners));
            foreach (IReadOnlyList<Vec2> piece in copper)
            {
                IReadOnlyList<Vec2> shape = pads[i].PlacedOutline ?? pads[i].Bounds.Corners;
                if (Polygon2.Distance(shape, piece) >= style.MinExposedPadSpacing - 1e-9)
                {
                    continue;
                }

                IReadOnlyList<Vec2> best = [];
                for (int k = 0; k < piece.Count; k++)
                {
                    Vec2 a = piece[k], b = piece[(k + 1) % piece.Count], edge = b - a;
                    var normal = new Vec2(edge.Y / edge.Length, -edge.X / edge.Length);
                    IReadOnlyList<Vec2> kept = Polygon2.ClipHalfPlane(shape, normal, Vec2.Dot(normal, a) + style.MinExposedPadSpacing);
                    if (Math.Abs(Polygon2.SignedArea(kept)) > Math.Abs(Polygon2.SignedArea(best)))
                    {
                        best = kept;
                    }
                }

                double after = Math.Abs(Polygon2.SignedArea(best));
                if (after < 1e-6)
                {
                    issues?.Error("package", FormattableString.Invariant($"{variant}: lead {pads[i].Designator}'s land has no room left beside turned exposed pad {ep.Designator}: check the pad and terminal dimensions, or give the manufacturer's land pattern."));
                    break;
                }

                var points = best.Select(p => new Vec2(Snap.Clean(p.X), Snap.Clean(p.Y))).ToList();
                Vec2 anchor = Polygon2.ContainsStrictly(points, pads[i].Centre, 1e-4) ? pads[i].Centre : Polygon2.Centroid(points);
                anchor = new Vec2(Snap.Clean(anchor.X), Snap.Clean(anchor.Y));
                Rect2 box = Rect2.Bounding(points);
                pads[i] = pads[i] with
                {
                    Shape = PadShape.Polygon,
                    Centre = anchor,
                    Outline = [.. points.Select(p => new Vec2(Snap.Clean(p.X - anchor.X), Snap.Clean(p.Y - anchor.Y)))],
                    Width = Snap.Clean(box.Width),
                    Height = Snap.Clean(box.Height),
                    Rotation = 0,
                };
                if (!cut.Contains(pads[i].Designator))
                {
                    cut.Add(pads[i].Designator);
                }
            }

            if (cut.Contains(pads[i].Designator) && Math.Abs(Polygon2.SignedArea(pads[i].PlacedOutline!)) < original / 2)
            {
                issues?.Warning("package", FormattableString.Invariant($"{variant}: lead {pads[i].Designator}'s land, cut back to keep clear of turned exposed pad {ep.Designator}, keeps less than half its area: check the land pattern, or give the manufacturer's."));
            }
        }

        if (cut.Count > 0)
        {
            issues?.Info("package", FormattableString.Invariant($"{variant}: the lands of leads {string.Join(", ", cut)} are cut back to keep {style.MinExposedPadSpacing} mm from turned exposed pad {ep.Designator}."));
        }

        return land;
    }

    /// <summary>Segments in each rounded corner of a paste aperture's outline.</summary>
    private const int CornerSegments = 8;

    /// <summary>
    /// A rectangle's outline, counter-clockwise from the bottom left as <see cref="Rect2.Corners"/>,
    /// with each corner rounded to <paramref name="radius"/> by <see cref="CornerSegments"/>
    /// straight segments on the arc (a region outline holds straight edges only). A radius of 0
    /// gives the four corners.
    /// </summary>
    internal static IReadOnlyList<Vec2> RoundedRect(Vec2 centre, double width, double height, double radius)
    {
        Rect2 r = Rect2.Centred(centre, width, height);
        radius = Math.Clamp(radius, 0, Math.Min(width, height) / 2);
        if (radius < 1e-6)
        {
            return r.Corners;
        }

        // Each corner's arc centre and the angle its arc starts at, going counter-clockwise.
        (Vec2 Centre, double Start)[] arcs =
        [
            (new Vec2(r.Min.X + radius, r.Min.Y + radius), 180),
            (new Vec2(r.Max.X - radius, r.Min.Y + radius), 270),
            (new Vec2(r.Max.X - radius, r.Max.Y - radius), 0),
            (new Vec2(r.Min.X + radius, r.Max.Y - radius), 90),
        ];
        var points = new List<Vec2>(arcs.Length * (CornerSegments + 1));
        foreach ((Vec2 c, double start) in arcs)
        {
            for (int k = 0; k <= CornerSegments; k++)
            {
                double a = (start + (90.0 * k / CornerSegments)) * Math.PI / 180;
                var p = new Vec2(Snap.Clean(c.X + (radius * Math.Cos(a))), Snap.Clean(c.Y + (radius * Math.Sin(a))));

                // At a full radius one corner's arc ends where the next begins: keep the point once.
                if (points.Count == 0 || (points[^1] - p).Length > 1e-9)
                {
                    points.Add(p);
                }
            }
        }

        if ((points[0] - points[^1]).Length < 1e-9)
        {
            points.RemoveAt(points.Count - 1);
        }

        return points;
    }

    /// <summary>Whether two rectangles overlap or share a length of edge (meeting only at a corner is not enough).</summary>
    private static bool Meets(Rect2 a, Rect2 b)
    {
        double x = Math.Min(a.Max.X, b.Max.X) - Math.Max(a.Min.X, b.Min.X), y = Math.Min(a.Max.Y, b.Max.Y) - Math.Max(a.Min.Y, b.Min.Y);
        return x >= -1e-6 && y >= -1e-6 && Math.Max(x, y) > 1e-6;
    }

    /// <summary>How far a joined lead land runs into its exposed pad's land, so the two are one piece of copper.</summary>
    private const double JoinOverlap = 0.05;

    /// <summary>
    /// A lead land run in, along its lead, until it overlaps the exposed pad's land it is one piece
    /// with; null if the land does not face the pad (they don't overlap across the lead).
    /// </summary>
    private static Pad? JoinedLand(Pad lead, Pad exposed)
    {
        Rect2 l = lead.Bounds, e = exposed.Bounds;
        // Lands that already overlap are one piece of copper (Diodes PowerDI5's tab, 0.18 into its
        // pad; request 20261212-2230).
        if (Math.Min(l.Max.X, e.Max.X) - Math.Max(l.Min.X, e.Min.X) > 1e-9 && Math.Min(l.Max.Y, e.Max.Y) - Math.Max(l.Min.Y, e.Min.Y) > 1e-9)
        {
            return lead;
        }

        // A land beside the pad (within its height) runs in along X whatever its shape: a wide tab's
        // land is taller than it is long.
        bool besideY = Math.Abs(lead.Centre.Y - e.Centre.Y) <= e.Height / 2;
        bool alongX = Math.Abs(lead.Centre.X - e.Centre.X) > e.Width / 2 && (lead.Width >= lead.Height || besideY);
        bool alongY = !alongX && Math.Abs(lead.Centre.Y - e.Centre.Y) > e.Height / 2;
        Rect2 run;
        if (alongX && l.Max.Y > e.Min.Y + 1e-9 && l.Min.Y < e.Max.Y - 1e-9)
        {
            double overlap = Math.Min(JoinOverlap, e.Width / 2);
            run = lead.Centre.X < e.Centre.X
                ? l with { Max = l.Max with { X = Math.Max(l.Max.X, e.Min.X + overlap) } }
                : l with { Min = l.Min with { X = Math.Min(l.Min.X, e.Max.X - overlap) } };
        }
        else if (alongY && l.Max.X > e.Min.X + 1e-9 && l.Min.X < e.Max.X - 1e-9)
        {
            double overlap = Math.Min(JoinOverlap, e.Height / 2);
            run = lead.Centre.Y < e.Centre.Y
                ? l with { Max = l.Max with { Y = Math.Max(l.Max.Y, e.Min.Y + overlap) } }
                : l with { Min = l.Min with { Y = Math.Min(l.Min.Y, e.Max.Y - overlap) } };
        }
        else
        {
            return null;
        }

        return lead with
        {
            Centre = new Vec2(Snap.Clean(run.Centre.X), Snap.Clean(run.Centre.Y)),
            Width = Snap.Clean(run.Width),
            Height = Snap.Clean(run.Height),
            Rotation = 0,
        };
    }

    /// <summary>
    /// The inner extent for a tab's land that keeps the minimum copper gap to the opposite row's
    /// lands of other terminals beside it: a tab land reaching in under the body stops short of
    /// their heels. The lead of the tab's own terminal may meet it.
    /// </summary>
    private static double TabInner(RowLand tab, IpcLandPattern pattern, FootprintStyle style)
    {
        double inner = tab.Inner;
        double half = tab.Row.Leads.Max(l => tab.Widths[l.Designator]) / 2;
        var own = tab.Row.Leads.Select(l => l.Designator).ToHashSet(StringComparer.Ordinal);
        foreach (RowLand other in pattern.Rows.Where(r => r.Row.Side == tab.Row.Side.Opposite()))
        {
            bool beside = other.Row.Leads.Any(l => !own.Contains(l.Designator) && Math.Abs(l.Offset) - (other.Widths[l.Designator] / 2) < half + style.MinPadSpacing - 1e-9);
            if (beside)
            {
                inner = Math.Max(inner, Snap.Up(style.MinPadSpacing - other.Inner, 0.01));
            }
        }

        return inner;
    }

    /// <summary>
    /// The inner extent of each lead's land (by designator) that keeps the minimum copper gap
    /// between the lands of perpendicular rows (quad packages). Two lands conflict only when they
    /// come closer than the gap. Each conflicting pair is cleared by trimming heels, the cheaper
    /// way: the land needing clearly less trimmed loses it alone; where the two need about the
    /// same (a square package's corner), both are trimmed by the least amount that puts their
    /// inner corners the gap apart diagonally, which keeps the pattern symmetric and leaves each
    /// more of its terminal. Lands in no conflict keep their full IPC length: on the usual quad
    /// only the corner lands are trimmed; on a fine-pitch or interleaved package (the 14-land
    /// 2.5 × 3 mm IMUs) a few more may be. A land in several conflicts takes the deepest trim.
    /// </summary>
    private static Dictionary<(int Row, string Lead), double> CornerInners(IpcLandPattern pattern, FootprintStyle style)
    {
        // Keyed by row and designator: a lead and its tab (SOT-89) share a designator in two rows.
        var inners = new Dictionary<(int Row, string Lead), double>();
        for (int row = 0; row < pattern.Rows.Count; row++)
        {
            foreach (Lead lead in pattern.Rows[row].Row.Leads)
            {
                inners[(row, lead.Designator)] = pattern.Rows[row].Inner;
            }
        }

        var quad = pattern.Rows.Select((r, i) => (Land: r, Index: i)).Where(r => !r.Land.Row.IsTab && r.Land.Row.Leads.Count > 0).ToList();
        var across = quad.Where(r => r.Land.Row.Side is PackageSide.Left or PackageSide.Right).SelectMany(r => r.Land.Row.Leads.Select(l => (r.Land, Lead: l, Key: (r.Index, l.Designator)))).ToList();
        var upDown = quad.Where(r => r.Land.Row.Side is PackageSide.Top or PackageSide.Bottom).SelectMany(r => r.Land.Row.Leads.Select(l => (r.Land, Lead: l, Key: (r.Index, l.Designator)))).ToList();
        double gap = style.MinPadSpacing;
        foreach (var a in across)
        {
            Rect2 ra = LandRect(a.Land, a.Lead, a.Land.Inner);
            foreach (var b in upDown)
            {
                Rect2 rb = LandRect(b.Land, b.Lead, b.Land.Inner);
                if (Gap(ra, rb) >= gap - 1e-9)
                {
                    continue;
                }

                // How far each heel must come back to clear the other land along its own length.
                double needA = Reach(rb, a.Land) + gap - a.Land.Inner, needB = Reach(ra, b.Land) + gap - b.Land.Inner;
                double trimA, trimB;
                if (Math.Abs(needA - needB) < 0.01)
                {
                    // Trim both by t: their axis gaps grow from (gap - need) by t; find the least t
                    // that leaves them the gap apart.
                    double lo = 0, hi = Math.Max(needA, needB);
                    for (int i = 0; i < 50; i++)
                    {
                        double t = (lo + hi) / 2;
                        double dx = Math.Max(gap - needA + t, 0), dy = Math.Max(gap - needB + t, 0);
                        (lo, hi) = Math.Sqrt((dx * dx) + (dy * dy)) >= gap ? (lo, t) : (t, hi);
                    }

                    (trimA, trimB) = (hi, hi);
                }
                else
                {
                    (trimA, trimB) = needA < needB ? (needA, 0.0) : (0.0, needB);
                }

                inners[a.Key] = Math.Max(inners[a.Key], Snap.Up(a.Land.Inner + trimA, 0.01));
                inners[b.Key] = Math.Max(inners[b.Key], Snap.Up(b.Land.Inner + trimB, 0.01));
            }
        }

        // Each pair was cleared on its own, so a land may be trimmed for a neighbour that another
        // pair has since trimmed further. Such a land gets its full length back when it is clear of
        // the perpendicular lands as they now stand (each step keeps every gap, so the result holds;
        // only whole trims are given back, so a symmetric pattern stays symmetric).
        foreach (var (x, others) in across.Select(a => (a, upDown)).Concat(upDown.Select(b => (b, across))))
        {
            double current = inners[x.Key];
            if (current <= x.Land.Inner + 1e-9)
            {
                continue;
            }

            bool Clear(double inner) => others.All(o =>
                Gap(LandRect(x.Land, x.Lead, inner), LandRect(o.Land, o.Lead, inners[o.Key])) >= gap - 1e-9);
            if (Clear(x.Land.Inner))
            {
                inners[x.Key] = x.Land.Inner;
            }
        }

        return inners;
    }

    /// <summary>How far a rectangle reaches in a land's outward direction from the body centre.</summary>
    private static double Reach(Rect2 other, RowLand land) => other.Corners.Max(c => Vec2.Dot(c, land.Row.Side.Outward()));

    /// <summary>
    /// The copper gap between two rectangles: the true distance between their nearest points, so
    /// diagonal neighbours are measured corner to corner. Negative when they overlap.
    /// </summary>
    public static double Gap(Rect2 a, Rect2 b)
    {
        double dx = Math.Max(b.Min.X - a.Max.X, a.Min.X - b.Max.X), dy = Math.Max(b.Min.Y - a.Max.Y, a.Min.Y - b.Max.Y);
        return dx > 0 && dy > 0 ? Math.Sqrt((dx * dx) + (dy * dy)) : Math.Max(dx, dy);
    }

    /// <summary>A lead's land as a rectangle, from the given inner extent to the row's outer one.</summary>
    private static Rect2 LandRect(RowLand land, Lead lead, double inner)
    {
        double length = land.Outer - inner, width = land.Widths[lead.Designator];
        Vec2 centre = land.Row.TipCentre(land.Placed(lead), (land.Outer + inner) / 2);
        return land.Row.Side is PackageSide.Left or PackageSide.Right
            ? Rect2.Centred(centre, length, width)
            : Rect2.Centred(centre, width, length);
    }

    /// <summary>
    /// The land for an exposed pad: its nominal size, reduced where needed to keep the minimum
    /// copper gap to the lead lands (IPC-7351 Table 3-13 note: keep clearance to the thermal tab),
    /// with its paste split into a grid of windowpane apertures when it is large. Its size is snapped
    /// down to 0.01 mm about its centre, unless <paramref name="snap"/> is false (a tab, whose edges
    /// must stay where they meet its pad).
    /// </summary>
    public static (Pad Pad, IReadOnlyList<FootprintGraphic> Paste) ExposedPadLand(ExposedPad ep, IReadOnlyList<Pad> leadPads, FootprintStyle style, bool snap = true, bool byShape = false)
    {
        ArgumentNullException.ThrowIfNull(ep);
        ArgumentNullException.ThrowIfNull(leadPads);
        ArgumentNullException.ThrowIfNull(style);
        Rect2 nominal = Rect2.Centred(ep.Centre, ep.Width.Nominal, ep.Height.Nominal), r = nominal;
        // Where a land lies by its centre: beside the pad in X (past its left or right edge, within
        // its height), in Y, over it, or off a corner (past both).
        bool PastX(Pad p) => Math.Abs(p.Centre.X - nominal.Centre.X) > nominal.Width / 2;
        bool PastY(Pad p) => Math.Abs(p.Centre.Y - nominal.Centre.Y) > nominal.Height / 2;
        bool Corner(Pad p) => PastX(p) && PastY(p);

        // The lands beside the pad first, then those off its corners: by then a corner land of a
        // row beside the pad is usually clear, the row having pulled its edge back.
        // A land shaped by its corners (corners[].land) keeps clear of the others by its shape: a
        // lead land its full shaped outline is far enough from needs no cut.
        IReadOnlyList<Vec2>? shape = ep.LandCorners.Count > 0 && !ep.Turned
            ? ShapedLand(StyledPad(ep.Designator, nominal.Centre, nominal.Width, nominal.Height, style, PadShape.Rectangle), ep.LandCorners).PlacedOutline
            : null;
        foreach (Pad p in leadPads.Where(p => !Corner(p)).Concat(leadPads.Where(Corner)))
        {
            if ((shape is not null || (byShape && p.Outline is not null))
                && Polygon2.Distance(shape ?? nominal.Corners, p.PlacedOutline ?? p.Bounds.Corners) >= style.MinExposedPadSpacing - 1e-9
                && !Polygon2.Overlaps(shape ?? nominal.Corners, p.PlacedOutline ?? p.Bounds.Corners))
            {
                continue;
            }

            Rect2 keep = p.Bounds.Inflate(style.MinExposedPadSpacing);

            // Touching is clear: a corner land of a row whose edge is pulled back meets it.
            if (!keep.Inflate(-1e-9).Overlaps(r))
            {
                continue;
            }

            // Pull back the edge facing the lead land. A land beside the pad moves only the left or
            // right edge (or top or bottom), so a row of lands along one side never shortens the pad
            // along the row. A land over the pad moves whichever edge needs least.
            double left = keep.Max.X - r.Min.X, right = r.Max.X - keep.Min.X, bottom = keep.Max.Y - r.Min.Y, top = r.Max.Y - keep.Min.Y;
            double inf = double.PositiveInfinity;
            if (Corner(p))
            {
                bool onLeft = p.Centre.X < nominal.Centre.X, below = p.Centre.Y < nominal.Centre.Y;
                bool clearX = p.Bounds.Max.X <= nominal.Min.X + 1e-9 || p.Bounds.Min.X >= nominal.Max.X - 1e-9;
                bool clearY = p.Bounds.Max.Y <= nominal.Min.Y + 1e-9 || p.Bounds.Min.Y >= nominal.Max.Y - 1e-9;
                bool alongX;
                if (clearX || clearY)
                {
                    // Off the corner and still in the way once the rows beside it have cut: the facing
                    // edge whose cut loses the least of the pad (Infineon PQFN-35's PVIN pad, a lead
                    // land below its corner: lift the bottom edge 0.025, not pull the side in 0.35;
                    // request 20261214-1070).
                    alongX = (onLeft ? left : right) * r.Height <= (below ? bottom : top) * r.Width;
                }
                else
                {
                    // Reaching in over the pad both ways (a tiny pad between two rows): the edge its
                    // lead points at, the land being longest along its lead, as the rest of its row.
                    alongX = p.Width >= p.Height;
                }

                (left, right, bottom, top) = alongX
                    ? (onLeft ? left : inf, onLeft ? inf : right, inf, inf)
                    : (inf, inf, below ? bottom : inf, below ? inf : top);
            }
            else if (PastX(p))
            {
                bottom = top = inf;
            }
            else if (PastY(p))
            {
                left = right = inf;
            }

            double min = new[] { left, right, bottom, top }.Min();
            r = min == left ? r with { Min = r.Min with { X = keep.Max.X } }
                : min == right ? r with { Max = r.Max with { X = keep.Min.X } }
                : min == bottom ? r with { Min = r.Min with { Y = keep.Max.Y } }
                : r with { Max = r.Max with { Y = keep.Min.Y } };
        }

        double w = snap ? Snap.Down(r.Width, 0.01) : Snap.Clean(r.Width), h = snap ? Snap.Down(r.Height, 0.01) : Snap.Clean(r.Height);
        IReadOnlyList<FootprintGraphic> apertures = Windowpane(Rect2.Centred(r.Centre, w, h), style);
        Pad pad = StyledPad(ep.Designator, r.Centre, w, h, style, PadShape.Rectangle) with { Role = PadRole.ExposedPad, PasteEnabled = apertures.Count == 0 };
        return (pad, apertures);
    }

    /// <summary>
    /// The profile's windowpane stencil for an exposed pad: none (the pad's own opening) when the pad
    /// is no larger than the largest aperture each way; else a grid of apertures, as few as keep
    /// each cell within that size, each covering the profile's share of its cell.
    /// </summary>
    public static IReadOnlyList<FootprintGraphic> Windowpane(Rect2 r, FootprintStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        double w = r.Width, h = r.Height;
        var apertures = new List<FootprintGraphic>();
        if (w > style.ExposedPadPasteMaxAperture || h > style.ExposedPadPasteMaxAperture)
        {
            int nx = (int)Math.Ceiling(w / style.ExposedPadPasteMaxAperture);
            int ny = (int)Math.Ceiling(h / style.ExposedPadPasteMaxAperture);
            double scale = Math.Sqrt(style.ExposedPadPasteCoverage);
            double cw = w / nx, ch = h / ny;
            double aw = Snap.Down(cw * scale, 0.01), ah = Snap.Down(ch * scale, 0.01);
            for (int j = 0; j < ny; j++)
            {
                for (int i = 0; i < nx; i++)
                {
                    Vec2 c = new(r.Centre.X - (w / 2) + (cw * (i + 0.5)), r.Centre.Y + (h / 2) - (ch * (j + 0.5)));
                    Rect2 a = Rect2.Centred(new Vec2(Snap.Clean(c.X), Snap.Clean(c.Y)), aw, ah);
                    apertures.Add(new FootprintPolygon(FootprintLayer.TopPaste, a.Corners));
                }
            }
        }

        return apertures;
    }

    /// <summary>
    /// The profile's windowpane stencil for a polygon exposed pad: the grid over the outline's bounds,
    /// or over the largest rectangle inside the outline (a drain land with side tabs: its body),
    /// whichever puts more paste on the copper, keeping the apertures that lie wholly inside the
    /// outline. None (the pad's own opening) when the pad is no larger than the largest aperture or
    /// no aperture fits.
    /// </summary>
    public static IReadOnlyList<FootprintGraphic> Windowpane(IReadOnlyList<Vec2> outline, FootprintStyle style)
    {
        ArgumentNullException.ThrowIfNull(outline);
        ArgumentNullException.ThrowIfNull(style);
        double minX = outline.Min(p => p.X), maxX = outline.Max(p => p.X), minY = outline.Min(p => p.Y), maxY = outline.Max(p => p.Y);
        var candidates = new List<Rect2> { Rect2.Centred(new Vec2((minX + maxX) / 2, (minY + maxY) / 2), maxX - minX, maxY - minY) };
        if (LargestInside(outline) is Rect2 core)
        {
            candidates.Add(core);
        }

        IReadOnlyList<FootprintGraphic> best = [];
        double most = 0;
        foreach (Rect2 r in candidates)
        {
            List<FootprintGraphic> inside = [.. Windowpane(r, style).Where(g => Inside(((FootprintPolygon)g).Points, outline))];
            double area = inside.Sum(g => Math.Abs(Polygon2.SignedArea(((FootprintPolygon)g).Points)));
            if (area > most + 1e-9)
            {
                (best, most) = (inside, area);
            }
        }

        return best;
    }

    /// <summary>Whether a convex polygon lies inside the outline, clear of its edges.</summary>
    private static bool Inside(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> outline)
    {
        for (int i = 0; i < a.Count; i++)
        {
            for (int j = 0; j < outline.Count; j++)
            {
                if (Polygon2.SegmentsDistance(a[i], a[(i + 1) % a.Count], outline[j], outline[(j + 1) % outline.Count]) <= 1e-9)
                {
                    return false;
                }
            }
        }

        return Polygon2.ContainsStrictly(outline, Polygon2.Centroid(a)) && !outline.Any(p => Polygon2.ContainsStrictly(a, p));
    }

    /// <summary>
    /// The largest axis-aligned rectangle inside the outline with its sides on the outline's vertex
    /// coordinates (exact for an outline of horizontal and vertical edges), or null for a large
    /// outline (over 32 vertices) or none found.
    /// </summary>
    private static Rect2? LargestInside(IReadOnlyList<Vec2> outline)
    {
        if (outline.Count > 32)
        {
            return null;
        }

        const double shrink = 1e-6;
        double[] xs = [.. outline.Select(p => p.X).Distinct().Order()], ys = [.. outline.Select(p => p.Y).Distinct().Order()];
        Rect2? best = null;
        double most = 0;
        for (int i = 0; i < xs.Length; i++)
        {
            for (int k = i + 1; k < xs.Length; k++)
            {
                for (int j = 0; j < ys.Length; j++)
                {
                    for (int l = j + 1; l < ys.Length; l++)
                    {
                        double w = xs[k] - xs[i], h = ys[l] - ys[j];
                        if (w * h <= most)
                        {
                            continue;
                        }

                        var r = Rect2.Centred(new Vec2((xs[i] + xs[k]) / 2, (ys[j] + ys[l]) / 2), w, h);
                        if (Inside(Rect2.Centred(r.Centre, w - (2 * shrink), h - (2 * shrink)).Corners, outline))
                        {
                            (best, most) = (r, w * h);
                        }
                    }
                }
            }
        }

        return best;
    }

    /// <summary>
    /// The manufacturer's recommended land pattern. Uniform pads are placed at every lead, centred
    /// <c>rowSpacing / 2</c> from the body centre; explicit pads replace uniform pads of the same
    /// number or add to them. A pad-free definition gets one land per lead from its explicit pads only.
    /// </summary>
    public static LandPattern FromManufacturer(PackageGeometry package, ManufacturerLandPattern mfr, FootprintStyle style, IssueList issues, string path = "landPatterns.manufacturer")
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(mfr);
        ArgumentNullException.ThrowIfNull(style);
        ArgumentNullException.ThrowIfNull(issues);
        PadShape? shape = mfr.Shape is PadShapeName s ? ToShape(s) : null;
        var pads = new List<Pad>();
        bool uniform = mfr.PadLength is not null || mfr.PadWidth is not null || mfr.RowSpacing is not null;
        if (uniform && package.Rows.Count == 0 && package.Points.Count > 0)
        {
            // Terminals at points (balls, through-hole pins): one land at each, padWidth across X and
            // padLength (default padWidth) along Y, round unless a shape is given; no row spacing.
            if (mfr.PadWidth is not double width || width <= 0)
            {
                issues.Error($"{path}.padWidth", "A uniform land pattern at point terminals needs padWidth (> 0): the land diameter, or its X size.");
            }
            else
            {
                double height = mfr.PadLength is double pl && pl > 0 ? pl : width;
                pads.AddRange(package.Points.Select(b => Uniform(package, b.Designator, b.Centre, width, height, shape ?? PadShape.Circle, mfr, style)));
            }
        }
        else if (uniform)
        {
            if (mfr.PadLength is not double length || length <= 0)
            {
                issues.Error($"{path}.padLength", "A uniform manufacturer land pattern needs padLength (> 0).");
            }

            if (mfr.PadWidth is not double width || width <= 0)
            {
                issues.Error($"{path}.padWidth", "A uniform manufacturer land pattern needs padWidth (> 0).");
            }

            if (mfr.RowSpacing is not double spacing || spacing <= 0)
            {
                issues.Error($"{path}.rowSpacing", "A uniform manufacturer land pattern needs rowSpacing (> 0), the centre-to-centre distance between opposite pad rows.");
            }

            if (mfr.PadLength is double pl && mfr.PadWidth is double pw && mfr.RowSpacing is double c && pl > 0 && pw > 0 && c > 0)
            {
                double cy = mfr.RowSpacingY ?? c;
                foreach ((LeadRow row, Lead lead) in package.AllLeads)
                {
                    bool alongY = row.Side is PackageSide.Left or PackageSide.Right;
                    Vec2 centre = row.TipCentre(lead, (alongY ? c : cy) / 2);
                    pads.Add(alongY
                        ? Uniform(package, lead.Designator, centre, pl, pw, shape ?? style.PadShape, mfr, style)
                        : Uniform(package, lead.Designator, centre, pw, pl, shape ?? style.PadShape, mfr, style));
                }
            }
        }

        // Explicit pads and apertures are drawn from the datasheet's origin; the offset moves it to the body centre.
        var offset = new Vec2(mfr.OffsetX ?? 0, mfr.OffsetY ?? 0);
        var paste = new List<FootprintGraphic>();
        var explicitPads = mfr.Pads ?? [];

        // A side whose stencil is given takes no windowpane of the profile's.
        HashSet<PadSide> stencilled = [.. (mfr.PasteApertures ?? []).Select(a => a.Side ?? PadSide.Top)];
        var replaceable = Enumerable.Range(0, pads.Count).ToHashSet();
        for (int i = 0; i < explicitPads.Count; i++)
        {
            ManufacturerPad mp = explicitPads[i];
            string p = $"{path}.pads[{i}]";
            if (mp.Numbers is [string firstNumber, ..])
            {
                // One land for several pad numbers (request 20261212-2230): drawn for the first, then
                // copied for the others below.
                mp = mp.WithNumber(firstNumber);
            }

            if (string.IsNullOrWhiteSpace(mp.Number))
            {
                issues.Error($"{p}.number", "A pad needs a number.");
                continue;
            }

            if (mp.Corners is { Count: > 0 } corners)
            {
                // Shaped corners (request 20261217-0400 item 9): the rectangle becomes a polygon.
                if (CornerOutline(mp, corners, p, issues) is not { } shaped)
                {
                    continue;
                }

                var copy = mp.WithNumber(mp.Number);
                copy.Shape = PadShapeName.Polygon;
                copy.Outline = shaped;
                mp = copy;
            }

            bool polygon = mp.Shape == PadShapeName.Polygon;
            if (polygon ? mp.Outline is not { Count: >= 3 } : mp.Width <= 0 || mp.Height <= 0)
            {
                issues.Error(p, polygon ? "A polygon pad needs its outline." : "A pad needs a width and height greater than zero.");
                continue;
            }

            // A slot runs along the pad's long side. Altium keeps a slot along the pad's own X, so a
            // tall slotted pad (E-Switch EG1206's 1.4 × 2.9 frame legs) is written as the same pad
            // turned a quarter: its sides swapped and 90° added, with any drill offset turned with
            // it. That is how the owner redrew EG1206's leg by hand in Altium.
            if (mp.SlotLength is not null && !polygon && mp.Height > mp.Width + 1e-9)
            {
                var turned = mp.WithNumber(mp.Number);
                (turned.Width, turned.Height) = (mp.Height, mp.Width);
                turned.Rotation = (mp.Rotation ?? 0) + 90;
                turned.DrillOffset = mp.DrillOffset is { } o ? new PadOffsetDefinition { X = o.Y, Y = -o.X } : null;
                mp = turned;
            }

            // A slotted plated hole (request 20261217-1400): longer than its width, inside the pad.
            if (mp.SlotLength is double slot && (mp.Drill is not double width || !(width > 0) || !(slot > width) || polygon || slot > mp.Width + 1e-9 || width > mp.Height + 1e-9))
            {
                issues.Error($"{p}.slotLength", "A slot needs drill (its width), must be longer than it, and must fit inside the pad: slotLength along the pad's long side, drill across it.");
                continue;
            }

            // A hole off the pad's centre (request 20261217-1540: C&K PTS840's pin-in-paste pins),
            // wholly inside the pad, its slot's reach included.
            Vec2? holeOffset = null;
            if (mp.DrillOffset is { } shift)
            {
                double reach = (mp.SlotLength ?? mp.Drill ?? 0) / 2, radius = (mp.Drill ?? 0) / 2;
                if (mp.Drill is not double || polygon || !double.IsFinite(shift.X) || !double.IsFinite(shift.Y)
                    || Math.Abs(shift.X) + reach > (mp.Width / 2) + 1e-9 || Math.Abs(shift.Y) + radius > (mp.Height / 2) + 1e-9)
                {
                    issues.Error($"{p}.drillOffset", "A drill offset needs drill, and moves the hole only within the pad: the whole hole must lie inside it (not for a polygon pad).");
                    continue;
                }

                holeOffset = new Vec2(shift.X, shift.Y);
            }

            var anchor = new Vec2(mp.X + offset.X, mp.Y + offset.Y);
            PadShape padShape = mp.Shape is PadShapeName ps ? ToShape(ps) : mp.ExposedPad ? PadShape.Rectangle : shape ?? style.PadShape;
            Pad pad = (polygon
                ? Pad.Polygon(mp.Number, anchor, [.. mp.Outline!.Select(xy => new Vec2(xy[0], xy[1]))]).Rotated(Rotation.FromDegrees(mp.Rotation ?? 0)) with { Centre = anchor }
                : StyledPad(mp.Number, anchor, mp.Width, mp.Height, style, padShape, mp.CornerRatio ?? mfr.CornerRatio)) with
            {
                Rotation = polygon ? 0 : mp.Rotation ?? 0,
                Role = mp.ExposedPad ? PadRole.ExposedPad : mp.Number == PackageGeometry.MechanicalDesignator ? PadRole.Mechanical : PadRole.Terminal,
                Bottom = mp.Side == PadSide.Bottom,
                PasteEnabled = mp.Paste ?? true,
                PasteExpansion = mp.PasteExpansion,
                SolderMaskExpansion = mp.MaskExpansion,
                Drill = mp.Drill is double d && d > 0 ? new PadDrill(d, SlotLength: mp.SlotLength, Offset: holeOffset) : null,
            };
            if ((mp.Shape ?? (mp.ExposedPad ? null : mfr.Shape)) == PadShapeName.DShaped)
            {
                pad = DShaped(pad);
            }
            else if ((mp.Shape ?? (mp.ExposedPad ? null : mfr.Shape)) == PadShapeName.Octagon)
            {
                pad = Octagonal(pad);
            }

            if (mp.MaskWidth is double mw && mp.MaskHeight is double mh)
            {
                (pad, IReadOnlyList<FootprintGraphic> openings) = MaskDefined(pad, mw, mh, mp.Paste ?? true, mp.PasteExpansion ?? 0);
                paste.AddRange(OnSideOf(pad, openings));
            }
            else if (mp.MaskOutline is { Count: >= 3 } maskOutline)
            {
                (pad, IReadOnlyList<FootprintGraphic> openings) = MaskOutlined(pad, [.. maskOutline.Select(xy => new Vec2(xy[0], xy[1]))], mp.Paste ?? true);
                paste.AddRange(OnSideOf(pad, openings));
            }
            else if (mfr.ExposedPadPaste == ExposedPadPasteMode.Profile && mp.ExposedPad && mp.Paste is null && mp.PasteExpansion is null && pad.PlacedOutline is { } outline && !stencilled.Contains(mp.Side ?? PadSide.Top))
            {
                // A polygon exposed pad (a castellated drain land) takes the windowpane too: the grid
                // over its bounds, keeping the apertures that lie wholly on the copper (request
                // 20261214-1030). It had taken nothing.
                IReadOnlyList<FootprintGraphic> windows = Windowpane(outline, style);
                if (windows.Count > 0)
                {
                    pad = pad with { PasteEnabled = false };
                    paste.AddRange(OnSideOf(pad, windows));
                }
            }
            else if (mfr.ExposedPadPaste == ExposedPadPasteMode.Profile && mp.ExposedPad && mp.Paste is null && mp.PasteExpansion is null && pad.Shape is PadShape.Rectangle or PadShape.RoundedRectangle && pad.Rotation == 0 && !stencilled.Contains(mp.Side ?? PadSide.Top))
            {
                // The profile's windowpane stencil, as the IPC patterns give an exposed pad.
                IReadOnlyList<FootprintGraphic> windows = Windowpane(Rect2.Centred(pad.Centre, pad.Width, pad.Height), style);
                if (windows.Count > 0)
                {
                    pad = pad with { PasteEnabled = false };
                    paste.AddRange(OnSideOf(pad, windows));
                }
            }

            // A pad replaces the uniform pad of its number, once: another of the same number (four MP
            // corner pads) is added, as are those of a number no lead has and a pad on the bottom,
            // which the uniform pads never are.
            // A land of several numbers is one piece of copper written once for each; the paste
            // opening goes with the first only.
            IEnumerable<Pad> copies = [pad, .. (explicitPads[i].Numbers ?? []).Skip(1).Select(n => pad with
            {
                Designator = n,
                PasteEnabled = false,
                Role = n == PackageGeometry.MechanicalDesignator ? PadRole.Mechanical : pad.Role,
            })];
            foreach (Pad each in copies)
            {
                int existing = Enumerable.Range(0, pads.Count).FirstOrDefault(j => !each.Bottom && replaceable.Contains(j) && pads[j].Designator == each.Designator, -1);
                if (existing >= 0)
                {
                    pads[existing] = each;
                    replaceable.Remove(existing);
                }
                else
                {
                    pads.Add(each);
                }
            }
        }

        if (pads.Count > 0 && pads.All(p => p.Bottom))
        {
            // Everything but the pads is drawn for a part on the top, and Altium flips a placed
            // component to the other side whole.
            issues.Error($"{path}.pads", "Every pad is on the bottom of the board. Draw the part as mounted on the top, its pads without \"side\": Altium puts a placed component on the other side whole.");
            return new LandPattern([], []);
        }

        if (!uniform && explicitPads.Count == 0)
        {
            issues.Error(path, "The manufacturer land pattern needs either padLength, padWidth and rowSpacing, or explicit pads.");
        }

        if (mfr.BallStencil is { } stencil)
        {
            if (package.Grid is null)
            {
                issues.Error($"{path}.ballStencil", "ballStencil is a bga's stencil: one opening a ball. Give other stencils as pasteApertures.");
            }
            else
            {
                paste.AddRange(BallStencil(pads, package, stencil, issues, $"{path}.ballStencil"));
            }
        }

        foreach (PasteApertureDefinition a in mfr.PasteApertures ?? [])
        {
            var at = new Vec2(a.X + offset.X, a.Y + offset.Y);
            paste.Add(new FootprintPolygon(a.Side == PadSide.Bottom ? FootprintLayer.BottomPaste : FootprintLayer.TopPaste, a.Outline is { Count: >= 3 } corners
                ? [.. corners.Select(xy => at + new Vec2(xy[0], xy[1]))]
                : RoundedRect(at, a.Width, a.Height, (a.CornerRatio ?? 0) * Math.Min(a.Width, a.Height))));
        }

        // Gang relief (requests 20261219-2130, 20261221-2030): one mask opening over a row of pads;
        // the pads within it close their own openings, so no mask web is left between them.
        for (int i = 0; i < (mfr.MaskOpenings?.Count ?? 0); i++)
        {
            MaskOpeningDefinition m = mfr.MaskOpenings![i];
            Rect2 opening = Rect2.Centred(new Vec2(m.X + offset.X, m.Y + offset.Y), m.Width, m.Height);
            List<int> within = [.. Enumerable.Range(0, pads.Count).Where(k => pads[k].Drill is null && !pads[k].Bottom && opening.Inflate(1e-6).Contains(pads[k].Bounds.Min, 0) && opening.Inflate(1e-6).Contains(pads[k].Bounds.Max, 0))];
            if (within.Count == 0)
            {
                issues.Warning($"{path}.maskOpenings[{i}]", "The mask opening covers no pad whole: check its place and size against the pads.");
            }

            foreach (int k in within)
            {
                pads[k] = pads[k] with { SolderMaskExpansion = -Math.Ceiling(Math.Max(pads[k].Width, pads[k].Height) * 50) / 100 };
            }

            if (pads.Where((p, k) => !within.Contains(k) && !p.Bottom && p.Bounds.Overlaps(opening)).Select(p => p.Designator).ToList() is { Count: > 0 } partly)
            {
                issues.Warning($"{path}.maskOpenings[{i}]", $"The mask opening covers only part of pad(s) {string.Join(", ", partly.Distinct(StringComparer.Ordinal))}: those keep their own openings as well.");
            }

            paste.Add(new FootprintPolygon(FootprintLayer.TopSolderMask, RoundedRect(opening.Centre, m.Width, m.Height, (m.CornerRatio ?? 0) * Math.Min(m.Width, m.Height))));
        }

        pads.AddRange(Vias(mfr, pads, offset, issues, path));

        if (mfr.Rotation is double rot && rot != 0)
        {
            var r = Rotation.FromDegrees(rot);
            pads = pads.Select(p => p.Rotated(r)).ToList();
            paste = paste.Select(g => g.Rotated(r)).ToList();
        }

        // Exposed pads the package defines but the pattern omits are an error to report, not guess.
        var numbers = pads.Select(p => p.Designator).ToHashSet(StringComparer.Ordinal);
        // A fused lead's further numbers come with its land (SharedLands).
        numbers.UnionWith(package.SharedNumbers.Where(s => numbers.Contains(s.Key)).SelectMany(s => s.Value));
        foreach (string missing in package.Designators.Where(d => !numbers.Contains(d)))
        {
            issues.Error(path, $"The manufacturer land pattern has no pad {missing}.");
        }

        return new LandPattern(pads, paste);
    }

    /// <summary>A pad's separate mask and paste openings on its own side of the board.</summary>
    private static IEnumerable<FootprintGraphic> OnSideOf(Pad pad, IReadOnlyList<FootprintGraphic> openings) =>
        pad.Bottom
            ? openings.Select(g => g with { Layer = g.Layer switch { FootprintLayer.TopSolderMask => FootprintLayer.BottomSolderMask, FootprintLayer.TopPaste => FootprintLayer.BottomPaste, _ => g.Layer } })
            : openings;

    /// <summary>
    /// A solder-mask-defined pad (TI's PowerPAD thermal land: copper larger than its mask opening).
    /// Altium gives a pad one mask expansion for all its edges, so the pad's own opening is closed
    /// (a manual expansion of minus half its larger side, as for a pad without paste) and the
    /// opening is drawn on the top solder mask layer, centred on the pad. The paste covers the
    /// opening, grown or shrunk by the paste expansion, rather than the copper.
    /// </summary>
    private static (Pad Pad, IReadOnlyList<FootprintGraphic> Openings) MaskDefined(Pad pad, double maskWidth, double maskHeight, bool paste, double pasteExpansion)
    {
        double close = -Math.Ceiling(Math.Max(pad.Width, pad.Height) * 50) / 100;
        var turn = Rotation.FromDegrees(pad.Rotation);
        FootprintPolygon Opening(FootprintLayer layer, double w, double h) =>
            new(layer, [.. Rect2.Centred(Vec2.Zero, w, h).Corners.Select(c => pad.Centre + turn.Apply(c))]);

        var openings = new List<FootprintGraphic> { Opening(FootprintLayer.TopSolderMask, maskWidth, maskHeight) };
        double pw = maskWidth + (2 * pasteExpansion), ph = maskHeight + (2 * pasteExpansion);
        if (paste && pw > 0 && ph > 0)
        {
            openings.Add(Opening(FootprintLayer.TopPaste, pw, ph));
        }

        return (pad with { SolderMaskExpansion = close, PasteEnabled = false, PasteExpansion = null }, openings);
    }

    /// <summary>
    /// A bga's stencil (request 20261214-1010): each ball land's own paste is turned off and an
    /// opening of the stencil's size drawn for it. Where the stencil has its own pitch, the openings
    /// spread from the centre of the balls' extent: each lies as far from it as its land, scaled by
    /// the stencil's pitch over the lands' (EPC2216: 250 µm openings at 450 × 425 over lands at 400).
    /// The lands' pitch is read from the lands themselves, so it is in the drawing's frame, as the
    /// stencil's is.
    /// </summary>
    private static List<FootprintGraphic> BallStencil(List<Pad> pads, PackageGeometry package, BallStencilDefinition stencil, IssueList issues, string path)
    {
        var balls = package.Points.Select(p => p.Designator).ToHashSet(StringComparer.Ordinal);
        var lands = Enumerable.Range(0, pads.Count).Where(i => balls.Contains(pads[i].Designator) && pads[i].Drill is null && !pads[i].Bottom).ToList();
        var openings = new List<FootprintGraphic>();
        if (lands.Count == 0)
        {
            return openings;
        }

        static double? Pitch(IEnumerable<double> values)
        {
            double[] distinct = [.. values.Select(v => Math.Round(v, 6)).Distinct().Order()];
            return distinct.Length < 2 ? null : distinct.Zip(distinct.Skip(1), (a, b) => b - a).Min();
        }

        double? landX = Pitch(lands.Select(i => pads[i].Centre.X)), landY = Pitch(lands.Select(i => pads[i].Centre.Y));
        double pitchX = stencil.PitchX ?? landX ?? 0, pitchY = stencil.PitchY ?? landY ?? 0;
        if ((landX is not null && stencil.Width > pitchX + 1e-9) || (landY is not null && stencil.Height > pitchY + 1e-9))
        {
            issues.Error(path, $"The stencil's openings ({stencil.Width} x {stencil.Height}) are wider than their pitch ({PackageReader.F(pitchX)} x {PackageReader.F(pitchY)}): neighbouring openings would run together.");
            return openings;
        }

        Rect2 extent = Rect2.Bounding([.. lands.Select(i => pads[i].Centre)]);
        double scaleX = landX is double lx ? pitchX / lx : 1, scaleY = landY is double ly ? pitchY / ly : 1;
        double radius = (stencil.CornerRatio ?? 0) * Math.Min(stencil.Width, stencil.Height);
        foreach (int i in lands)
        {
            Vec2 c = pads[i].Centre;
            var at = new Vec2(Snap.Clean(extent.Centre.X + ((c.X - extent.Centre.X) * scaleX)), Snap.Clean(extent.Centre.Y + ((c.Y - extent.Centre.Y) * scaleY)));
            openings.Add(new FootprintPolygon(FootprintLayer.TopPaste, RoundedRect(at, stencil.Width, stencil.Height, radius)));
            pads[i] = pads[i] with { PasteEnabled = false, PasteExpansion = null };
        }

        return openings;
    }

    /// <summary>
    /// A solder-mask-defined pad whose opening has a shape of its own (EPC's PQFN lands: a comb-shaped
    /// opening over a plain copper bar; request 20261214-1010). As for <see cref="MaskDefined"/>, the
    /// pad's own opening is closed and the outline, turned with the pad, is drawn on the top solder
    /// mask; the paste covers the opening as drawn.
    /// </summary>
    private static (Pad Pad, IReadOnlyList<FootprintGraphic> Openings) MaskOutlined(Pad pad, IReadOnlyList<Vec2> outline, bool paste)
    {
        double close = -Math.Ceiling(Math.Max(pad.Width, pad.Height) * 50) / 100;
        var turn = Rotation.FromDegrees(pad.Rotation);
        IReadOnlyList<Vec2> placed = [.. outline.Select(c => pad.Centre + turn.Apply(c))];
        var openings = new List<FootprintGraphic> { new FootprintPolygon(FootprintLayer.TopSolderMask, placed) };
        if (paste)
        {
            openings.Add(new FootprintPolygon(FootprintLayer.TopPaste, placed));
        }

        return (pad with { SolderMaskExpansion = close, PasteEnabled = false, PasteExpansion = null }, openings);
    }

    /// <summary>
    /// Thermal vias: a plated through-hole pad at each, numbered as the exposed pad it sits in (or
    /// as the via says), with no paste of its own.
    /// </summary>
    private static IEnumerable<Pad> Vias(ManufacturerLandPattern mfr, IReadOnlyList<Pad> pads, Vec2 offset, IssueList issues, string path)
    {
        var vias = mfr.Vias ?? [];
        for (int i = 0; i < vias.Count; i++)
        {
            ViaDefinition v = vias[i];
            if (v.Drill <= 0)
            {
                continue;
            }

            var centre = new Vec2(v.X + offset.X, v.Y + offset.Y);
            string? number = v.Number ?? pads.FirstOrDefault(p => p.Role == PadRole.ExposedPad && p.Bounds.Contains(centre))?.Designator;
            if (number is null)
            {
                issues.Error($"{path}.vias[{i}]", FormattableString.Invariant($"The via at ({v.X}, {v.Y}) is not in an exposed pad: give its number."));
                continue;
            }

            double diameter = v.Diameter ?? (v.Drill + 0.3);
            yield return new Pad(number, new Vec2(Snap.Clean(centre.X), Snap.Clean(centre.Y)), Snap.Clean(diameter), Snap.Clean(diameter), PadShape.Circle)
            {
                Drill = new PadDrill(v.Drill),
                Role = PadRole.ExposedPad,
                PasteEnabled = false,
            };
        }
    }

    /// <summary>A uniform pad: pin 1 in its own shape if one is given, with the uniform hole if there is one.</summary>
    private static Pad Uniform(PackageGeometry package, string designator, Vec2 centre, double width, double height, PadShape shape, ManufacturerLandPattern mfr, FootprintStyle style)
    {
        PadShapeName? name = designator == package.Pin1Designator && mfr.Pin1Shape is PadShapeName p1 ? p1 : mfr.Shape;
        PadShape s = name is PadShapeName n ? ToShape(n) : shape;
        Pad styled = StyledPad(designator, centre, width, height, style, s, mfr.CornerRatio);
        Pad pad = styled with
        {
            Drill = mfr.Drill is double d && d > 0 ? new PadDrill(d) : null,
            SolderMaskExpansion = mfr.MaskExpansion ?? styled.SolderMaskExpansion,
            PasteExpansion = mfr.PasteExpansion ?? styled.PasteExpansion,
        };
        return name switch { PadShapeName.DShaped => DShaped(pad), PadShapeName.Octagon => Octagonal(pad), _ => pad };
    }

    /// <summary>
    /// A D-shaped land, as Skyworks draws its QFN lands (Si5332 Fig 8.2): square at the outer end
    /// and rounded across the inner end, the end of its longer side toward the body centre. The
    /// round is a half circle across the shorter side, in 16 straight steps; the pad becomes a
    /// custom-shape pad of the same extent and rotation.
    /// </summary>
    public static Pad DShaped(Pad pad)
    {
        ArgumentNullException.ThrowIfNull(pad);
        bool alongX = pad.Width >= pad.Height;
        double half = (alongX ? pad.Width : pad.Height) / 2, r = (alongX ? pad.Height : pad.Width) / 2;
        Vec2 inward = Rotation.FromDegrees(-pad.Rotation).Apply(new Vec2(-pad.Centre.X, -pad.Centre.Y));
        bool positive = (alongX ? inward.X : inward.Y) >= 0;

        // Anticlockwise in (u along the long side toward the inner end, v across); each mapping
        // to x, y below is a turn, so the winding holds.
        const int steps = 16;
        var uv = new List<(double U, double V)> { (-half, -r) };
        for (int k = 0; k <= steps; k++)
        {
            double a = (-Math.PI / 2) + (Math.PI * k / steps);
            uv.Add((half - r + (r * Math.Cos(a)), r * Math.Sin(a)));
        }

        uv.Add((-half, r));
        Vec2 Map((double U, double V) p) => (alongX, positive) switch
        {
            (true, true) => new Vec2(p.U, p.V),
            (true, false) => new Vec2(-p.U, -p.V),
            (false, true) => new Vec2(-p.V, p.U),
            _ => new Vec2(p.V, -p.U),
        };
        return pad with
        {
            Shape = PadShape.Polygon,
            Outline = [.. uv.Select(Map).Select(p => new Vec2(Snap.Clean(p.X), Snap.Clean(p.Y)))],
        };
    }

    /// <summary>
    /// An octagonal land, as EPC draws some bump lands (230 µm octagons, library part 1473; request
    /// 20261214-1000): flats across its width and height and 45° corners, each corner cut back
    /// along both sides by the shorter side ÷ (2 + √2), so a square pad is a regular octagon. The pad
    /// becomes a custom-shape pad of the same extent and rotation. Altium's own octagonal pad shape is
    /// not used: how far it cuts its corners is not documented (AltiumSharp's renderer assumes a
    /// third of the half-size, which is not a regular octagon), and the drawing's octagon is regular.
    /// </summary>
    public static Pad Octagonal(Pad pad)
    {
        ArgumentNullException.ThrowIfNull(pad);
        double hx = pad.Width / 2, hy = pad.Height / 2, cut = Math.Min(pad.Width, pad.Height) / (2 + Math.Sqrt(2));
        Vec2[] corners =
        [
            new(hx - cut, -hy), new(hx, -hy + cut), new(hx, hy - cut), new(hx - cut, hy),
            new(-hx + cut, hy), new(-hx, hy - cut), new(-hx, -hy + cut), new(-hx + cut, -hy),
        ];
        return pad with { Shape = PadShape.Polygon, Outline = [.. corners.Select(p => new Vec2(Snap.Clean(p.X), Snap.Clean(p.Y)))] };
    }

    /// <summary>
    /// A rectangular manufacturer pad's outline with its corners shaped, relative to its centre in
    /// its own frame (request 20261217-0400 item 9: Skyworks SKYA21003's exposed pad, R0.20 pin-1
    /// notch). A chamfer cuts straight across, its legs size along X and sizeY (default size) along
    /// Y; a round corner is an arc of radius size; a notch a quarter circle of radius size centred
    /// on the corner, cut out. Arcs are drawn as 8 chords a quarter (0.2 mm off by under 0.001 mm).
    /// Null, with errors at <paramref name="path"/>, where the corners don't fit the pad.
    /// </summary>
    internal static List<double[]>? CornerOutline(ManufacturerPad mp, IReadOnlyList<CornerDefinition> corners, string path, IssueList issues)
    {
        return CornerOutlineCore(mp, corners, path, issues);
    }

    /// <summary>
    /// An IPC land shaped by its terminal's or exposed pad's corners (corners[].land; Nexperia
    /// SOT1255-2's triangular pads, request 20261222-0000): the same legs at the land's corners,
    /// all scaled down together where the land is too small to take them. A pad with no such
    /// corners, or not a plain unturned rectangle, is returned as it is.
    /// </summary>
    internal static Pad ShapedLand(Pad pad, IReadOnlyList<CornerDefinition> corners)
    {
        if (corners.Count == 0 || pad.Outline is not null || pad.Drill is not null || Math.Abs(pad.Rotation) > 1e-9 || !(pad.Width > 1e-6) || !(pad.Height > 1e-6))
        {
            return pad;
        }

        double w = pad.Width, h = pad.Height, small = Math.Min(w, h), scale = 1;
        double Leg(PadCorner corner, bool alongX) => corners.FirstOrDefault(c => c.Corner == corner) is { } c ? (alongX ? c.Size : c.SizeY ?? c.Size) : 0;
        void Fit(double room, double need)
        {
            if (need > 1e-9)
            {
                scale = Math.Min(scale, room / need);
            }
        }

        foreach (CornerDefinition c in corners)
        {
            Fit(c.Shape == CornerShape.Round ? small / 2 : c.SizeY is null ? small : w, c.Size);
            Fit(h, c.SizeY ?? 0);
        }

        Fit(w, Leg(PadCorner.TopLeft, true) + Leg(PadCorner.TopRight, true));
        Fit(w, Leg(PadCorner.BottomLeft, true) + Leg(PadCorner.BottomRight, true));
        Fit(h, Leg(PadCorner.TopLeft, false) + Leg(PadCorner.BottomLeft, false));
        Fit(h, Leg(PadCorner.TopRight, false) + Leg(PadCorner.BottomRight, false));

        // Just short of a corner meeting its neighbour, which would leave a side of no length.
        scale = scale < 1 - 1e-9 ? scale * 0.999 : 1;
        List<CornerDefinition> fitted = [.. corners.Select(c => new CornerDefinition { Corner = c.Corner, Shape = c.Shape, Size = Math.Round(c.Size * scale, 6), SizeY = c.SizeY is double y ? Math.Round(y * scale, 6) : null })];
        if (CornerOutlineCore(new ManufacturerPad { Width = w, Height = h }, fitted, "", new IssueList()) is not { } outline)
        {
            return pad;
        }

        return pad with { Shape = PadShape.Polygon, Outline = [.. outline.Select(p => new Vec2(p[0], p[1]))] };
    }

    private static List<double[]>? CornerOutlineCore(ManufacturerPad mp, IReadOnlyList<CornerDefinition> corners, string path, IssueList issues)
    {
        bool ok = true;
        if (mp.Shape is not (null or PadShapeName.Rect) || mp.Outline is not null || mp.Drill is not null || !(mp.Width > 0) || !(mp.Height > 0))
        {
            issues.Error($"{path}.corners", "Shaped corners are for a rectangular surface-mount pad with its width and height (no shape other than rect, no outline, no drill).");
            return null;
        }

        double w = mp.Width, h = mp.Height, small = Math.Min(w, h);
        var byCorner = new Dictionary<PadCorner, CornerDefinition>();
        for (int i = 0; i < corners.Count; i++)
        {
            CornerDefinition c = corners[i];
            double legY = c.SizeY ?? c.Size;
            double limit = c.Shape == CornerShape.Round ? small / 2 : small;
            if (!byCorner.TryAdd(c.Corner, c))
            {
                issues.Error($"{path}.corners[{i}].corner", "Each corner is shaped once.");
                ok = false;
            }
            else if (!double.IsFinite(c.Size) || c.Size <= 0 || c.Size > limit + 1e-9 || (c.SizeY is not null && (c.Shape != CornerShape.Chamfer || !double.IsFinite(legY) || legY <= 0 || c.Size > w + 1e-9 || legY > h + 1e-9)))
            {
                issues.Error($"{path}.corners[{i}].size", c.Shape == CornerShape.Round
                    ? "A round corner's radius must be greater than zero and at most half the pad's smaller side."
                    : "The corner's size must be greater than zero and at most the pad's smaller side (sizeY is a chamfer's leg along Y, at most the height).");
                ok = false;
            }
        }

        // Two shaped corners on one side must leave some of it straight.
        double Reach(PadCorner corner, bool alongX) => byCorner.TryGetValue(corner, out CornerDefinition? c) ? (alongX ? c.Size : c.SizeY ?? c.Size) : 0;
        if (ok && (Reach(PadCorner.TopLeft, true) + Reach(PadCorner.TopRight, true) > w + 1e-9 || Reach(PadCorner.BottomLeft, true) + Reach(PadCorner.BottomRight, true) > w + 1e-9
            || Reach(PadCorner.TopLeft, false) + Reach(PadCorner.BottomLeft, false) > h + 1e-9 || Reach(PadCorner.TopRight, false) + Reach(PadCorner.BottomRight, false) > h + 1e-9))
        {
            issues.Error($"{path}.corners", "Two shaped corners on one side of the pad overlap.");
            ok = false;
        }

        if (!ok)
        {
            return null;
        }

        // Counter-clockwise from the top right; each corner's neighbours give the sides it joins.
        (PadCorner Corner, Vec2 At)[] order =
        [
            (PadCorner.TopRight, new Vec2(w / 2, h / 2)), (PadCorner.TopLeft, new Vec2(-w / 2, h / 2)),
            (PadCorner.BottomLeft, new Vec2(-w / 2, -h / 2)), (PadCorner.BottomRight, new Vec2(w / 2, -h / 2)),
        ];
        const int Chords = 8;
        var points = new List<double[]>();
        void Add(Vec2 v) => points.Add([Math.Round(v.X, 6), Math.Round(v.Y, 6)]);
        for (int k = 0; k < order.Length; k++)
        {
            (PadCorner corner, Vec2 at) = order[k];
            Vec2 previous = order[(k + 3) % 4].At, next = order[(k + 1) % 4].At;
            Vec2 back = Unit(previous - at), on = Unit(next - at);
            if (!byCorner.TryGetValue(corner, out CornerDefinition? c))
            {
                Add(at);
                continue;
            }

            // A leg along a horizontal side is size; along a vertical one sizeY (default size).
            double LegAlong(Vec2 dir) => Math.Abs(dir.X) > 0.5 ? c.Size : c.SizeY ?? c.Size;
            switch (c.Shape)
            {
                case CornerShape.Chamfer:
                    Add(at + (back * LegAlong(back)));
                    Add(at + (on * LegAlong(on)));
                    break;
                case CornerShape.Round:
                {
                    Vec2 centre = at + (back * c.Size) + (on * c.Size);
                    for (int i = 0; i <= Chords; i++)
                    {
                        double t = Math.PI / 2 * i / Chords;
                        Add(centre - (on * (c.Size * Math.Cos(t))) - (back * (c.Size * Math.Sin(t))));
                    }

                    break;
                }

                default:
                    for (int i = 0; i <= Chords; i++)
                    {
                        double t = Math.PI / 2 * i / Chords;
                        Add(at + (back * (c.Size * Math.Cos(t))) + (on * (c.Size * Math.Sin(t))));
                    }

                    break;
            }
        }

        static Vec2 Unit(Vec2 v)
        {
            double length = Math.Sqrt((v.X * v.X) + (v.Y * v.Y));
            return new Vec2(v.X / length, v.Y / length);
        }

        return points;
    }

    /// <summary>The model pad shape for a definition shape name.</summary>
    public static PadShape ToShape(PadShapeName name) => name switch
    {
        PadShapeName.Rect => PadShape.Rectangle,
        PadShapeName.RoundRect => PadShape.RoundedRectangle,
        PadShapeName.Obround => PadShape.Obround,
        PadShapeName.Polygon => PadShape.Polygon,
        PadShapeName.DShaped => PadShape.Rectangle, // then outlined by DShaped
        PadShapeName.Octagon => PadShape.Rectangle, // then outlined by Octagonal
        _ => PadShape.Circle,
    };
}
