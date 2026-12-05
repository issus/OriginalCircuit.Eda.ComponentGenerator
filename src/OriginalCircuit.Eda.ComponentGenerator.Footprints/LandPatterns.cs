using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>The copper of a land pattern: its pads and any separate paste apertures.</summary>
/// <param name="Pads">The pads.</param>
/// <param name="PasteApertures">Paste openings drawn separately from the pads (exposed pad windowpanes).</param>
public sealed record LandPattern(IReadOnlyList<Pad> Pads, IReadOnlyList<FootprintGraphic> PasteApertures);

/// <summary>Builds pads in the package's IPC zero orientation.</summary>
public static class LandPatterns
{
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

    /// <summary>The pads of an IPC density level's land pattern, including exposed pads.</summary>
    public static LandPattern FromIpc(PackageGeometry package, IpcLandPattern pattern, FootprintStyle style, IssueList? issues = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(style);
        var pads = new List<Pad>();
        foreach (RowLand land in pattern.Rows)
        {
            bool alongY = land.Row.Side is PackageSide.Left or PackageSide.Right;
            foreach (Lead lead in land.Row.Leads)
            {
                double width = land.Widths[lead.Designator];
                Vec2 centre = land.Row.TipCentre(lead, land.Centre);
                pads.Add(alongY
                    ? StyledPad(lead.Designator, centre, land.Length, width, style)
                    : StyledPad(lead.Designator, centre, width, land.Length, style));
            }
        }

        var paste = new List<FootprintGraphic>();
        foreach (ExposedPad ep in package.ExposedPads)
        {
            (Pad pad, IReadOnlyList<FootprintGraphic> apertures) = ExposedPadLand(ep, pads, style);
            if (issues is not null && (Math.Abs(pad.Width - ep.Width.Nominal) > 1e-6 || Math.Abs(pad.Height - ep.Height.Nominal) > 1e-6))
            {
                issues.Info("package", FormattableString.Invariant($"{pattern.Variant.Id()}: exposed pad land reduced from {ep.Width.Nominal} x {ep.Height.Nominal} to {pad.Width} x {pad.Height} to keep {style.MinExposedPadSpacing} mm from the lead lands."));
            }

            pads.Add(pad);
            paste.AddRange(apertures);
        }

        return new LandPattern(pads, paste);
    }

