using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Modeling;
using StepProfile = OriginalCircuit.Mech.STEP.Modeling.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>
/// Through-hole bodies: the pin header on the STEP library's template, and for families it has no
/// template for (custom outlines, radial and axial parts, TO-220),
/// built from primitives with its <see cref="ComponentBuilder.Custom"/>. Through-hole pins reach
/// below the seating plane (Z = 0), so their terminals are their tails’ ends.
/// </summary>
public static class ThroughHoleBodies
{
    /// <summary>The pin length below the seating plane assumed when a custom outline does not give L (mm).</summary>
    private const double AssumedTail = 3.0;

    /// <summary>The pin diameter as a share of the drill, when a custom outline does not give b.</summary>
    private const double PinShareOfDrill = 0.7;

    /// <summary>The thickness of a surface-mount terminal under a custom outline (mm).</summary>
    private const double SmdTerminal = 0.1;

    /// <summary>A surface-mount terminal's size as a share of its pad.</summary>
    public const double SmdShareOfPad = 0.8;

    /// <summary>
    /// A <c>pin-header</c> body: the STEP library's breakaway header template. The template lays the
    /// rows along X, pin 1 at −X in the first row (+Y); turned 270° the rows run down Y with pin 1 at
    /// the top, as the footprint has them, and a right-angle insulator lies to the right of its
    /// holes. One row's pins keep their numbers; with several rows the turn puts the template's first
    /// row on the right, so its terminals are named by place (see <see cref="BodyGenerator"/>).
    /// </summary>
    public static PackageTemplate PinHeader(PackageDefinition p, string name, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(p);
        Dim? Given(string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;
        double Nominal(string key) => p.Dims[key].Nominal;
        bool smd = PinHeaderFamily.SurfaceMount(p), angled = PinHeaderFamily.RightAngle(p);
        IReadOnlyList<bool>? rowMounts = PinHeaderFamily.RowMounts(p);
        bool anySmd = rowMounts?.Any(r => r) ?? smd, mixed = anySmd && !smd;
        int rows = Param(p, "rows") ?? 1;
        double lift = p.Dims.TryGetValue("A1", out Dimension a1) ? a1.Nominal : anySmd && !angled ? Math.Max(Nominal("b"), p.Dims.TryGetValue("Rf", out Dimension rf) ? Math.Round((Nominal("b") / 2) + rf.Nominal, 6) : 0) : 0;
        double? foot = anySmd ? PinHeaderFamily.FootLength(p) : null;
        return new OriginalCircuit.Mech.STEP.Components.PinHeader
        {
            Name = name,
            Rotation = 270,
            Mount = smd ? HeaderMount.SurfaceMount : HeaderMount.ThroughHole,

            // The template's first row lands on the right once turned, the family's row 1 on the
            // left: the template takes the mounts last row first.
            RowMounts = mixed ? [.. rowMounts!.Reverse().Select(r => r ? HeaderMount.SurfaceMount : HeaderMount.ThroughHole)] : null,
            Style = angled ? HeaderStyle.RightAngle : HeaderStyle.Vertical,
            Rows = rows,
            PinsPerRow = Param(p, "pins") ?? 1,
            Pitch = Given("e"),
            RowPitch = rows > 1 ? Given("eR") : null,
            PinSize = Given("b"),
            BodyLength = Given("D"),
            // Vertical: E across the rows, A2 − A1 tall, the posts A − A2 above it. Right angle: the
            // insulator stands A − A1 high and E deep along the posts, which run L1 beyond its front.
            BodyWidth = angled ? new Dim(Math.Round(Nominal("A") - lift, 6)) : Given("E"),
            BodyHeight = angled ? Given("E") : new Dim(Math.Round(Nominal("A2") - lift, 6)),
            BodyStandoff = Given("A1"),
            MatingLength = angled ? Given("L1") : new Dim(Math.Round(Nominal("A") - Nominal("A2"), 6)),
            // A header is made with the tail it is sold with: L is kept as given.
            TailLength = smd ? null : Given("L"),
            TailOffset = angled ? Given("L2") : null,
            BendRadius = angled ? Given("R") : null,
            FootLength = foot is double f ? new Dim(f) : null,

            // A pick-and-place cap (Harwin M20-877…P/R): Dc along the rows, Ec across, its top Ac
            // above the insulator's.
            CapLength = Given("Dc"),
            CapWidth = Given("Ec"),
            CapHeight = Given("Ac"),
            CapThickness = Given("Tc"),
            CapStemWidth = Given("bc"),

            // The posts' plating, gold by default (request 20261222-0300 item 1), and where it differs
            // where they mate and on the tails (Harwin: gold above, tin below; STEP 4ee9bc9).
            PinColour = p.Body?.TerminalFinish is TerminalFinish finish ? RfTransformerBodies.Finish(finish, palette) : null,
            MatingColour = p.Body?.MatingFinish is TerminalFinish mating ? RfTransformerBodies.Finish(mating, palette) : null,
            TailColour = p.Body?.TailFinish is TerminalFinish tail ? RfTransformerBodies.Finish(tail, palette) : null,

            // Each row's feet (STEP f740256): the template's rows run last row first, and its +Y is the
            // footprint's +X once turned.
            FootDirections = Strings(p, "footDirections") is { Count: > 0 } dirs
                ? [.. dirs.AsEnumerable().Reverse().Select(d => d switch { "left" => HeaderFootDirection.NegativeY, "right" => HeaderFootDirection.PositiveY, _ => HeaderFootDirection.Alternating })]
                : null,
            FootBendRadius = Given("Rf"),

            // The insulator's locating pegs, one in each hole that gives one (STEP c03a7d3): the
            // footprint's (x, y) is the template's (y, −x) once turned 270°.
            Pegs = p.Holes?.Where(h => h.Peg is not null).Select(h => new HeaderPeg(-h.Y, h.X, new Dim(h.Peg!.Diameter), new Dim(h.Peg.Length), h.Peg.TipChamfer is double c ? new Dim(c) : null)).ToList() is { Count: > 0 } pegs ? pegs : null,
        };
    }

    private static List<string>? Strings(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.Array
            ? [.. v.EnumerateArray().Where(x => x.ValueKind == System.Text.Json.JsonValueKind.String).Select(x => x.GetString()!)]
            : null;

    private static int? Param(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out System.Text.Json.JsonElement v) && v.ValueKind == System.Text.Json.JsonValueKind.Number && v.TryGetInt32(out int n) ? n : null;

    /// <summary>
    /// Builds a <c>custom</c> body: the body box, a round pin through every drilled pad and a thin
    /// terminal under every surface-mount pad (pads in IPC zero orientation).
    /// </summary>
    public static ComponentModel Custom(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);

        // Non-plated peg holes (package.holes; request 20261217-1400) take no pin: the part's pegs
        // are its moulding's, and the hole stays clear.
        pads = [.. pads.Where(p => p.Drill is not { Plated: false })];
        PackageGeometry g = Describe(new CustomFamily(), package);
        double length = g.BodyLength.Nominal, width = g.BodyWidth.Nominal, height = g.Height, standoff = g.Standoff;
        bool throughHole = pads.Any(p => p.Drill is not null);
        Dim? givenTail = package.Dims.TryGetValue("L", out Dimension l) ? BodyGenerator.CutTail(new Dim(l.Max)) : null;
        Dim? givenPin = package.Dims.TryGetValue("b", out Dimension pb) ? BodyGenerator.ToDim(pb) : null;
        double tailBound = throughHole ? (givenTail?.Nominal ?? AssumedTail) : 0;

        // The envelope covers the body and every terminal as built, which may reach beyond the body.
        Box3 box = new(new Vec3(-length / 2, -width / 2, -tailBound), new Vec3(length / 2, width / 2, height));
        foreach (Pad p in pads)
        {
            (double hx, double hy) = TerminalHalfSize(p, givenPin);
            var at = p.HoleCentre; // a pin stands in its hole, wherever the hole is in the pad
            box = box.Union(new Box3(new Vec3(at.X - hx, at.Y - hy, -tailBound), new Vec3(at.X + hx, at.Y + hy, 0)));
        }

        return ComponentBuilder.Custom("custom", new Envelope(box), ctx =>
        {
            Solid body = Primitives.Box(new Vec3(-length / 2, -width / 2, standoff), new Vec3(length / 2, width / 2, height), "body");
            var part = new Part(name).Add("body", body, ctx.Palette.Epoxy);
            var terminals = new List<TerminalSpec>();
            double tail = throughHole ? ctx.Use("L", givenTail, AssumedTail, "typical pin length below the board") : 0;
            for (int i = 0; i < pads.Count; i++)
            {
                Pad p = pads[i];
                string bodyName = $"pin {p.Designator} {(i + 1).ToString(CultureInfo.InvariantCulture)}";
                Solid solid;
                if (p.Drill is PadDrill drill)
                {
                    double radius = ctx.Use($"b (pad {p.Designator})", givenPin, Math.Round(PinShareOfDrill * drill.Diameter, 3), $"{PinShareOfDrill:0.#} × the {drill.Diameter} mm drill") / 2;
                    if (drill.SlotLength is double slot)
                    {
                        // A flat pin in a slotted hole (Laird CM5441's 3.07 × 0.97 pins): as thick as
                        // a round pin would be across, and long enough to keep that clearance at the ends.
                        double half = (slot - drill.Diameter) / 2 + radius;
                        solid = Primitives.Box(new Vec3(-half, -radius, -tail), new Vec3(half, radius, standoff), bodyName)
                            .Rotated(Vec3.Zero, Vec3.UnitZ, Angle.Deg(p.Rotation))
                            .Translated(new Vec3(p.HoleCentre.X, p.HoleCentre.Y, 0));
                    }
                    else
                    {
                        solid = Primitives.Cylinder(radius, tail + standoff, null, bodyName).Translated(new Vec3(p.HoleCentre.X, p.HoleCentre.Y, -tail));
                    }
                }
                else
                {
                    // A thin terminal under the pad, a share of its size, from the seating plane up.
                    (double hx, double hy) = TerminalHalfSize(p, givenPin);
                    solid = Primitives.Box(new Vec3(p.Centre.X - hx, p.Centre.Y - hy, 0), new Vec3(p.Centre.X + hx, p.Centre.Y + hy, Math.Max(standoff, SmdTerminal)), bodyName);
                }

                part = part.Add(bodyName, solid, ctx.Palette.Tin);
                terminals.Add(new TerminalSpec(p.Designator, bodyName, Seated: p.Drill is null));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>The share of an axial body's length given to a polarised part's band.</summary>
    private const double BandShare = 0.15;

    /// <summary>The cathode band printed on a glass diode.</summary>
    private static readonly Appearance GlassBand = Appearance.FromHex("#1A1A1A", "cathode band");

    /// <summary>Builds a <c>radial</c> body: a cylinder standing on the board with a lead out of the bottom under each hole.</summary>
    public static ComponentModel Radial(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageGeometry g = Describe(new RadialFamily(), package);
        Dimension b = package.Dims["b"];
        Dim? givenTail = package.Dims.TryGetValue("L", out Dimension l) ? BodyGenerator.CutTail(new Dim(l.Max)) : null;
        if (RadialFamily.Electrolytic(package))
        {
            // An aluminium electrolytic can: the STEP library's template, standing, pin 1 (the
            // positive lead) on the left and the sleeve's stripe over pin 2.
            string? vent = package.Params is not null && package.Params.TryGetValue("vent", out System.Text.Json.JsonElement v) ? v.GetString() : null;
            string? stripe = package.Params is not null && package.Params.TryGetValue("stripe", out System.Text.Json.JsonElement s) ? s.GetString() : null;
            bool polarised = package.Params is not null && package.Params.TryGetValue("polarised", out System.Text.Json.JsonElement p) && p.ValueKind == System.Text.Json.JsonValueKind.True;
            bool bare = RadialFamily.BareCan(package);
            // A bare can has no sleeve for a stripe: its polarity is printed on its top.
            stripe ??= !polarised ? "none" : bare ? "top" : "negative";
            double? Size(string name) => package.Params!.TryGetValue(name, out System.Text.Json.JsonElement n) && n.ValueKind == System.Text.Json.JsonValueKind.Number ? n.GetDouble() : null;
            var can = new RadialCapacitor
            {
                Name = name,
                D = BodyGenerator.ToDim(package.Dims["D"]),
                L = new Dim(Math.Round(g.Height - g.Standoff, 6)),
                // Formed leads leave the can at the bulk pitch (e1) and are kinked out to the holes (e).
                F = BodyGenerator.ToDim(package.Dims.TryGetValue("e1", out Dimension bulk) ? bulk : package.Dims["e"]),
                FormedPitch = package.Dims.ContainsKey("e1") ? BodyGenerator.ToDim(package.Dims["e"]) : null,
                FormHeight = package.Dims.ContainsKey("e1") && package.Dims.TryGetValue("H0", out Dimension kink) ? BodyGenerator.ToDim(kink) : null,
                JoggleAngle = package.Dims.ContainsKey("e1") && package.Params is not null && package.Params.TryGetValue("joggleAngle", out System.Text.Json.JsonElement lean) && lean.ValueKind == System.Text.Json.JsonValueKind.Number ? new Dim(lean.GetDouble()) : null,
                LeadDiameter = BodyGenerator.ToDim(b),
                LeadProtrusion = givenTail,
                Standoff = g.Standoff > 0 ? new Dim(g.Standoff) : null,
                // A bipolar can (not polarised) carries no stripe unless one is asked for.
                StripeAngle = stripe == "none" ? new Dim(0) : null,
                // A laminated-case can printed on its top instead (request 20261216-2300).
                PolarityMark = stripe == "top" ? RadialPolarityMark.Top : RadialPolarityMark.Stripe,
                TopMarkInset = stripe == "top" && package.Params!.TryGetValue("topMarkInset", out System.Text.Json.JsonElement inset) && inset.ValueKind == System.Text.Json.JsonValueKind.Number ? new Dim(inset.GetDouble()) : null,
                StripeBothSides = stripe == "both",
                // No vent unless asked: many series show none, and one drawn by default put a
                // cross on cans that have none (request 20261216-2340).
                Vent = vent switch { "cross" => VentShape.Cross, "y" => VentShape.Y, "k" => VentShape.K, _ => VentShape.None },
                SealRecess = package.Dims.TryGetValue("Hs", out Dimension seal) ? BodyGenerator.ToDim(seal) : null,
            };
            return !bare ? can.Build(options) : new BareCan(can)
            {
                TopRound = package.Body?.TopRound, CrimpDepth = Size("crimpDepth"), CrimpHeight = Size("crimpHeight"), RimWidth = Size("rimWidth"),
            }.Build(options, package.Body?.Colour is not null);
        }

        double radius = g.BodyLength.Nominal / 2, height = g.Height, standoff = g.Standoff;
        double tailBound = givenTail?.Nominal ?? AssumedTail;
        var envelope = new Envelope(new Box3(new Vec3(-radius, -radius, -tailBound), new Vec3(radius, radius, height)));

        return ComponentBuilder.Custom("radial", envelope, ctx =>
        {
            double lead = ctx.Positive("b", BodyGenerator.ToDim(b)) / 2;
            double tail = ctx.Use("L", givenTail, AssumedTail, "typical lead length below the board");
            Solid can = Primitives.Cylinder(radius, height - standoff, null, "body").Translated(new Vec3(0, 0, standoff));
            // A through-hole LED's body is its lens: the emitters' colours, diffused, striped when they
            // differ (request 20261214-0500).
            var part = new Part(name);
            if (LedBodies.Emitters(package) is { } emitters)
            {
                foreach (LensBand band in LedLensBands.Split(can, emitters, LedFill.Diffused, ctx.Palette, "body", LedBodies.EmitterAxis(package)))
                {
                    part = part.Add(band.Name, band.Solid, band.Appearance);
                }
            }
            else
            {
                part = part.Add("body", can, ctx.Palette.Epoxy);
            }

            var terminals = new List<TerminalSpec>();
            foreach (PointTerminal p in g.Points)
            {
                string body = "lead " + p.Designator;
                Solid solid = Primitives.Cylinder(lead, tail + standoff, null, body).Translated(new Vec3(p.Centre.X, p.Centre.Y, -tail));
                part = part.Add(body, solid, ctx.Palette.Tin);
                terminals.Add(new TerminalSpec(p.Designator, body, Seated: false));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>
    /// Builds an <c>axial</c> body: a cylinder lying along X with a lead out of each end, bent down
    /// through its hole. A polarised part has a band at its pin-1 (left) end.
    /// </summary>
    public static ComponentModel Axial(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageGeometry g = Describe(new AxialFamily(), package);
        Dimension b = package.Dims["b"];
        Dim? givenTail = package.Dims.TryGetValue("L1", out Dimension l1) ? BodyGenerator.CutTail(new Dim(l1.Max)) : null;
        double length = g.BodyLength.Nominal, radius = g.BodyWidth.Nominal / 2, gap = g.Standoff, axis = gap + radius;
        double spacing = g.Points[1].Centre.X - g.Points[0].Centre.X;
        double tailBound = givenTail?.Nominal ?? AssumedTail;
        double halfX = Math.Max(length / 2, (spacing / 2) + (b.Nominal / 2));
        var envelope = new Envelope(new Box3(new Vec3(-halfX, -radius, -tailBound), new Vec3(halfX, radius, axis + radius)));

        return ComponentBuilder.Custom("axial", envelope, ctx =>
        {
            double d = ctx.Positive("b", BodyGenerator.ToDim(b));
            double tail = ctx.Use("L1", givenTail, AssumedTail, "typical lead length below the board");

            // The body: a cylinder along X, its underside A1 above the board.
            Frame AlongX(double x) => new(new Vec3(x, 0, axis), Vec3.UnitY, Vec3.UnitZ, Vec3.UnitX);
            var part = new Part(name);
            // The band marks a diode's cathode (pin 1) or a polarised capacitor's negative lead (pin 2).
            double band = g.Polarised ? Math.Round(BandShare * length, 3) : 0;
            bool atPin2 = AxialFamily.PositiveFirst(package);
            // A glass body (DO-35, glass DO-41) is translucent amber with a black band; body.colour
            // tints the glass and body.stripeColour paints the band (request 20261214-1600).
            bool glass = package.Params is not null && package.Params.TryGetValue("material", out System.Text.Json.JsonElement m) && m.ValueKind == System.Text.Json.JsonValueKind.String && m.GetString() == "glass";
            Appearance shell = !glass ? ctx.Palette.Epoxy
                : package.Body?.Colour is null ? ctx.Palette.Glass : ctx.Palette.Epoxy with { Transparency = ctx.Palette.Glass.Transparency };
            Appearance marking = glass && package.Body?.StripeColour is null ? GlassBand : ctx.Palette.Band;
            if (band > 0)
            {
                part = part.Add("band", Primitives.Cylinder(radius, band, AlongX(atPin2 ? (length / 2) - band : -length / 2), "band"), marking);
            }

            part = part.Add("body", Primitives.Cylinder(radius, length - band, AlongX((-length / 2) + (atPin2 ? 0 : band)), "body"), shell);

            // The right lead: from inside the body along the axis, a bend of one lead diameter, then
            // straight down through the hole; the left lead is the same turned half a turn.
            double bend = d, start = (length / 2) - Math.Min(length / 4, d);
            PlanarPath path = PlanarPath.Begin(Workplane.XZ, new Vec2(start, axis), Vec2.UnitX);
            double run = (spacing / 2) - bend - start;
            if (run > 1e-6)
            {
                path = path.Line(run);
            }

            path = path.Arc(bend, Angle.Deg(-90)).Line(axis - bend + tail);
            Solid right = Feature.Sweep(StepProfile.Circle(d / 2), path, "lead");
            var terminals = new List<TerminalSpec>();
            foreach (PointTerminal p in g.Points)
            {
                string body = "lead " + p.Designator;
                Solid lead = p.Centre.X > 0 ? right : right.Rotated(Vec3.Zero, Vec3.UnitZ, Angle.Deg(180));
                part = part.Add(body, lead, ctx.Palette.Tin);
                terminals.Add(new TerminalSpec(p.Designator, body, Seated: false));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>
    /// A <c>to-220</c> body on the STEP library's template (request 20261222-0230 item 1, STEP
    /// 5a08af0): standing, its leads straight or jogged to their rows (R1 to R4); lying tab-down, bent
    /// down B1 to B4 from the body. The template's leads run along X with the tab's back toward +Y:
    /// turned a quarter clockwise, the tab faces +X and pin 1 the top, as the family draws it, and
    /// moved (STEP 89e8ded) so the body's plan centre is the origin.
    /// </summary>
    public static PackageTemplate To220(PackageDefinition p, string name, Palette palette)
    {
        ArgumentNullException.ThrowIfNull(p);
        Dim? Given(string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;
        double Nominal(string key) => p.Dims[key].Nominal;
        bool lying = To220Family.Horizontal(p);
        int places = Param(p, "places") ?? Param(p, "pins") ?? 3;
        IReadOnlyList<Dimension> rows = To220Family.Rows(p, lying ? "B" : "R");
        int rowCount = Math.Max(1, rows.Count);
        IReadOnlyList<int> given = Ints(p, "placeRows");
        IReadOnlyList<int> placeRows = given.Count > 0 ? [.. given.Select(r => r - 1)] : [.. Enumerable.Range(0, places).Select(n => rowCount == 2 ? n % 2 : 0)];
        double leadOffset = Nominal("J1") + (Nominal("c") / 2);
        bool shoulders = p.Dims.ContainsKey("b1") && p.Dims.ContainsKey("L1");
        return new OriginalCircuit.Mech.STEP.Components.To220
        {
            Name = name,
            Rotation = 270,
            Offset = new OriginalCircuit.Mech.STEP.Geometry.Vec2(lying ? -Nominal("D") / 2 : (Nominal("A") / 2) - leadOffset, 0),
            Mount = lying ? TabMount.Horizontal : TabMount.Vertical,
            Places = places,
            Omitted = Ints(p, "omit") is { Count: > 0 } omit ? omit : null,
            E = Given("E"), D = Given("D"), H1 = Given("H1"), A = Given("A"), TabThickness = Given("F"),
            HoleDiameter = Given("P") ?? new Dim(0), HoleOffset = Given("Q"),
            Pitch = Given("e"), LeadWidth = Given("b"), LeadThickness = Given("c"),
            ShoulderWidth = shoulders ? Given("b1") : null, ShoulderLength = shoulders ? Given("L1") : null,
            LeadOffset = new Dim(Math.Round(leadOffset, 6)),
            // The leads are cut BoardTail below the board, as on every through-hole body.
            L = lying ? null : new Dim(Math.Round(Math.Min(Nominal("L"), (p.Dims.TryGetValue("L1", out Dimension l1) ? l1.Nominal : 0) + BodyGenerator.BoardTail), 6)),
            TailLength = lying ? new Dim(Math.Min(Nominal("L"), BodyGenerator.BoardTail)) : null,
            BodyStandoff = lying ? null : Given("L1"),
            JogStart = Given("Lj"), JogLength = Given("Hj"),
            Rows = rows.Count == 0 ? null : [.. rows.Select(r => lying ? new TabLeadRow { BendDistance = BodyGenerator.ToDim(r) } : new TabLeadRow { Offset = BodyGenerator.ToDim(r) })],
            PlaceRows = placeRows,
        };
    }

    private static IReadOnlyList<int> Ints(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out System.Text.Json.JsonElement e) && e.ValueKind == System.Text.Json.JsonValueKind.Array
            ? [.. e.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32())]
            : [];

    /// <summary>Half the X and Y size of the terminal built at a pad: a pin through a drilled pad, a thin plate under a surface-mount pad.</summary>
    private static (double X, double Y) TerminalHalfSize(Pad pad, Dim? givenPin)
    {
        if (pad.Drill is PadDrill drill)
        {
            double r = (givenPin?.Nominal ?? Math.Round(PinShareOfDrill * drill.Diameter, 3)) / 2;
            // A slotted pin reaches along the slot, which runs along the pad's own X: turn that reach
            // with the pad (EG1206's legs stand 90° turned), so the envelope fits the pin as built.
            double along = drill.SlotLength is double slot ? ((slot - drill.Diameter) / 2) + r : r;
            double angle = pad.Rotation * Math.PI / 180, cos = Math.Abs(Math.Cos(angle)), sin = Math.Abs(Math.Sin(angle));
            return (Math.Round((cos * along) + (sin * r), 9), Math.Round((sin * along) + (cos * r), 9));
        }

        var b = pad.Bounds;
        return (b.Width * SmdShareOfPad / 2, b.Height * SmdShareOfPad / 2);
    }

    private static PackageGeometry Describe(PackageFamily family, PackageDefinition package)
    {
        var issues = new IssueList();
        return family.Describe(package, issues)
            ?? throw new ArgumentException("The package could not be read: " + string.Join("; ", issues.All.Select(i => i.Message)));
    }
}
