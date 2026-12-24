using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Packages;

namespace OriginalCircuit.Eda.ComponentGenerator.Validation;

/// <summary>
/// Checks a parsed definition against what its requested outputs need. Each output is checked on
/// its own: a symbol needs pins and nothing about the package; a footprint needs the package and
/// orientation and nothing about the pins.
/// </summary>
public static class DefinitionValidator
{
    /// <summary>The most pins a definition may have.</summary>
    public const int MaxPins = 4096;

    /// <summary>The most corners a polygon pad's outline may have.</summary>
    public const int MaxOutlinePoints = 256;

    /// <summary>The longest text value accepted (names, descriptions).</summary>
    public const int MaxTextLength = 512;

    /// <summary>Checks the definition, reporting to <paramref name="issues"/>.</summary>
    public static void Validate(ComponentDefinition definition, IssueList issues)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(issues);

        if (definition.SchemaVersion != ComponentDefinition.CurrentSchemaVersion)
        {
            issues.Error("schemaVersion", $"Unsupported schema version '{definition.SchemaVersion}'. This generator reads \"{ComponentDefinition.CurrentSchemaVersion}\".");
        }

        if (definition.Outputs.Count == 0)
        {
            issues.Error("outputs", "Ask for at least one output: \"schlib\", \"pcblib\" or \"step\".");
        }
        else if (definition.Outputs.Distinct().Count() != definition.Outputs.Count)
        {
            issues.Warning("outputs", "An output is listed more than once.");
        }

        CheckText(definition.Part.Manufacturer, "part.manufacturer", issues);
        CheckText(definition.Part.PartNumber, "part.partNumber", issues);
        CheckText(definition.Part.Description, "part.description", issues);
        CheckText(definition.Part.Category, "part.category", issues);
        CheckText(definition.Part.Datasheet, "part.datasheet", issues);
        foreach ((string key, string value) in definition.Part.Parameters ?? [])
        {
            CheckText(key, $"part.parameters.{key}", issues);
            CheckText(value, $"part.parameters.{key}", issues);
        }

        bool footprint = definition.Wants(OutputKind.PcbLib);
        bool step = definition.Wants(OutputKind.Step);
        if (footprint || step)
        {
            ValidatePackage(definition, footprint, issues);
        }

