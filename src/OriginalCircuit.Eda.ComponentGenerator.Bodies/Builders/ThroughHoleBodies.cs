using System.Globalization;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Modeling;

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
