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
/// Bodies for families the STEP library has no template for: pin headers and custom outlines,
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
    private const double SmdShareOfPad = 0.8;

    /// <summary>Builds a <c>pin-header</c> body: an insulator with a square post at every pin.</summary>
    public static ComponentModel PinHeader(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageGeometry g = Describe(new PinHeaderFamily(), package);
        Dimension b = package.Dims["b"], a2 = package.Dims["A2"], l = package.Dims["L"];
        double length = g.BodyLength.Nominal, width = g.BodyWidth.Nominal, height = g.Height;
        var envelope = new Envelope(new Box3(new Vec3(-length / 2, -width / 2, -l.Max), new Vec3(length / 2, width / 2, height)));

        return ComponentBuilder.Custom("pin-header", envelope, ctx =>
        {
            double post = ctx.Positive("b", BodyGenerator.ToDim(b)), insulator = ctx.Positive("A2", BodyGenerator.ToDim(a2));
            double tail = ctx.Positive("L", new Dim(l.Max));
            var part = new Part(name).Add("insulator", Primitives.Box(new Vec3(-length / 2, -width / 2, 0), new Vec3(length / 2, width / 2, insulator), "insulator"), ctx.Palette.Epoxy);
            var terminals = new List<TerminalSpec>();
            foreach (PointTerminal p in g.Points)
            {
                string body = "pin " + p.Designator;
                Solid solid = Primitives.Box(new Vec3(p.Centre.X - (post / 2), p.Centre.Y - (post / 2), -tail), new Vec3(p.Centre.X + (post / 2), p.Centre.Y + (post / 2), height), body);
                part = part.Add(body, solid, ctx.Palette.Gold);
                terminals.Add(new TerminalSpec(p.Designator, body, Seated: false));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>
    /// Builds a <c>custom</c> body: the body box, a round pin through every drilled pad and a thin
    /// terminal under every surface-mount pad (pads in IPC zero orientation).
    /// </summary>
    public static ComponentModel Custom(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(pads);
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
            box = box.Union(new Box3(new Vec3(p.Centre.X - hx, p.Centre.Y - hy, -tailBound), new Vec3(p.Centre.X + hx, p.Centre.Y + hy, 0)));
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
                    solid = Primitives.Cylinder(radius, tail + standoff, null, bodyName).Translated(new Vec3(p.Centre.X, p.Centre.Y, -tail));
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
            return new RadialCapacitor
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
                StripeAngle = (stripe ?? (polarised ? "negative" : "none")) == "none" ? new Dim(0) : null,
                // A laminated-case can printed on its top instead (request 20261216-2300).
                PolarityMark = stripe == "top" ? RadialPolarityMark.Top : RadialPolarityMark.Stripe,
                TopMarkInset = stripe == "top" && package.Params!.TryGetValue("topMarkInset", out System.Text.Json.JsonElement inset) && inset.ValueKind == System.Text.Json.JsonValueKind.Number ? new Dim(inset.GetDouble()) : null,
                StripeBothSides = stripe == "both",
                // No vent unless asked: many series show none, and one drawn by default put a
                // cross on cans that have none (request 20261216-2340).
                Vent = vent switch { "cross" => VentShape.Cross, "y" => VentShape.Y, "k" => VentShape.K, _ => VentShape.None },
                SealRecess = package.Dims.TryGetValue("Hs", out Dimension seal) ? BodyGenerator.ToDim(seal) : null,
            }.Build(options);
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
    /// Builds a <c>to-220</c> body standing on its lead shoulders: the metal tab at the back (+X)
    /// with its mounting hole, the moulding in front of it, and each lead a shoulder (b1) above the
    /// board and the narrower lead (b) through it, cut 3.0 mm below the board (L − L1 when shorter).
    /// </summary>
    public static ComponentModel To220(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageGeometry g = Describe(new To220Family(), package);
        Dimension Given(string key) => package.Dims[key];
        double thick = Given("A").Nominal, width = Given("E").Nominal, z0 = g.Standoff, top = z0 + Given("D").Nominal;
        double tail = Math.Min(Given("L").Nominal - Given("L1").Nominal, BodyGenerator.BoardTail);
        double b = Given("b").Nominal, shoulder = package.Dims.TryGetValue("b1", out Dimension b1) ? Math.Max(b1.Nominal, b) : b;
        double halfY = Math.Max(width / 2, g.Points.Max(p => Math.Abs(p.Centre.Y)) + (shoulder / 2));
        var envelope = new Envelope(new Box3(new Vec3(-thick / 2, -halfY, -tail), new Vec3(thick / 2, halfY, top)));

        return ComponentBuilder.Custom("to-220", envelope, ctx =>
        {
            double tab = ctx.Positive("F", BodyGenerator.ToDim(Given("F"))), bare = ctx.Positive("H1", BodyGenerator.ToDim(Given("H1")));
            double c = ctx.Positive("c", BodyGenerator.ToDim(Given("c")));
            double back = thick / 2;

            Solid metal = Primitives.Box(new Vec3(back - tab, -width / 2, z0), new Vec3(back, width / 2, top), "tab");
            if (package.Dims.TryGetValue("P", out Dimension p))
            {
                double q = package.Dims.TryGetValue("Q", out Dimension qd) ? qd.Nominal : bare / 2;
                var axis = new Frame(new Vec3(back - tab - 0.1, 0, top - q), Vec3.UnitY, Vec3.UnitZ, Vec3.UnitX);
                Solid hole = Primitives.Cylinder(p.Nominal / 2, tab + 0.2, axis, "mounting hole");
                metal = ctx.Cosmetic("mounting hole", metal, s => s.Subtract(hole));
            }

            Solid mould = Primitives.Box(new Vec3(-back, -width / 2, z0), new Vec3(back - tab, width / 2, top - bare), "body");
            var part = new Part(name).Add("tab", metal, ctx.Palette.Tin).Add("body", mould, ctx.Palette.Epoxy);

            var terminals = new List<TerminalSpec>();
            foreach (PointTerminal pt in g.Points)
            {
                // The lead's outline seen from the front (Y across, Z up), extruded through its thickness.
                double y = pt.Centre.Y;
                StepProfile outline = shoulder > b + 1e-6
                    ? StepProfile.Begin(new Vec2(y - (b / 2), -tail)).LineTo(new Vec2(y + (b / 2), -tail)).LineTo(new Vec2(y + (b / 2), 0))
                        .LineTo(new Vec2(y + (shoulder / 2), 0)).LineTo(new Vec2(y + (shoulder / 2), z0)).LineTo(new Vec2(y - (shoulder / 2), z0))
                        .LineTo(new Vec2(y - (shoulder / 2), 0)).LineTo(new Vec2(y - (b / 2), 0)).Close()
                    : StepProfile.Begin(new Vec2(y - (b / 2), -tail)).LineTo(new Vec2(y + (b / 2), -tail)).LineTo(new Vec2(y + (b / 2), z0))
                        .LineTo(new Vec2(y - (b / 2), z0)).Close();
                string body = "lead " + pt.Designator;
                Solid lead = Feature.Extrude(outline, Workplane.YZ.Offset(pt.Centre.X - (c / 2)), c, new ExtrudeOptions(Name: body));
                part = part.Add(body, lead, ctx.Palette.Tin);
                terminals.Add(new TerminalSpec(pt.Designator, body, Seated: false));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>Half the X and Y size of the terminal built at a pad: a pin through a drilled pad, a thin plate under a surface-mount pad.</summary>
    private static (double X, double Y) TerminalHalfSize(Pad pad, Dim? givenPin)
    {
        if (pad.Drill is PadDrill drill)
        {
            double r = (givenPin?.Nominal ?? Math.Round(PinShareOfDrill * drill.Diameter, 3)) / 2;
            return (r, r);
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
