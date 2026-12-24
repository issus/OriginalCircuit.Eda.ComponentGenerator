using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Footprints;

/// <summary>One generated land pattern variant, with how it was calculated.</summary>
/// <param name="Footprint">The footprint, in the machine frame.</param>
/// <param name="Notes">How the lands were derived (IPC calculation lines or the manufacturer source).</param>
public sealed record FootprintResult(Footprint Footprint, IReadOnlyList<string> Notes)
{
    /// <summary>Whether the pads come from the profile's through-hole rule, the manufacturer giving no pattern.</summary>
    public bool HouseRule { get; init; }
}

/// <summary>
/// Generates a package's footprints: the manufacturer's recommended land pattern when the
/// definition gives one, and the IPC-7351 least, nominal and most density levels, each drawn in
/// IPC zero orientation and then turned so pin 1 sits where the definition says.
/// </summary>
public static class FootprintGenerator
{
    /// <summary>Generates every variant.</summary>
    /// <param name="package">The package geometry.</param>
    /// <param name="baseName">The footprint name before the variant suffix.</param>
    /// <param name="manufacturer">The manufacturer land pattern, if any.</param>
    /// <param name="rotation">The rotation into the machine frame.</param>
    /// <param name="body">The 3D body in IPC zero orientation, attached to every variant, or null.</param>
    /// <param name="profile">The style profile.</param>
    /// <param name="pinout">The names the pads take by position (package.pinout), applied later: pads that end up
    /// with one name are one terminal, so the spacing check lets them meet. Null when the pads keep their numbers.</param>
    /// <param name="issues">Collects problems.</param>
    public static IReadOnlyList<FootprintResult> Generate(PackageGeometry package, string baseName, ManufacturerLandPattern? manufacturer, Rotation rotation, StyleProfile profile, IssueList issues, FootprintBody? body = null, IReadOnlyDictionary<string, string>? pinout = null)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(baseName);
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(issues);
        FootprintStyle style = profile.Footprint;
        IpcDataSet data = IpcDataSet.Get(style.IpcDataSet);
        var results = new List<FootprintResult>();

        // Through-hole density levels from the profile's table (request 20261217-1400): least,
        // nominal and most beside the maker's pattern, as a surface-mount part has them.
        if (package.HoleLead is LeadSection holeLead && Levels(style, issues) is { } levels)
        {
            return ThroughHoleLevels(package, baseName, manufacturer, holeLead, levels, rotation, profile, body, pinout, issues);
        }

        // A custom part's drilled pads with a lead size (pad lead, or package b for all) take the
        // levels too, at the maker's places and shapes (request 20261222-0330 item 1: switches,
        // trimmers and connectors made as custom), and its pads with a foot the IPC-7351 levels
        // (request 20261223-0405).
        if (package.Family == "custom" && manufacturer?.Pads is { } given)
        {
            bool feet = given.Any(p => p.Foot is not null);
            IReadOnlyList<ThroughHoleLevel>? customLevels = given.Any(p => LeveledLead(package, p) is not null) ? Levels(style, issues) : null;
            if (feet || customLevels is not null)
            {
                return CustomLevels(package, baseName, manufacturer, customLevels, feet, rotation, profile, data, body, pinout, issues);
            }
        }

        string? house = null;
        string? maker = null;
        if (manufacturer is null && package.HoleLead is LeadSection lead)
        {
            (manufacturer, house) = HouseThroughHole(package, lead, style, issues);
        }
        else if (manufacturer is not null && package.HoleLead is LeadSection makerLead)
        {
            (manufacturer, maker) = MakerHole(package, makerLead, manufacturer, style, issues);
        }

        if (manufacturer is not null)
        {
            LandPattern lands = SharedLands.Apply(package, LandPatterns.FromManufacturer(package, manufacturer, style, issues));
            if (lands.Pads.Count > 0)
            {
                // The manufacturer gives no courtyard: the profile's, exactly that far from every pad
                // and the body (not moved out to the courtyard grid).
                double excess = style.ManufacturerCourtyard;
                string note = house ?? maker ?? $"Manufacturer land pattern{(manufacturer.Source is { Length: > 0 } s ? $" ({s})" : "")}; courtyard {excess} mm from the pads and body (profile value).";
                results.Add(Assemble(package, baseName, FootprintVariant.Manufacturer, lands, excess, rotation, profile, body, issues, [note]) with { HouseRule = house is not null });
            }
        }
        else if (package.ManufacturerOnly is not null)
        {
            issues.Error("landPatterns.manufacturer", $"This package's footprint is the manufacturer's land pattern only ({package.ManufacturerOnly}): give landPatterns.manufacturer.");
        }

        if (package.ManufacturerOnly is string reason)
        {
            // No IPC density levels for families the standard does not cover.
            if (results.Count > 0)
            {
                results[0] = results[0] with { Notes = [.. results[0].Notes, $"No IPC-7351 density levels: {reason}."] };
            }

            CheckSizes(results, issues);
            CheckClearances(package, results, style, pinout, issues);
            CheckHoles(package, results, rotation, issues);
            return results;
        }