    /// <summary>
    /// The land for an exposed pad: its nominal size, reduced where needed to keep the minimum
    /// copper gap to the lead lands (IPC-7351 Table 3-13 note: keep clearance to the thermal tab),
    /// with its paste split into a grid of windowpane apertures when it is large.
    /// </summary>
    public static (Pad Pad, IReadOnlyList<FootprintGraphic> Paste) ExposedPadLand(ExposedPad ep, IReadOnlyList<Pad> leadPads, FootprintStyle style)
    {
        ArgumentNullException.ThrowIfNull(ep);
        ArgumentNullException.ThrowIfNull(leadPads);
        ArgumentNullException.ThrowIfNull(style);
        Rect2 r = Rect2.Centred(ep.Centre, ep.Width.Nominal, ep.Height.Nominal);
        foreach (Pad p in leadPads)
        {
            Rect2 keep = p.Bounds.Inflate(style.MinExposedPadSpacing);
            if (!keep.Overlaps(r))
            {
                continue;
            }

            // Pull the nearest edge of the exposed land back from the lead land.
            double left = keep.Max.X - r.Min.X, right = r.Max.X - keep.Min.X, bottom = keep.Max.Y - r.Min.Y, top = r.Max.Y - keep.Min.Y;
            double min = new[] { left, right, bottom, top }.Min();
            r = min == left ? r with { Min = r.Min with { X = keep.Max.X } }
                : min == right ? r with { Max = r.Max with { X = keep.Min.X } }
                : min == bottom ? r with { Min = r.Min with { Y = keep.Max.Y } }
                : r with { Max = r.Max with { Y = keep.Min.Y } };
        }

        double w = Snap.Down(r.Width, 0.01), h = Snap.Down(r.Height, 0.01);
        var apertures = new List<FootprintGraphic>();
        bool split = w > style.ExposedPadPasteMaxAperture || h > style.ExposedPadPasteMaxAperture;
        Pad pad = StyledPad(ep.Designator, r.Centre, w, h, style, PadShape.Rectangle) with { Role = PadRole.ExposedPad, PasteEnabled = !split };
        if (split)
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

        return (pad, apertures);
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
        if (uniform)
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
                        ? StyledPad(lead.Designator, centre, pl, pw, style, shape, mfr.CornerRatio)
                        : StyledPad(lead.Designator, centre, pw, pl, style, shape, mfr.CornerRatio));
                }
            }
        }

        var explicitPads = mfr.Pads ?? [];
        for (int i = 0; i < explicitPads.Count; i++)
        {
            ManufacturerPad mp = explicitPads[i];
            string p = $"{path}.pads[{i}]";
            if (string.IsNullOrWhiteSpace(mp.Number))
            {
                issues.Error($"{p}.number", "A pad needs a number.");
                continue;
            }

            if (mp.Width <= 0 || mp.Height <= 0)
            {
                issues.Error(p, "A pad needs a width and height greater than zero.");
                continue;
            }

            PadShape padShape = mp.Shape is PadShapeName ps ? ToShape(ps) : mp.ExposedPad ? PadShape.Rectangle : shape ?? style.PadShape;
            Pad pad = StyledPad(mp.Number, new Vec2(mp.X, mp.Y), mp.Width, mp.Height, style, padShape, mp.CornerRatio ?? mfr.CornerRatio) with
            {
                Rotation = mp.Rotation ?? 0,
                Role = mp.ExposedPad ? PadRole.ExposedPad : PadRole.Terminal,
                PasteEnabled = mp.Paste ?? true,
                PasteExpansion = mp.PasteExpansion,
                SolderMaskExpansion = mp.MaskExpansion,
                Drill = mp.Drill is double d && d > 0 ? new PadDrill(d) : null,
            };
            int existing = pads.FindIndex(x => x.Designator == mp.Number);
            if (existing >= 0 && uniform)
            {
                pads[existing] = pad;
            }
            else
            {
                pads.Add(pad);
            }
        }

        if (!uniform && explicitPads.Count == 0)
        {
            issues.Error(path, "The manufacturer land pattern needs either padLength, padWidth and rowSpacing, or explicit pads.");
        }

        var paste = new List<FootprintGraphic>();
        foreach (PasteApertureDefinition a in mfr.PasteApertures ?? [])
        {
            paste.Add(new FootprintPolygon(FootprintLayer.TopPaste, Rect2.Centred(new Vec2(a.X, a.Y), a.Width, a.Height).Corners));
        }

        if (mfr.Rotation is double rot && rot != 0)
        {
            var r = Rotation.FromDegrees(rot);
            pads = pads.Select(p => p.Rotated(r)).ToList();
            paste = paste.Select(g => g.Rotated(r)).ToList();
        }

        // Exposed pads the package defines but the pattern omits are an error to report, not guess.
        var numbers = pads.Select(p => p.Designator).ToHashSet(StringComparer.Ordinal);
        foreach (string missing in package.Designators.Where(d => !numbers.Contains(d)))
        {
            issues.Error(path, $"The manufacturer land pattern has no pad {missing}.");
        }

        return new LandPattern(pads, paste);
    }

    /// <summary>The model pad shape for a definition shape name.</summary>
    public static PadShape ToShape(PadShapeName name) => name switch
    {
        PadShapeName.Rect => PadShape.Rectangle,
        PadShapeName.RoundRect => PadShape.RoundedRectangle,
        PadShapeName.Obround => PadShape.Obround,
        _ => PadShape.Circle,
    };
}
