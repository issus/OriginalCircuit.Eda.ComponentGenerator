using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Modeling;
using StepProfile = OriginalCircuit.Mech.STEP.Modeling.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>
/// Ball grid array bodies, built with the STEP library's <see cref="ComponentBuilder.Custom"/>
/// (it has no area-array template): balls on a substrate under a moulded cap, or on a bare die
/// for wafer-level packages. Built in IPC zero orientation with A1 at the top left, Z = 0 on the
/// seating plane.
/// </summary>
public static class AreaArrayBodies
{
    /// <summary>A bare silicon die's colour (wafer-level packages).</summary>
    public static Appearance Silicon { get; } = Appearance.FromHex("#2B2E36", "silicon die");

    /// <summary>The substrate's share of the height above the balls, when moulded.</summary>
    private const double SubstrateShare = 0.35;

    /// <summary>The thickest substrate assumed (mm).</summary>
    private const double MaxSubstrate = 0.36;

    /// <summary>How deep the printed pin-1 mark is inlaid (mm).</summary>
    private const double MarkDepth = 0.01;

    /// <summary>Builds the body of a <c>bga</c> definition.</summary>
    /// <exception cref="ArgumentException">The definition does not describe a ball grid.</exception>
    public static ComponentModel Bga(PackageDefinition package, string name, ComponentBuildOptions options, IReadOnlyList<OriginalCircuit.Eda.ComponentGenerator.Model.Pad> pads)
    {
        ArgumentNullException.ThrowIfNull(package);
        var issues = new IssueList();
        PackageGeometry geometry = new BgaFamily().Describe(package, issues)
            ?? throw new ArgumentException("The ball grid could not be read: " + string.Join("; ", issues.All.Select(i => i.Message)));
        BallGrid grid = geometry.Grid!;
        double length = geometry.BodyLength.Nominal, width = geometry.BodyWidth.Nominal, height = geometry.Height;
        bool waferLevel = package.Params is not null && package.Params.TryGetValue("kind", out System.Text.Json.JsonElement k)
            && k.ValueKind == System.Text.Json.JsonValueKind.String && k.GetString() == "wafer-level";

        return ComponentBuilder.Custom("bga", Envelope.Centred(length, width, height), ctx =>
        {
            double ballHeight = ctx.Use("A1", new Dim(grid.BallHeight));
            double ball = ctx.Positive("b", BodyGenerator.ToDim(grid.BallDiameter));
            if (ballHeight >= height)
            {
                throw new ArgumentException($"The balls ({ballHeight} mm) are as high as the package ({height} mm): check A and A1.");
            }

            Palette palette = ctx.Palette;
            double z = ballHeight;
            var part = new Part(name);
            Solid top;
            Appearance topColour;
            string topName = waferLevel ? "die" : "mould";
            if (waferLevel)
            {
                top = Primitives.Box(new Vec3(-length / 2, -width / 2, z), new Vec3(length / 2, width / 2, height), topName);
                topColour = Silicon;
            }
            else
            {
                double substrate = ctx.Derive("substrate", Math.Round(Math.Min(MaxSubstrate, SubstrateShare * (height - z)), 3), "typical BT substrate: 35% of the height above the balls, at most 0.36 mm");
                part = part.Add("substrate", Primitives.Box(new Vec3(-length / 2, -width / 2, z), new Vec3(length / 2, width / 2, z + substrate), "substrate"), palette.Substrate);
                top = Primitives.Box(new Vec3(-length / 2, -width / 2, z + substrate), new Vec3(length / 2, width / 2, height), topName);
                topColour = palette.Epoxy;
            }

            // The pin-1 mark: a dot printed on the top over the A1 corner, inlaid into the top body.
            double dot = Math.Round(Math.Clamp(0.1 * Math.Min(length, width), 0.2, 0.8), 3);
            double inset = Math.Max(dot, Math.Min(grid.Pitch, 0.1 * Math.Min(length, width)));
            Solid? mark = null;
            if (ctx.FullDetail && dot + inset < Math.Min(length, width) / 2)
            {
                Solid dotSolid = Primitives.Cylinder(dot / 2, MarkDepth, null, "pin 1 mark").Translated(new Vec3(-(length / 2) + inset, (width / 2) - inset, height - MarkDepth));
                Solid cut = ctx.Cosmetic("pin 1 mark", top, t => t.Subtract(dotSolid));
                if (!ReferenceEquals(cut, top))
                {
                    top = cut;
                    mark = dotSolid;
                }
            }

            part = part.Add(topName, top, topColour);
            if (mark is not null)
            {
                part = part.Add("pin 1 mark", mark, palette.Marking);
            }

            Solid shape = Ball(ball / 2, ballHeight, ctx);
            var terminals = new List<TerminalSpec>();
            foreach (PointTerminal b in geometry.Points)
            {
                string body = "ball " + b.Designator;
                part = part.Add(body, shape.Translated(new Vec3(b.Centre.X, b.Centre.Y, 0)), palette.Tin);
                terminals.Add(new TerminalSpec(b.Designator, body));
            }

            return (part, terminals);
        }, options);
    }

    /// <summary>
    /// A collapsed solder ball: a sphere of the ball's radius cut flat at the seating plane and at
    /// the package underside (its centre midway), or a cylinder when the balls are too tall to be
    /// a truncated sphere or at simplified detail.
    /// </summary>
    private static Solid Ball(double radius, double height, BuildContext ctx)
    {
        double half = height / 2;
        if (!ctx.FullDetail || half >= radius * 0.98)
        {
            return Primitives.Cylinder(radius * 0.9, height, null, "ball");
        }

        double flat = Math.Sqrt((radius * radius) - (half * half));
        StepProfile meridian = StepProfile.Begin(Vec2.Zero).LineTo(new Vec2(flat, 0), "contact")
            .ArcTo(new Vec2(flat, height), new Vec2(0, half), name: "ball")
            .LineTo(new Vec2(0, height), "top").Close("axis");
        return Feature.Revolve(meridian, Workplane.XZ, Vec2.Zero, Vec2.UnitY, name: "ball");
    }
}