        foreach (FootprintVariant variant in new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost })
        {
            IpcLandPattern pattern = IpcCalculator.Calculate(package, variant, style, data, issues);
            LandPattern lands = LandPatterns.FromIpc(package, pattern, style, issues);
            var notes = pattern.Rows.Select(r => $"{variant.Id()} {r.Row.Side.ToString().ToLowerInvariant()}: {r.Explanation}").ToList();
            lands = SharedLands.Apply(package, WithMechanical(package, variant, lands, style, data, issues, notes));
            notes.AddRange(package.Notes.Select(n => $"{variant.Id()} {n}"));
            if (pattern.Grid is GridLand grid)
            {
                notes.Add($"{variant.Id()} balls: {grid.Explanation}; courtyard excess {pattern.CourtyardExcess} (area arrays: profile value, IPC-7351 gives none)");
            }
            results.Add(Assemble(package, baseName, variant, lands, pattern.CourtyardExcess, rotation, profile, body, issues, notes));
        }

        CheckSizes(results, issues);
        CheckClearances(package, results, style, pinout, issues);
        CheckHoles(package, results, rotation, issues);
        return results;
    }

    /// <summary>
    /// Adds the lands of the package's mechanical rows (an anti-vibration V-chip's dummy terminals)
    /// at this density: the IPC calculation of those rows alone, pads named MP. A dummy land that
    /// comes closer than the profile's pad spacing to a terminal's land (the dummies often sit 0.15
    /// beside the terminal) is merged into it, the terminal's land grown to take it in, as the
    /// makers draw such patterns.
    /// </summary>
    private static LandPattern WithMechanical(PackageGeometry package, FootprintVariant variant, LandPattern lands, FootprintStyle style, IpcDataSet data, IssueList issues, List<string> notes)
    {
        if (package.MechanicalRows.Count == 0)
        {
            return lands;
        }

        PackageGeometry only = package with { Rows = package.MechanicalRows, MechanicalRows = [], ExposedPads = [] };
        IpcLandPattern pattern = IpcCalculator.Calculate(only, variant, style, data, issues);
        LandPattern dummies = LandPatterns.FromIpc(only, pattern, style, issues);
        notes.AddRange(pattern.Rows.Select(r => $"{variant.Id()} {PackageGeometry.MechanicalDesignator} {r.Row.Side.ToString().ToLowerInvariant()}: {r.Explanation}"));

        static double Gap(Rect2 a, Rect2 b) => Math.Max(Math.Max(a.Min.X - b.Max.X, b.Min.X - a.Max.X), Math.Max(a.Min.Y - b.Max.Y, b.Min.Y - a.Max.Y));
        var pads = lands.Pads.ToList();
        var merged = new SortedSet<string>(StringComparer.Ordinal);
        int separate = 0;
        foreach (Pad dummy in dummies.Pads)
        {
            int near = pads.FindIndex(p => p.Role != PadRole.Mechanical && Gap(p.Bounds, dummy.Bounds) < style.MinPadSpacing - 1e-9);
            if (near < 0)
            {
                pads.Add(dummy with { Designator = PackageGeometry.MechanicalDesignator, Role = PadRole.Mechanical });
                separate++;
                continue;
            }

            Rect2 both = Rect2.Bounding([.. pads[near].Bounds.Corners, .. dummy.Bounds.Corners]);
            pads[near] = pads[near] with { Centre = new Vec2(Snap.Clean(both.Centre.X), Snap.Clean(both.Centre.Y)), Width = Snap.Clean(both.Width), Height = Snap.Clean(both.Height) };
            merged.Add(pads[near].Designator);
        }

        if (separate > 0)
        {
            issues.Info("package", FormattableString.Invariant($"{variant.Id()}: {separate} dummy terminal lands, pads {PackageGeometry.MechanicalDesignator} (soldered, connected to nothing)."));
        }

        if (merged.Count > 0)
        {
            issues.Info("package", FormattableString.Invariant($"{variant.Id()}: the dummy terminals' lands come within {style.MinPadSpacing} mm of the lands of pads {string.Join(", ", merged)}, which are grown to take them in."));
        }

        return lands with { Pads = pads };
    }

    /// <summary>
    /// The profile's through-hole density levels, checked: three, least, nominal and most in that
    /// order, with a source and sizes that make holes and pads. Null when the profile has none (an
    /// error, and null, when the table is malformed).
    /// </summary>
    private static IReadOnlyList<ThroughHoleLevel>? Levels(FootprintStyle style, IssueList issues)
    {
        if (style.ThroughHoleLevels is not { } levels)
        {
            return null;
        }

        const string Path = "profile.footprint.throughHoleLevels";
        string[] names = ["least", "nominal", "most"];
        if (levels.Count != 3 || !levels.Select(l => l.Level).SequenceEqual(names, StringComparer.Ordinal))
        {
            issues.Error(Path, "The through-hole levels are three: least, nominal and most, in that order.");
            return null;
        }

        for (int i = 0; i < levels.Count; i++)
        {
            ThroughHoleLevel l = levels[i];
            bool sized = l.HoleAllowance >= 0 && l.HoleAllowance < 5 && l.AnnularRing > 0 && l.AnnularRing < 5 && l.Courtyard >= 0 && l.Courtyard < 5
                && l.MinAnnularRing is not (<= 0 or >= 5) && l.Grid is not (<= 0 or > 1);
            if (!sized || string.IsNullOrWhiteSpace(l.Source))
            {
                issues.Error($"{Path}[{i}]", "A through-hole level needs its source, a hole allowance of at least zero, an annular ring and minimum ring over zero, a courtyard of at least zero (all under 5 mm) and a grid over zero.");
                return null;
            }
        }

        return levels;
    }

    /// <summary>
    /// A through-hole part's land patterns at the profile's density levels (request
    /// 20261217-1400): the maker's pattern when given, named without a suffix, and each level's
    /// holes and pads sized from the lead as the house rule does, with the level's allowance, ring
    /// and courtyard, named -L, -N and -M as a surface-mount part's are.
    /// </summary>
    private static IReadOnlyList<FootprintResult> ThroughHoleLevels(PackageGeometry package, string baseName, ManufacturerLandPattern? manufacturer, LeadSection lead, IReadOnlyList<ThroughHoleLevel> levels, Rotation rotation, StyleProfile profile, FootprintBody? body, IReadOnlyDictionary<string, string>? pinout, IssueList issues)
    {
        FootprintStyle style = profile.Footprint;
        var results = new List<FootprintResult>();
        if (manufacturer is not null)
        {
            (manufacturer, string? maker) = MakerHole(package, lead, manufacturer, style, issues);
            LandPattern lands = SharedLands.Apply(package, LandPatterns.FromManufacturer(package, manufacturer, style, issues));
            if (lands.Pads.Count > 0)
            {
                string note = maker ?? $"Manufacturer land pattern{(manufacturer.Source is { Length: > 0 } s ? $" ({s})" : "")}; courtyard {style.ManufacturerCourtyard} mm from the pads and body (profile value).";
                results.Add(Assemble(package, baseName, FootprintVariant.Manufacturer, lands, style.ManufacturerCourtyard, rotation, profile, body, issues, [note]));
            }
        }

        FootprintVariant[] variants = [FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost];
        for (int i = 0; i < variants.Length; i++)
        {
            ThroughHoleLevel level = levels[i];
            var rule = new HoleRule(level.HoleAllowance, level.AnnularRing, level.MinAnnularRing ?? style.ThroughHoleMinAnnularRing, level.Grid ?? style.ThroughHoleGrid, $"Through-hole {level.Level} level ({level.Source})", level.Courtyard);
            var tried = new IssueList();
            (ManufacturerLandPattern pattern, string note) = HouseThroughHole(package, lead, style, tried, rule);
            if (tried.HasErrors && i > 0)
            {
                // Pads too big for the pitch even narrowed (a 1.27 mm TO-92, a 1.27 × 1.27 header grid;
                // request 20261222-0115): the level takes the least level's holes and pads, keeping
                // its own courtyard, and says so.
                ThroughHoleLevel least = levels[0];
                var fallback = rule with { Allowance = least.HoleAllowance, Ring = least.AnnularRing, MinRing = least.MinAnnularRing ?? style.ThroughHoleMinAnnularRing, Name = $"Through-hole {level.Level} level ({level.Source}), its pads too big for the pitch, with the {least.Level} level's holes and pads" };
                var second = new IssueList();
                (ManufacturerLandPattern p2, string n2) = HouseThroughHole(package, lead, style, second, fallback);
                if (!second.HasErrors)
                {
                    (pattern, note, tried) = (p2, n2, second);
                    tried.Info("landPatterns.manufacturer", $"The {level.Level} level's pads do not fit at this pitch even narrowed: {variants[i].Id()} takes the {least.Level} level's holes and pads, with its own courtyard.");
                }
            }

            foreach (Issue issue in tried.All)
            {
                issues.Add(issue);
            }

            LandPattern lands = SharedLands.Apply(package, LandPatterns.FromManufacturer(package, pattern, style, issues));
            results.Add(Assemble(package, baseName, variants[i], lands, level.Courtyard, rotation, profile, body, issues, [$"{variants[i].Id()} {note}"]));
        }

        CheckSizes(results, issues);
        CheckClearances(package, results, style, pinout, issues);
        CheckHoles(package, results, rotation, issues);
        return results;
    }

    /// <summary>
    /// The lead size a custom pad's hole is levelled from: its own lead, or the package's b (its
    /// largest), for a plated round hole, offset in its pad or not (C&K PTS840's pin-in-paste holes;
    /// request 20261222-0230 item 7). Null for a pad the levels leave as the maker gives it: a surface
    /// pad, a slot or a polygon.
    /// </summary>
    private static double? LeveledLead(PackageGeometry package, ManufacturerPad pad) =>
        pad.Drill is null || pad.SlotLength is not null || pad.Outline is not null ? null
        : pad.Lead ?? package.PinSize?.Max;

    /// <summary>
    /// A custom part's land patterns at the profile's density levels (request 20261222-0330 item 1):
    /// the maker's pattern under the bare name, and for each level the same pads with every levelled
    /// hole the lead plus the level's allowance and its copper the hole plus the level's ring each
    /// side, the pad's elongation (an obround's) kept, both rounded up to the level's grid. Pads
    /// without a lead size stay as the maker gives them. A pad that gives its foot takes the foot's
    /// IPC-7351 land at each level (request 20261223-0405); where the feet have no pad sizes there is
    /// no maker's pattern, and the levels are all there is.
    /// </summary>
    private static IReadOnlyList<FootprintResult> CustomLevels(PackageGeometry package, string baseName, ManufacturerLandPattern manufacturer, IReadOnlyList<ThroughHoleLevel>? levels, bool feet, Rotation rotation, StyleProfile profile, IpcDataSet data, FootprintBody? body, IReadOnlyDictionary<string, string>? pinout, IssueList issues)
    {
        FootprintStyle style = profile.Footprint;
        var results = new List<FootprintResult>();
        if (manufacturer.Pads!.All(p => p.Foot is null || p.Width > 0))
        {
            string note = $"Manufacturer land pattern{(manufacturer.Source is { Length: > 0 } s ? $" ({s})" : "")}; courtyard {style.ManufacturerCourtyard} mm from the pads and body (profile value).";
            results.Add(Assemble(package, baseName, FootprintVariant.Manufacturer, SharedLands.Apply(package, LandPatterns.FromManufacturer(package, manufacturer, style, issues)), style.ManufacturerCourtyard, rotation, profile, body, issues, [note]));
        }

        var offset = new Vec2(manufacturer.OffsetX ?? 0, manufacturer.OffsetY ?? 0);
        FootprintVariant[] variants = [FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost];
        for (int i = 0; i < variants.Length; i++)
        {
            List<ManufacturerPad> pads = manufacturer.Pads!;
            var notes = new List<string>();
            double courtyard = 0;
            if (levels?[i] is ThroughHoleLevel level)
            {
                double grid = level.Grid ?? style.ThroughHoleGrid;
                pads = [.. pads.Select(p => LeveledLead(package, p) is double lead ? Leveled(p, lead, level.HoleAllowance, level.AnnularRing, grid) : p)];
                notes.Add($"{variants[i].Id()} Through-hole {level.Level} level ({level.Source}) at the manufacturer's pad places: each levelled hole its lead plus {level.HoleAllowance} mm, its pad the hole plus a {level.AnnularRing} mm ring each side; courtyard {level.Courtyard} mm from the pads and body (profile value).");
                courtyard = level.Courtyard;
            }

            if (feet)
            {
                FootLands lands = FootCalculator.Calculate(package, pads, offset, variants[i], style, data, issues);
                pads = [.. pads.Select((p, n) => lands.Lands.TryGetValue(n, out Rect2 land) ? p.AsLand(new Rect2(land.Min - offset, land.Max - offset)) : p)];
                courtyard = Math.Max(courtyard, lands.Courtyard);
                notes.AddRange(lands.Notes);
                notes.Add(FormattableString.Invariant($"{variants[i].Id()} pads without a foot{(levels is null ? "" : " or a lead size")} are as given; courtyard {courtyard} mm, the largest the lands call for."));
            }

            results.Add(Assemble(package, baseName, variants[i], SharedLands.Apply(package, LandPatterns.FromManufacturer(package, manufacturer.WithPads(pads), style, issues)), courtyard, rotation, profile, body, issues, notes));
        }

        CheckSizes(results, issues);
        CheckClearances(package, results, style, pinout, issues);
        CheckHoles(package, results, rotation, issues);
        return results;
    }

    /// <summary>A foot's nominal rectangle on the board, in the drawing's frame.</summary>
    public static Rect2 NominalFoot(FootDefinition foot) => FootCalculator.Nominal(foot);

    private static ManufacturerPad Leveled(ManufacturerPad pad, double lead, double allowance, double ring, double grid)
    {
        double drill = Snap.Up(lead + allowance, grid);
        double side = Snap.Up(drill + (2 * ring), grid), shortest = Math.Min(pad.Width, pad.Height);
        // An offset hole keeps its offset, the ring round it at least the level's on every side.
        double dx = Math.Abs(pad.DrillOffset?.X ?? 0), dy = Math.Abs(pad.DrillOffset?.Y ?? 0);
        double width = Math.Max(side + (pad.Width - shortest), Snap.Up((2 * dx) + drill + (2 * ring), grid));
        double height = Math.Max(side + (pad.Height - shortest), Snap.Up((2 * dy) + drill + (2 * ring), grid));
        return pad.With(drill, width, height);
    }

    /// <summary>
    /// The profile's house through-hole land pattern for a package whose leads go through the board
    /// and whose maker gives no hole pattern (TI's PDIP drawings give none): each hole is the lead
    /// tail's diagonal at its maximum b and c plus the allowance, the pad the hole plus the annular
    /// ring on each side, both rounded up to the profile's grid; round pads, pin 1 square. Not
    /// IPC-7251, which the project has no copy of: a house default the profile sets. Pads too
    /// large for the pitch along one axis are narrowed along it into obrounds while the ring along
    /// it stays at least the profile's least; otherwise they are an error, as the pattern then
    /// needs the maker's or the profile's say.
    /// </summary>
    private static (ManufacturerLandPattern Pattern, string Note) HouseThroughHole(PackageGeometry package, LeadSection lead, FootprintStyle style, IssueList issues) =>
        HouseThroughHole(package, lead, style, issues, new HoleRule(style.ThroughHoleAllowance, style.ThroughHoleAnnularRing, style.ThroughHoleMinAnnularRing, style.ThroughHoleGrid, "House through-hole rule (profile; not IPC-7351, which covers surface mount only)", style.ManufacturerCourtyard));

    /// <summary>How a through-hole land pattern sizes its holes and pads: the house rule's, or a density level's.</summary>
    private sealed record HoleRule(double Allowance, double Ring, double MinRing, double Grid, string Name, double Courtyard);

    private static (ManufacturerLandPattern Pattern, string Note) HouseThroughHole(PackageGeometry package, LeadSection lead, FootprintStyle style, IssueList issues, HoleRule rule, double? makerDrill = null)
    {
        double diagonal = lead.Round ? lead.Width.Max : Math.Sqrt((lead.Width.Max * lead.Width.Max) + (lead.Thickness.Max * lead.Thickness.Max));
        double drill = makerDrill ?? Snap.Up(diagonal + rule.Allowance, rule.Grid);
        double pad = Snap.Up(drill + (2 * rule.Ring), rule.Grid);
        double min = style.MinPadSpacing;
        var pairs = package.Points.SelectMany((p, i) => package.Points.Skip(i + 1).Select(q => (X: Math.Abs(p.Centre.X - q.Centre.X), Y: Math.Abs(p.Centre.Y - q.Centre.Y)))).ToList();
        double gap = pairs.Select(d => Math.Sqrt((d.X * d.X) + (d.Y * d.Y)) - pad).DefaultIfEmpty(double.MaxValue).Min();

        // Round pads too close for the profile's spacing: where every crowded pair lies along an
        // axis (a radial's or an axial's two leads, a TO-92's row, a 1.27 × 1.27 header grid; request
        // 20261222-0115), the pads are narrowed along each crowded axis into obrounds (or smaller
        // round pads, crowded both ways) just far enough, keeping the full ring across a single
        // crowded axis and at least the profile's least ring along it. Bounding boxes judge the
        // spacing then, which never overstates it.
        double width = pad, height = pad;
        string? narrowed = null;
        var crowded = pairs.Where(d => Math.Sqrt((d.X * d.X) + (d.Y * d.Y)) - pad < min - 1e-9).ToList();
        if (crowded.Count > 0 && crowded.All(d => d.Y < 1e-6 || d.X < 1e-6))
        {
            double? alongX = crowded.Where(d => d.Y < 1e-6).Select(d => d.X).DefaultIfEmpty().Min() is double x && x > 0 ? Snap.Down(x - min, rule.Grid) : null;
            double? alongY = crowded.Where(d => d.X < 1e-6).Select(d => d.Y).DefaultIfEmpty().Min() is double y && y > 0 ? Snap.Down(y - min, rule.Grid) : null;
            (double w, double h) = (Math.Min(pad, alongX ?? pad), Math.Min(pad, alongY ?? pad));
            double ring = (Math.Min(w, h) - drill) / 2;
            if (ring >= rule.MinRing - 1e-9)
            {
                (width, height) = (w, h);
                gap = pairs.Select(d => Math.Max(d.X - width, d.Y - height)).Min();
                narrowed = alongX is not null && alongY is not null
                    ? FormattableString.Invariant($"narrowed along both pitches to {Snap.Clean(width)} x {Snap.Clean(height)} mm ({Snap.Clean(ring)} mm ring) to keep {min} mm between them")
                    : FormattableString.Invariant($"narrowed along the pitch to {Snap.Clean(alongX ?? alongY ?? pad)} mm ({Snap.Clean(ring)} mm ring along it) to keep {min} mm between them");
            }
        }

        if (gap < min - 1e-9)
        {
            issues.Error("landPatterns.manufacturer", FormattableString.Invariant($"The profile's through-hole rule gives {pad} mm pads, which leave {Snap.Clean(gap)} mm between neighbours (at least {min}), and narrowing them would leave less than a {rule.MinRing} mm ring: give the manufacturer's land pattern (padWidth, drill)."));
        }
        else if (narrowed is not null)
        {
            issues.Info("landPatterns.manufacturer", FormattableString.Invariant($"The profile's through-hole rule's {pad} mm round pads would leave {Snap.Clean(pairs.Min(d => Math.Sqrt((d.X * d.X) + (d.Y * d.Y))) - pad)} mm between neighbours: they are {Snap.Clean(width)} x {Snap.Clean(height)} mm obrounds, {narrowed}."));
        }

        // Pin 1's square pad reaches out at its corners: where that would bring it nearer a diagonal
        // neighbour than the pad spacing (a TO-46's leads a quarter turn apart on a 2.54 circle;
        // request 20261221-1930), pin 1 keeps the others' round shape.
        PadShapeName pin1Shape = PadShapeName.Rect;
        string pin1Note = "pin 1 square";
        if (package.Points.FirstOrDefault(p => p.Designator == "1") is { } one)
        {
            double r = Math.Min(width, height) / 2;
            double SquareGap(Vec2 q)
            {
                double gx = Math.Abs(q.X - one.Centre.X) - (width / 2), gy = Math.Abs(q.Y - one.Centre.Y) - (height / 2);
                return (gx > 0 && gy > 0 ? Math.Sqrt((gx * gx) + (gy * gy)) : Math.Max(gx, gy)) - r;
            }

            if (package.Points.Where(p => p.Designator != "1").Any(p => SquareGap(p.Centre) < min - 1e-9))
            {
                pin1Shape = narrowed is null || Math.Abs(width - height) < 1e-9 ? PadShapeName.Circle : PadShapeName.Obround;
                pin1Note = "pin 1 shaped as the others, a square pad coming nearer a diagonal neighbour than the pad spacing";
            }
        }

        var pattern = new ManufacturerLandPattern { PadWidth = width, PadLength = height, Drill = drill, Shape = narrowed is null || Math.Abs(width - height) < 1e-9 ? PadShapeName.Circle : PadShapeName.Obround, Pin1Shape = pin1Shape };
        string tails = lead.Round
            ? FormattableString.Invariant($"{Snap.Clean(lead.Width.Max)} mm round leads")
            : FormattableString.Invariant($"{Snap.Clean(lead.Width.Max)} x {Snap.Clean(lead.Thickness.Max)} mm lead tails ({Math.Round(diagonal, 2)} mm across)");
        string pads = narrowed is null
            ? FormattableString.Invariant($"{pad} mm round pads ({rule.Ring} mm annular ring)")
            : FormattableString.Invariant($"{Snap.Clean(width)} x {Snap.Clean(height)} mm obround pads ({rule.Ring} mm annular ring across the pitch, {narrowed})");
        string holes = makerDrill is null ? FormattableString.Invariant($"{drill} mm holes from the {tails} plus {rule.Allowance} mm") : FormattableString.Invariant($"the maker's {drill} mm holes for the {tails}");
        string note = FormattableString.Invariant($"{rule.Name}: {holes}, {pads}, {pin1Note}; courtyard {rule.Courtyard} mm from the pads and body (profile value).");
        return (pattern, note);
    }

    /// <summary>
    /// A through-hole manufacturer land pattern that gives the maker's hole and no pad size (Omron's
    /// DIP4 drawing gives a 0.8 mm hole only; request 20261219-1130): its pads are the hole plus the
    /// profile's annular ring, narrowed for spacing as the house rule's are. The pattern's other
    /// settings (shapes, offsets, expansions) carry over. Any other pattern is returned as it is.
    /// </summary>
    private static (ManufacturerLandPattern Pattern, string? Note) MakerHole(PackageGeometry package, LeadSection lead, ManufacturerLandPattern maker, FootprintStyle style, IssueList issues)
    {
        if (maker.Drill is not double drill || !(drill > 0) || maker.PadWidth is not null || maker.PadLength is not null || maker.Pads is { Count: > 0 })
        {
            return (maker, null);
        }

        double diagonal = lead.Round ? lead.Width.Max : Math.Sqrt((lead.Width.Max * lead.Width.Max) + (lead.Thickness.Max * lead.Thickness.Max));
        if (drill < diagonal - 1e-9)
        {
            issues.Warning("landPatterns.manufacturer.drill", FormattableString.Invariant($"The maker's {drill} mm hole is smaller than the lead tail ({Math.Round(diagonal, 2)} mm across at its largest): check the drill."));
        }

        string source = maker.Source is { Length: > 0 } s ? $" ({s})" : "";
        var rule = new HoleRule(style.ThroughHoleAllowance, style.ThroughHoleAnnularRing, style.ThroughHoleMinAnnularRing, style.ThroughHoleGrid, $"Manufacturer land pattern{source}, pads from the house annular ring (profile)", style.ManufacturerCourtyard);
        (ManufacturerLandPattern house, string note) = HouseThroughHole(package, lead, style, issues, rule, drill);
        var pattern = new ManufacturerLandPattern
        {
            Source = maker.Source,
            PadWidth = house.PadWidth,
            PadLength = house.PadLength,
            Drill = drill,
            Shape = maker.Shape ?? house.Shape,
            CornerRatio = maker.CornerRatio,
            Pin1Shape = maker.Pin1Shape ?? house.Pin1Shape,
            RowSpacing = maker.RowSpacing,
            RowSpacingY = maker.RowSpacingY,
            MaskExpansion = maker.MaskExpansion,
            PasteExpansion = maker.PasteExpansion,
            OffsetX = maker.OffsetX,
            OffsetY = maker.OffsetY,
            Vias = maker.Vias,
            Rotation = maker.Rotation,
        };
        return (pattern, note);
    }

    /// <summary>
    /// A land with no size can't be made: an error for any pad whose width or height is zero or
    /// less, as an exposed pad's land becomes when the lead lands leave it no room (it is
    /// reduced to keep the profile's spacing from them), so such a footprint is never written.
    /// </summary>
    private static void CheckSizes(IReadOnlyList<FootprintResult> results, IssueList issues)
    {
        foreach (Footprint fp in results.Select(r => r.Footprint))
        {
            foreach (Pad pad in fp.Pads.Where(p => !(p.Width > 1e-6) || !(p.Height > 1e-6)))
            {
                string why = pad.Role == PadRole.ExposedPad
                    ? " the lead lands leave the exposed pad no room once it keeps the profile's spacing from them. Check the exposed pad and terminal dimensions, or give the manufacturer's land pattern"
                    : " check the dimensions";
                issues.Error("package", FormattableString.Invariant($"{fp.Name}: pad {pad.Designator}'s land would be {pad.Width} x {pad.Height} mm, which can't be made:{why}."));
            }
        }
    }

    /// <summary>
    /// Copper over a hole through the board can't be made: an error for any land that reaches into
    /// a board hole (the IPC lands are trimmed clear of it; a manufacturer's pattern is checked).
    /// Touching its edge is allowed, as the makers draw it.
    /// </summary>
    private static void CheckHoles(PackageGeometry package, IReadOnlyList<FootprintResult> results, Rotation rotation, IssueList issues)
    {
        // A hole that isn't convex (a T-shaped cut-out; request 20261222-0846) is tested piece by
        // piece: the overlap test is for convex outlines.
        var holes = package.BoardHoles.SelectMany(h => Polygon2.ConvexPieces([.. h.Select(rotation.Apply)])).ToList();
        foreach (Footprint fp in results.Select(r => r.Footprint))
        {
            foreach (Pad pad in fp.Pads.Where(p => holes.Any(h => Overlap(p.Bounds.Corners, h) > 1e-6)))
            {
                issues.Error("package.boardHole", $"{fp.Name}: pad {pad.Designator} reaches into the board hole.");
            }
        }
    }

    /// <summary>How far two convex polygons overlap (the least penetration over their edge normals; 0 or less if apart).</summary>
    private static double Overlap(IReadOnlyList<Vec2> a, IReadOnlyList<Vec2> b)
    {
        double least = double.MaxValue;
        foreach (IReadOnlyList<Vec2> shape in new[] { a, b })
        {
            for (int i = 0; i < shape.Count; i++)
            {
                Vec2 edge = shape[(i + 1) % shape.Count] - shape[i];
                var normal = new Vec2(-edge.Y, edge.X);
                double length = normal.Length;
                if (length < 1e-12)
                {
                    continue;
                }

                normal *= 1 / length;
                double aMin = a.Min(v => Vec2.Dot(v, normal)), aMax = a.Max(v => Vec2.Dot(v, normal));
                double bMin = b.Min(v => Vec2.Dot(v, normal)), bMax = b.Max(v => Vec2.Dot(v, normal));
                least = Math.Min(least, Math.Min(aMax, bMax) - Math.Max(aMin, bMin));
            }
        }

        return least;
    }

    private static FootprintResult Assemble(PackageGeometry package, string baseName, FootprintVariant variant, LandPattern lands, double courtyardExcess, Rotation rotation, StyleProfile profile, FootprintBody? body, IssueList issues, IReadOnlyList<string> notes)
    {
        var drawn = new List<string>();
        var graphics = FootprintGraphics.Draw(package, lands.Pads, courtyardExcess, profile.Footprint, snapCourtyard: variant != FootprintVariant.Manufacturer, lands.Openings, drawn, m => issues.Warning("package", $"{variant.Id()}: {m}")).Concat(lands.Openings).ToList();
        string suffix = profile.Naming.VariantSuffixes.GetValueOrDefault(variant.Id(), "");
        var footprint = new Footprint(baseName + suffix, variant)
        {
            Height = package.Height,
            Pads = lands.Pads,
            Graphics = graphics,
            Body = body,
        };
        return new FootprintResult(footprint.Rotated(rotation), drawn.Count == 0 ? notes : [.. notes, .. drawn.Select(d => $"{variant.Id()} {d}")]);
    }

    /// <summary>
    /// The copper gap between two pads, measured truly: a pad with rounded corners (a rounded
    /// rectangle, stadium or circle) is its corners' inner rectangle grown by their radius in every
    /// direction, so the gap is that between the inner rectangles less both radii. Diagonal
    /// neighbours (area-array balls, rounded corner lands) are then not flagged by their bounding
    /// boxes. A pad turned off the axes is measured by its bounding box. A polygon pad is measured by
    /// its outline, against the other pad's outline or its rectangle (corners not rounded off).
    /// </summary>
    /// <param name="a">One pad.</param>
    /// <param name="b">The other pad.</param>
    /// <returns>The gap in mm; negative when they overlap.</returns>
    public static double PadGap(Pad a, Pad b)
    {
        if (a.PlacedOutline is not null || b.PlacedOutline is not null)
        {
            return Polygon2.Distance(a.PlacedOutline ?? a.Bounds.Corners, b.PlacedOutline ?? b.Bounds.Corners);
        }

        double ra = CornerRadius(a), rb = CornerRadius(b);
        return LandPatterns.Gap(a.Bounds.Inflate(-ra), b.Bounds.Inflate(-rb)) - ra - rb;
    }

    private static double CornerRadius(Pad p)
    {
        if (Math.Abs(Math.IEEERemainder(p.Rotation, 90)) > 1e-6)
        {
            return 0;
        }

        double shorter = Math.Min(p.Width, p.Height);
        return p.Shape switch
        {
            PadShape.RoundedRectangle => Math.Clamp(p.CornerRatio, 0, 0.5) * shorter,
            PadShape.Obround or PadShape.Circle => shorter / 2,
            _ => 0,
        };
    }

    private static void CheckClearances(PackageGeometry package, IReadOnlyList<FootprintResult> results, FootprintStyle style, IReadOnlyDictionary<string, string>? pinout, IssueList issues)
    {
        // Pads are compared by the names they will carry: a tab joined to its exposed pad and renamed
        // alike through the pinout is one piece of copper with it (request 20261211-0250).
        string Named(Pad p) => pinout?.GetValueOrDefault(p.Designator)?.Trim() ?? p.Designator;

        // A lead and the exposed pad it joins are one piece of copper whatever the pinout calls them
        // (Diodes PowerDI5's cathode tab and pad; request 20261212-2230).
        var joined = package.ExposedPads.SelectMany(ep => ep.Joins.Select(j => (ep.Designator, j))).ToHashSet();
        bool Joined(Pad a, Pad b) => joined.Contains((a.Designator, b.Designator)) || joined.Contains((b.Designator, a.Designator));
        foreach (Footprint fp in results.Select(r => r.Footprint))
        {
            // Sweep along X: once a pad starts clear of pad i, so do all after it (area arrays have thousands of pads).
            List<(Pad Pad, int Index)> pads = [.. fp.Pads.Select((p, n) => (p, n)).OrderBy(x => x.p.Bounds.Min.X)];
            int close = 0;
            (Pad A, Pad B, double Gap)? closest = null;
            for (int i = 0; i < pads.Count; i++)
            {
                for (int j = i + 1; j < pads.Count && pads[j].Pad.Bounds.Min.X - pads[i].Pad.Bounds.Max.X < style.MinPadSpacing; j++)
                {
                    (Pad first, Pad second) = pads[i].Index < pads[j].Index ? (pads[i].Pad, pads[j].Pad) : (pads[j].Pad, pads[i].Pad);
                    if (Named(first) == Named(second) || Joined(first, second) || !first.SharesSide(second))
                    {
                        // Lands of one terminal (a lead and its tab) may touch, and pads on opposite
                        // sides of the board never do.
                        continue;
                    }

                    double gap = PadGap(first, second);
                    if (gap < style.MinPadSpacing - 1e-6)
                    {
                        close++;
                        if (closest is not { } c || gap < c.Gap - 1e-9)
                        {
                            closest = (first, second, gap);
                        }
                    }
                }
            }

            // One warning per footprint: an area array can have hundreds of close pairs.
            if (closest is (Pad pa, Pad pb, double g))
            {
                string more = close > 1 ? $" ({close} pairs closer than the minimum)" : "";
                // The manufacturer's own pattern is the datasheet's decision: noted, not a warning.
                string message = $"{fp.Name}: pads {pa.Designator} and {pb.Designator} are {Snap.Clean(g)} mm apart, less than the {style.MinPadSpacing} mm minimum{more}.";
                if (fp.Variant == FootprintVariant.Manufacturer)
                {
                    issues.Info("package", message);
                }
                else
                {
                    issues.Warning("package", message);
                }
            }
        }
    }
}
