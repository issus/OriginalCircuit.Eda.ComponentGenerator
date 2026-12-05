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
        Dim? givenTail = package.Dims.TryGetValue("L", out Dimension l) ? new Dim(l.Max) : null;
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

    /// <summary>Builds a <c>radial</c> body: a cylinder standing on the board with a lead out of the bottom under each hole.</summary>
    public static ComponentModel Radial(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        PackageGeometry g = Describe(new RadialFamily(), package);
        Dimension b = package.Dims["b"];
        Dim? givenTail = package.Dims.TryGetValue("L", out Dimension l) ? new Dim(l.Max) : null;
        double radius = g.BodyLength.Nominal / 2, height = g.Height, standoff = g.Standoff;
        double tailBound = givenTail?.Nominal ?? AssumedTail;
        var envelope = new Envelope(new Box3(new Vec3(-radius, -radius, -tailBound), new Vec3(radius, radius, height)));

        return ComponentBuilder.Custom("radial", envelope, ctx =>
        {
            double lead = ctx.Positive("b", BodyGenerator.ToDim(b)) / 2;
            double tail = ctx.Use("L", givenTail, AssumedTail, "typical lead length below the board");
            Solid can = Primitives.Cylinder(radius, height - standoff, null, "body").Translated(new Vec3(0, 0, standoff));
            var part = new Part(name).Add("body", can, ctx.Palette.Epoxy);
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
        Dim? givenTail = package.Dims.TryGetValue("L1", out Dimension l1) ? new Dim(l1.Max) : null;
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
            double band = g.Polarised ? Math.Round(BandShare * length, 3) : 0;
            if (band > 0)
            {
                part = part.Add("band", Primitives.Cylinder(radius, band, AlongX(-length / 2), "band"), ctx.Palette.Band);
            }

            part = part.Add("body", Primitives.Cylinder(radius, length - band, AlongX((-length / 2) + band), "body"), ctx.Palette.Epoxy);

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