        if (definition.Wants(OutputKind.SchLib))
        {
            ValidatePins(definition, issues);
        }
    }

    /// <summary>The longest pad designator a pinout may give.</summary>
    public const int MaxPadDesignatorLength = 6;

    /// <summary>
    /// A pinout names pads by lead position: keys are pad numbers, values short designators of
    /// letters and digits (they also go into the footprint name). Whether each key is a pad of
    /// the package is checked once the footprints are built.
    /// </summary>
    private static void CheckPinout(Dictionary<string, string>? pinout, IssueList issues)
    {
        if (pinout is null)
        {
            return;
        }

        if (pinout.Count == 0 || pinout.Count > MaxPins)
        {
            issues.Error("package.pinout", pinout.Count == 0 ? "Give each pad's designator by its position, or leave pinout out." : $"At most {MaxPins} pads are supported.");
            return;
        }

        foreach ((string position, string designator) in pinout)
        {
            string path = $"package.pinout.{position}";
            CheckText(position, path, issues);
            if (string.IsNullOrWhiteSpace(position) || position.Length > MaxPadDesignatorLength * 2)
            {
                issues.Error("package.pinout", $"'{position}' is not a pad position: give the pad numbers the family uses (\"1\", \"2\", …).");
            }
            else if (designator is null || designator.Length is 0 or > MaxPadDesignatorLength || !designator.All(char.IsAsciiLetterOrDigit))
            {
                issues.Error(path, $"A pad designator is 1 to {MaxPadDesignatorLength} letters or digits (\"G\", \"D1\", \"K\").");
            }
        }
    }

    private static void ValidatePackage(ComponentDefinition definition, bool footprint, IssueList issues)
    {
        if (definition.Package is not PackageDefinition package)
        {
            issues.Error("package", "A footprint or STEP model needs the package: its family and dimensions.");
            return;
        }

        CheckText(package.Name, "package.name", issues);
        CheckText(package.Code, "package.code", issues);
        CheckText(package.FootprintName, "package.footprintName", issues);
        CheckText(package.Description, "package.description", issues);
        if (package.Description is { } words && (words.Length > 64 || string.IsNullOrWhiteSpace(words)))
        {
            issues.Error("package.description", "The description's words are 1 to 64 characters, not blank.");
        }

        CheckPinout(package.Pinout, issues);
        if (package.Body?.Model is string model)
        {
            CheckText(model, "package.body.model", issues);
            if (string.IsNullOrWhiteSpace(model))
            {
                issues.Error("package.body.model", "Give the STEP file's path, relative to the definition, or leave model out.");
            }
            else if (!model.Trim().EndsWith(".step", StringComparison.OrdinalIgnoreCase) && !model.Trim().EndsWith(".stp", StringComparison.OrdinalIgnoreCase))
            {
                issues.Error("package.body.model", "The body model must be a STEP file (.step or .stp).");
            }
        }

        PackageFamily? family = PackageFamilies.Find(package.Family);
        if (family is null)
        {
            issues.Error("package.family", string.IsNullOrEmpty(package.Family)
                ? $"Missing package family. Families: {string.Join(", ", PackageFamilies.All.Select(f => f.Id))}."
                : $"Unknown package family '{package.Family}'. Families: {string.Join(", ", PackageFamilies.All.Select(f => f.Id))}.");
            return;
        }

        foreach ((string key, Dimension d) in package.Dims)
        {
            foreach (double? v in new[] { d.GivenMin, d.GivenNom, d.GivenMax })
            {
                if (v is double x && (!double.IsFinite(x) || Math.Abs(x) > 1000))
                {
                    issues.Error($"package.dims.{key}", "Dimensions are in millimetres and must be finite and below 1000.");
                    break;
                }
            }
        }

        if (footprint && (definition.Orientation is null || (definition.Orientation.Pin1 is null && definition.Orientation.Rotation is null)))
        {
            // Reported fully by the orientation resolver; a plain check here keeps validate-only calls complete.
            issues.Error("orientation", family.Pin1OnSide(package)
                ? "A footprint needs orientation.pin1: \"left\", \"right\", \"top\" or \"bottom\", where pin 1 sits with the part in its tape or tray."
                : "A footprint needs orientation.pin1: \"top-left\", \"top-right\", \"bottom-left\" or \"bottom-right\", where pin 1 sits with the part in its tape or tray.");
        }

        if (footprint && definition.LandPatterns?.Manufacturer is ManufacturerLandPattern mfr)
        {
            ValidateManufacturerPattern(mfr, issues);
            ValidateFeet(family, mfr, issues);
        }

        if (footprint && family.ManufacturerOnly is string reason && !family.HasHouseLandPattern && definition.LandPatterns?.Manufacturer is null)
        {
            issues.Error("landPatterns.manufacturer", $"A {family.Id} footprint is the manufacturer's land pattern only ({reason}): give landPatterns.manufacturer.");
        }

        if (!footprint && definition.LandPatterns is not null)
        {
            issues.Info("landPatterns", "Land patterns are ignored: no footprint was asked for.");
        }
    }

    /// <summary>Every number of the manufacturer's land pattern is finite and within the same bound as a dimension.</summary>
    private static void ValidateManufacturerPattern(ManufacturerLandPattern mfr, IssueList issues)
    {
        const string path = "landPatterns.manufacturer";
        CheckNumbers(issues, path, ("padLength", mfr.PadLength), ("padWidth", mfr.PadWidth), ("rowSpacing", mfr.RowSpacing), ("rowSpacingY", mfr.RowSpacingY),
            ("cornerRatio", mfr.CornerRatio), ("rotation", mfr.Rotation), ("drill", mfr.Drill), ("offsetX", mfr.OffsetX), ("offsetY", mfr.OffsetY), ("maskExpansion", mfr.MaskExpansion), ("pasteExpansion", mfr.PasteExpansion));
        if (mfr.Pads is { Count: > MaxPins } || mfr.PasteApertures is { Count: > MaxPins } || mfr.Vias is { Count: > MaxPins })
        {
            issues.Error(path, $"At most {MaxPins} pads, {MaxPins} paste apertures and {MaxPins} vias are supported.");
            return;
        }

        for (int i = 0; i < (mfr.Pads?.Count ?? 0); i++)
        {
            ManufacturerPad p = mfr.Pads![i];
            string pp = $"{path}.pads[{i}]";
            CheckNumbers(issues, pp, ("x", p.X), ("y", p.Y), ("width", p.Width), ("height", p.Height), ("cornerRatio", p.CornerRatio),
                ("rotation", p.Rotation), ("drill", p.Drill), ("pasteExpansion", p.PasteExpansion), ("maskExpansion", p.MaskExpansion),
                ("maskWidth", p.MaskWidth), ("maskHeight", p.MaskHeight), ("lead", p.Lead));
            if (p.Lead is double lead && (!(lead > 0) || lead > 20 || p.Drill is null))
            {
                // The lead a through-hole level sizes the hole from (request 20261222-0330 item 1).
                issues.Error($"{pp}.lead", "A pad's lead is the lead through its plated hole: give it with drill, over zero and at most 20 mm.");
            }

            if (p.Side == PadSide.Bottom && p.Drill is not null)
            {
                issues.Error($"{pp}.side", "A pad with a hole is on both sides of the board: side is for a surface pad. Leave out side, or drill.");
            }

            if (p.MaskWidth is null != p.MaskHeight is null)
            {
                issues.Error($"{pp}.{(p.MaskWidth is null ? "maskWidth" : "maskHeight")}", "Give both maskWidth and maskHeight for a solder-mask-defined pad.");
            }
            else if (p.MaskWidth is double mw && p.MaskHeight is double mh)
            {
                if (mw <= 0 || mh <= 0 || mw > p.Width + 1e-9 || mh > p.Height + 1e-9)
                {
                    issues.Error($"{pp}.maskWidth", $"The solder mask opening ({mw} x {mh}) must be greater than zero and no larger than the pad ({p.Width} x {p.Height}); a larger opening is a maskExpansion.");
                }

                if (p.MaskExpansion is not null)
                {
                    issues.Error($"{pp}.maskExpansion", "Give either maskExpansion or the opening's size (maskWidth, maskHeight), not both.");
                }

                if (p.Drill is not null)
                {
                    issues.Error($"{pp}.drill", "A solder-mask-defined pad is a surface pad: it can't have a hole.");
                }
            }

            if (p.Numbers is { } many)
            {
                if (many.Count is < 2 or > MaxPins || many.Any(string.IsNullOrWhiteSpace) || many.Distinct(StringComparer.Ordinal).Count() != many.Count)
                {
                    issues.Error($"{pp}.numbers", "numbers gives one land several pad numbers: two or more, none empty or repeated.");
                }
                else if (p.Number.Length > 0 && p.Number != many[0])
                {
                    issues.Error($"{pp}.number", "Give the land's numbers in numbers, or one number in number, not both.");
                }
            }

            ValidatePolygonPad(p, pp, issues);
            ValidateMaskOutline(p, pp, issues);
        }

        if (mfr.Pads?.Sum(p => p.MaskOutline?.Count ?? 0) > MaxOutlinePoints * 16)
        {
            issues.Error($"{path}.pads", $"At most {MaxOutlinePoints * 16} mask outline corners are supported across all pads.");
        }

        if (mfr.Pads?.Sum(p => p.Outline?.Count ?? 0) > MaxOutlinePoints * 16)
        {
            issues.Error($"{path}.pads", $"At most {MaxOutlinePoints * 16} outline corners are supported across all pads.");
        }

        foreach ((string name, PadShapeName? shape) in new[] { ("shape", mfr.Shape), ("pin1Shape", mfr.Pin1Shape) })
        {
            if (shape == PadShapeName.Polygon)
            {
                issues.Error($"{path}.{name}", "A polygon is the shape of one pad with its own outline: give it as pads[i].shape with pads[i].outline.");
            }
        }

        for (int i = 0; i < (mfr.Vias?.Count ?? 0); i++)
        {
            ViaDefinition v = mfr.Vias![i];
            string vp = $"{path}.vias[{i}]";
            CheckNumbers(issues, vp, ("x", v.X), ("y", v.Y), ("drill", v.Drill), ("diameter", v.Diameter));
            if (v.Drill <= 0)
            {
                issues.Error($"{vp}.drill", "A via needs a drill greater than zero.");
            }
            else if (v.Diameter is double dia && dia <= v.Drill)
            {
                issues.Error($"{vp}.diameter", $"The via's diameter ({dia}) must be larger than its drill ({v.Drill}).");
            }
        }

        if (mfr.BallStencil is { } stencil)
        {
            string sp = $"{path}.ballStencil";
            CheckNumbers(issues, sp, ("width", stencil.Width), ("height", stencil.Height), ("cornerRatio", stencil.CornerRatio), ("pitchX", stencil.PitchX), ("pitchY", stencil.PitchY));
            foreach ((string name, double size) in new[] { ("width", stencil.Width), ("height", stencil.Height) }.Where(s => !(s.Item2 > 0)))
            {
                issues.Error($"{sp}.{name}", "A stencil opening's size must be greater than zero.");
            }

            foreach ((string name, double? pitch) in new[] { ("pitchX", stencil.PitchX), ("pitchY", stencil.PitchY) }.Where(s => s.Item2 is double v && !(v > 0)))
            {
                issues.Error($"{sp}.{name}", "The stencil's pitch must be greater than zero.");
            }

            if (stencil.CornerRatio is double ratio && !(ratio >= 0 && ratio <= 0.5))
            {
                issues.Error($"{sp}.cornerRatio", "The corner ratio must lie between 0 and 0.5 (a fraction of the shorter side).");
            }
        }

        for (int i = 0; i < (mfr.PasteApertures?.Count ?? 0); i++)
        {
            PasteApertureDefinition a = mfr.PasteApertures![i];
            CheckNumbers(issues, $"{path}.pasteApertures[{i}]", ("x", a.X), ("y", a.Y), ("width", a.Width), ("height", a.Height));
            if (a.Outline is not null)
            {
                ValidateApertureOutline(a, $"{path}.pasteApertures[{i}]", issues);
                continue;
            }

            foreach ((string name, double size) in new[] { ("width", a.Width), ("height", a.Height) }.Where(s => !(s.Item2 > 0)))
            {
                issues.Error($"{path}.pasteApertures[{i}].{name}", "A paste aperture's size must be greater than zero.");
            }

            if (a.CornerRatio is double ratio && !(ratio >= 0 && ratio <= 0.5))
            {
                issues.Error($"{path}.pasteApertures[{i}].cornerRatio", "The corner ratio must lie between 0 and 0.5 (a fraction of the shorter side).");
            }
        }

        if (mfr.PasteApertures?.Sum(a => a.Outline?.Count ?? 0) > MaxOutlinePoints * 16)
        {
            issues.Error($"{path}.pasteApertures", $"At most {MaxOutlinePoints * 16} outline corners are supported across all paste apertures.");
        }

        if (mfr.MaskOpenings is { Count: > MaxPins })
        {
            issues.Error($"{path}.maskOpenings", $"At most {MaxPins} mask openings are supported.");
            return;
        }

        for (int i = 0; i < (mfr.MaskOpenings?.Count ?? 0); i++)
        {
            MaskOpeningDefinition m = mfr.MaskOpenings![i];
            CheckNumbers(issues, $"{path}.maskOpenings[{i}]", ("x", m.X), ("y", m.Y), ("width", m.Width), ("height", m.Height));
            foreach ((string name, double size) in new[] { ("width", m.Width), ("height", m.Height) }.Where(s => !(s.Item2 > 0)))
            {
                issues.Error($"{path}.maskOpenings[{i}].{name}", "A mask opening's size must be greater than zero.");
            }

            if (m.CornerRatio is double ratio && !(ratio >= 0 && ratio <= 0.5))
            {
                issues.Error($"{path}.maskOpenings[{i}].cornerRatio", "The corner ratio must lie between 0 and 0.5 (a fraction of the shorter side).");
            }
        }
    }

    /// <summary>
    /// The feet given for a custom part's pads (request 20261223-0405): each whole and in
    /// millimetres, on a plain surface pad, and the maker's pad sizes given for all of them or none.
    /// </summary>
    private static void ValidateFeet(PackageFamily family, ManufacturerLandPattern mfr, IssueList issues)
    {
        const string path = "landPatterns.manufacturer";
        List<ManufacturerPad> pads = mfr.Pads ?? [];
        if (pads.All(p => p.Foot is null))
        {
            return;
        }

        if (mfr.Rotation is double turned && turned != 0)
        {
            issues.Error($"{path}.rotation", "Feet are given in IPC zero orientation: turn the drawing's positions yourself and leave rotation out.");
        }

        for (int i = 0; i < pads.Count; i++)
        {
            if (pads[i].Foot is not { } foot)
            {
                continue;
            }

            ManufacturerPad p = pads[i];
            string pp = $"{path}.pads[{i}]", fp = $"{pp}.foot";
            if (family.Id != "custom")
            {
                issues.Error(fp, $"The {family.Id} family works its lands out from its own dimensions: only custom takes a pad's foot.");
                return;
            }

            if (foot.LeadType is null)
            {
                issues.Error($"{fp}.leadType", "Give how the terminal is formed (gull-wing, butt, ...): it picks the table of solder fillet goals.");
            }

            if (foot.Toe is not (0 or 90 or 180 or 270))
            {
                issues.Error($"{fp}.toe", "Give the direction the foot's toe points: 0 (+X), 90 (+Y), 180 (-X) or 270 (-Y) degrees.");
            }

            foreach ((string name, Dimension? given) in new[] { ("x", foot.X), ("y", foot.Y), ("width", foot.Width), ("length", foot.Length) })
            {
                bool size = name is "width" or "length";
                if (given is not { HasValue: true } d)
                {
                    issues.Error($"{fp}.{name}", size ? $"A foot needs its {name} on the board." : $"A foot needs its place: {name} of its centre, or of its toe end with at \"toe\".");
                    continue;
                }

                CheckNumbers(issues, fp, (name, d.GivenMin), (name, d.GivenNom), (name, d.GivenMax));
                if (size && !(d.Min > 0))
                {
                    issues.Error($"{fp}.{name}", $"A foot's {name} must be greater than zero.");
                }
                else if (d.Min > d.Nominal || d.Nominal > d.Max)
                {
                    issues.Error($"{fp}.{name}", "The limits must be in order: min, nom, max.");
                }
            }

            if (foot.Toe is double toe && (toe is 0 or 180 ? foot.Y : foot.X) is { Spread: > 1e-9 })
            {
                issues.Error($"{fp}.{(toe is 0 or 180 ? "y" : "x")}", "A foot's place takes a tolerance along its toe's direction only: IPC-7351 has none for its place along the row.");
            }

            foreach ((string name, bool given) in new[]
            {
                ("drill", p.Drill is not null), ("slotLength", p.SlotLength is not null), ("lead", p.Lead is not null), ("drillOffset", p.DrillOffset is not null),
                ("rotation", p.Rotation is not (null or 0)), ("corners", p.Corners is { Count: > 0 }), ("outline", p.Outline is not null), ("exposedPad", p.ExposedPad), ("paste", p.Paste == false),
                ("maskWidth", p.MaskWidth is not null || p.MaskHeight is not null), ("maskOutline", p.MaskOutline is not null),
            })
            {
                if (given)
                {
                    issues.Error($"{pp}.{name}", $"A pad with a foot is a plain surface pad, sized from the foot at each IPC level: it takes no {name}.");
                }
            }

            if (p.Width <= 0 != p.Height <= 0)
            {
                issues.Error($"{pp}.{(p.Width <= 0 ? "width" : "height")}", "Give both the maker's pad width and height, or neither with a foot.");
            }
        }

        var feet = pads.Select((p, i) => (Pad: p, Index: i)).Where(p => p.Pad.Foot is not null).ToList();
        if (feet.Any(p => p.Pad.Width > 0) && feet.FirstOrDefault(p => !(p.Pad.Width > 0)) is { Pad: not null } bare)
        {
            issues.Error($"{path}.pads[{bare.Index}].width", "Some feet have the maker's pad size and this one doesn't: give it for every foot (the maker's pattern is then made too), or for none.");
        }
    }

    /// <summary>
    /// A polygon pad's outline: at least three corners, each an [x, y] pair, forming a simple
    /// polygon with area, around the pad's anchor. Altium keeps a custom pad as a 1 mil pad at the
    /// anchor with the outline as a linked copper region, so the anchor must lie inside the copper.
    /// </summary>
    private static void ValidateMaskOutline(ManufacturerPad p, string pp, IssueList issues)
    {
        if (p.MaskOutline is not { } outline)
        {
            return;
        }

        if (outline.Count is < 3 or > MaxOutlinePoints)
        {
            issues.Error($"{pp}.maskOutline", $"A mask outline needs three to {MaxOutlinePoints} corners, each [x, y], relative to the pad's x and y.");
            return;
        }

        List<Vec2>? points = Corners(outline, $"{pp}.maskOutline", issues);
        foreach ((string name, bool given) in new[] { ("maskWidth", p.MaskWidth is not null || p.MaskHeight is not null), ("maskExpansion", p.MaskExpansion is not null), ("drill", p.Drill is not null), ("pasteExpansion", p.PasteExpansion is not null) })
        {
            if (given)
            {
                issues.Error($"{pp}.{name}", name == "pasteExpansion"
                    ? "A pad with a maskOutline takes its paste over the opening as drawn: leave out pasteExpansion, or give the stencil as pasteApertures with paste false."
                    : $"A pad with a maskOutline (a surface pad whose opening is the outline) takes no {name}.");
            }
        }

        if (points is null)
        {
            return;
        }

        if (Math.Abs(Polygon2.SignedArea(points)) < 1e-9 || !Polygon2.IsSimple(points))
        {
            issues.Error($"{pp}.maskOutline", "The mask outline must be a simple polygon with area: its edges may not cross.");
        }
        else if (p.Shape != PadShapeName.Polygon && p.Width > 0 && p.Height > 0
            && points.Any(q => Math.Abs(q.X) > (p.Width / 2) + 1e-9 || Math.Abs(q.Y) > (p.Height / 2) + 1e-9))
        {
            issues.Error($"{pp}.maskOutline", $"The mask outline must lie within the pad's copper ({p.Width} x {p.Height}, centred on its x and y): a solder-mask-defined land's opening is smaller than its copper.");
        }
    }

    /// <summary>
    /// A paste aperture's own shape (request 20261224-0544): a simple polygon in place of its size. Its
    /// x and y are only where it is measured from, so they need not lie inside it, and it may reach
    /// past the copper: a paste-in-hole overprint is larger than its pad on purpose.
    /// </summary>
    private static void ValidateApertureOutline(PasteApertureDefinition a, string path, IssueList issues)
    {
        List<double[]> outline = a.Outline!;
        foreach ((string name, bool given) in new[] { ("width", a.Width != 0), ("height", a.Height != 0), ("cornerRatio", a.CornerRatio is not null) })
        {
            if (given)
            {
                issues.Error($"{path}.{name}", $"A paste aperture's size and shape come from its outline: leave out {name}.");
            }
        }

        if (outline.Count is < 3 or > MaxOutlinePoints)
        {
            issues.Error($"{path}.outline", $"An aperture's outline needs three to {MaxOutlinePoints} corners, each [x, y], relative to its x and y.");
        }
        else if (Corners(outline, $"{path}.outline", issues) is { } points && (!Polygon2.IsSimple(points) || Math.Abs(Polygon2.SignedArea(points)) < 1e-6))
        {
            issues.Error($"{path}.outline", "The outline must be a simple polygon with area: its edges may not cross, touch or double back.");
        }
    }

    /// <summary>An outline's corners as points; null, with an error at each bad one, where any is not a pair of usable numbers.</summary>
    private static List<Vec2>? Corners(List<double[]> outline, string path, IssueList issues)
    {
        int before = issues.All.Count;
        for (int k = 0; k < outline.Count; k++)
        {
            if (outline[k] is { Length: 2 } xy)
            {
                CheckNumbers(issues, $"{path}[{k}]", ("x", xy[0]), ("y", xy[1]));
            }
            else
            {
                issues.Error($"{path}[{k}]", "Each corner is a pair of numbers, [x, y].");
            }
        }

        return issues.All.Count == before ? [.. outline.Select(xy => new Vec2(xy[0], xy[1]))] : null;
    }

    private static void ValidatePolygonPad(ManufacturerPad p, string pp, IssueList issues)
    {
        if (p.Shape != PadShapeName.Polygon)
        {
            if (p.Outline is not null)
            {
                issues.Error($"{pp}.outline", "An outline is only for a pad whose shape is \"polygon\".");
            }

            return;
        }

        if (p.Outline is not { Count: >= 3 } outline)
        {
            issues.Error($"{pp}.outline", "A polygon pad needs its outline: at least three corners, each [x, y], relative to the pad's x and y.");
            return;
        }

        if (outline.Count > MaxOutlinePoints)
        {
            issues.Error($"{pp}.outline", $"At most {MaxOutlinePoints} corners are supported in an outline.");
            return;
        }

        List<Vec2>? points = Corners(outline, $"{pp}.outline", issues);
        if (p.Width != 0 || p.Height != 0)
        {
            issues.Error($"{pp}.width", "A polygon pad's size comes from its outline: leave out width and height.");
        }

        foreach ((string name, bool given) in new[] { ("drill", p.Drill is not null), ("maskWidth", p.MaskWidth is not null || p.MaskHeight is not null), ("maskOutline", p.MaskOutline is not null), ("cornerRatio", p.CornerRatio is not null) })
        {
            if (given)
            {
                issues.Error($"{pp}.{name}", $"A polygon pad is a surface pad whose copper is its outline: it takes no {name}.");
            }
        }

        if (points is null)
        {
            return;
        }

        if (!Polygon2.IsSimple(points) || Math.Abs(Polygon2.SignedArea(points)) < 1e-6)
        {
            issues.Error($"{pp}.outline", "The outline must be a simple polygon with area: its edges may not cross, touch or double back.");
        }
        else if (!Polygon2.ContainsStrictly(points, Vec2.Zero))
        {
            issues.Error($"{pp}.outline", "The pad's x and y must lie inside its outline (Altium anchors a custom pad there): give the outline relative to a point inside the copper.");
        }
    }

    private static void CheckNumbers(IssueList issues, string path, params (string Name, double? Value)[] values)
    {
        foreach ((string name, double? value) in values)
        {
            if (value is double v && (!double.IsFinite(v) || Math.Abs(v) > 1000))
            {
                issues.Error($"{path}.{name}", "Lengths are in millimetres and must be finite and below 1000.");
            }
        }
    }

    private static void ValidatePins(ComponentDefinition definition, IssueList issues)
    {
        if (definition.Pins is not { Count: > 0 } pins)
        {
            issues.Error("pins", "A symbol needs the pins.");
            return;
        }

        if (pins.Count > MaxPins)
        {
            issues.Error("pins", $"At most {MaxPins} pins are supported.");
            return;
        }

        var numbers = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < pins.Count; i++)
        {
            PinDefinition pin = pins[i];
            string path = $"pins[{i}]";
            if (string.IsNullOrWhiteSpace(pin.Number))
            {
                issues.Error($"{path}.number", "A pin needs a number.");
            }
            else if (!numbers.TryAdd(pin.Number, i))
            {
                issues.Error($"{path}.number", $"Pin number '{pin.Number}' is also used by pins[{numbers[pin.Number]}].");
            }

            if (string.IsNullOrWhiteSpace(pin.Name))
            {
                issues.Error($"{path}.name", "A pin needs a name.");
            }

            CheckText(pin.Number, $"{path}.number", issues);
            CheckText(pin.Name, $"{path}.name", issues);
            if (pin.Name is { } named && !OverbarMarkersValid(named))
            {
                issues.Error($"{path}.name", "A backslash marks the character before it as overbarred (N\\R\\S\\T\\): it must follow a character, not a space, another backslash or the start of the name.");
            }

            CheckText(pin.Description, $"{path}.description", issues);
            CheckText(pin.Group, $"{path}.group", issues);
            if (pin.Supplies is { } supplies)
            {
                if (supplies.Count > MaxPins)
                {
                    issues.Error($"{path}.supplies", $"At most {MaxPins} entries are supported.");
                }
                else
                {
                    for (int j = 0; j < supplies.Count; j++)
                    {
                        if (string.IsNullOrWhiteSpace(supplies[j]))
                        {
                            issues.Error($"{path}.supplies[{j}]", "An entry names a group, a pin or a pin pair's stem: it can't be empty.");
                        }

                        CheckText(supplies[j], $"{path}.supplies[{j}]", issues);
                    }
                }
            }

            if (pin.Placement?.GapBefore is int rows && rows is < 0 or > 8)
            {
                issues.Error($"{path}.placement.gapBefore", "Give 0 to 8 blank rows.");
            }

            if (pin.Placement?.Part is int part && part < 1)
            {
                issues.Error($"{path}.placement.part", "Parts are numbered from 1.");
            }
        }
    }

    /// <summary>Whether every Altium overbar marker (a backslash) follows a character it can bar.</summary>
    private static bool OverbarMarkersValid(string name)
    {
        string n = name.Trim();
        for (int i = 0; i < n.Length; i++)
        {
            if (n[i] == '\\' && (i == 0 || n[i - 1] == '\\' || char.IsWhiteSpace(n[i - 1])))
            {
                return false;
            }
        }

        return true;
    }

    private static void CheckText(string? text, string path, IssueList issues)
    {
        if (text is null)
        {
            return;
        }

        if (text.Length > MaxTextLength)
        {
            issues.Error(path, $"Longer than {MaxTextLength} characters.");
        }
        else if (text.Any(c => char.IsControl(c) && c != '\t'))
        {
            issues.Error(path, "Contains control characters.");
        }
    }
}
