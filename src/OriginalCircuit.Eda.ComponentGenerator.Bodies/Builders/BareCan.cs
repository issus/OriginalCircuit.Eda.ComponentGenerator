using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Geometry;
using OriginalCircuit.Mech.STEP.Modeling;
using StepProfile = OriginalCircuit.Mech.STEP.Modeling.Profile;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>
/// A bare aluminium radial can, as through-hole polymer capacitors are (params.can: bare; request
/// 20261224-0745): a flat top out to the can's rounded edge, a crimped neck near the base, and below
/// it the can's rolled end with the rubber seal set back inside. The STEP library's radial template
/// draws the top with its printed mark and vent, the seal and the leads, straight or formed; its
/// sleeve, which a bare can has not got, is replaced by the can's own wall.
/// </summary>
/// <param name="Template">The template with the part's sizes, leads, mark and vent. Its sleeve's sizes are set here.</param>
internal sealed record BareCan(RadialCapacitor Template)
{
    /// <summary>The radius of the can's top edge, or null for the default.</summary>
    public double? TopRound { get; init; }

    /// <summary>How deep the crimped neck is, or null for the default.</summary>
    public double? CrimpDepth { get; init; }

    /// <summary>The height of the neck's middle above the can's base, or null for the default.</summary>
    public double? CrimpHeight { get; init; }

    /// <summary>The width of the can's rolled end, seen from below, or null for the default.</summary>
    public double? RimWidth { get; init; }

    /// <summary>A satin aluminium can.</summary>
    private static readonly Appearance Satin = Appearance.FromHex("#C8CCD0", "bare aluminium can");

    /// <summary>How far each of the neck's arcs turns from the can's side: 60 degrees.</summary>
    private const double NeckTurn = Math.PI / 3;

    /// <summary>Builds the can.</summary>
    /// <param name="options">The build options.</param>
    /// <param name="painted">Whether the definition gives the can's colour, which the palette then has for a sleeve.</param>
    public ComponentModel Build(ComponentBuildOptions options, bool painted)
    {
        Palette palette = options.Palette ?? Palette.Default;
        options = options with { Palette = palette with { Aluminium = painted ? palette.Sleeve : Satin } };
        double dia = Template.D.Nominal, length = Template.L.Nominal, gap = Template.Standoff?.Nominal ?? 0, r = dia / 2;

        // The defaults scale with the diameter, judged by eye from the seven product photos in the
        // request, not taken from a drawing; the report lists each as assumed.
        double round = TopRound ?? Math.Round(Math.Clamp(0.06 * dia, 0.3, 0.8), 2);
        double depth = CrimpDepth ?? Math.Round(0.06 * dia, 2);
        double rim = RimWidth ?? Math.Round(0.09 * dia, 2);
        double recess = Template.SealRecess?.Nominal ?? Math.Round(0.06 * dia, 2);

        // The neck is three arcs of the crimp's depth in radius, tangent to each other and to the side.
        double half = 2 * depth * Math.Sin(NeckTurn);
        double neck = CrimpHeight ?? Math.Round((rim / 2) + (0.06 * dia) + half, 2);
        if (!(round > 0) || !(depth > 0) || !(rim > 0) || !(round < r / 2) || !(depth < r / 2) || !(rim < r / 2))
        {
            throw new ArgumentException(FormattableString.Invariant($"a bare can's top round ({round}), crimp depth ({depth}) and rolled end ({rim}) must each be over zero and under a quarter of its diameter ({dia})."));
        }

        if (!(neck - half >= (rim / 2) - 1e-9) || !(neck + half < length - round))
        {
            throw new ArgumentException(FormattableString.Invariant($"a bare can's crimp ({Math.Round(2 * half, 3)} high, its middle {neck} above the base) must fit between the can's rolled end ({rim / 2}) and its top edge ({Math.Round(length - round, 3)})."));
        }

        double pitch = Template.F.Nominal, wire = Template.LeadDiameter.Nominal;
        if ((pitch / 2) + (wire / 2) > r - rim + 1e-9)
        {
            throw new ArgumentException(FormattableString.Invariant($"leads ϕ{wire} at pitch {pitch} must come out of the seal inside a bare can's rolled end (ϕ{Math.Round(dia - (2 * rim), 3)})."));
        }

        // The template's top flush with its lip, which ends where the can's edge starts to round, and
        // its seal as wide as the rolled end leaves open.
        ComponentModel drawn = (Template with
        {
            TopRound = new Dim(0), TopRim = new Dim(round), TopRecess = new Dim(0),
            BottomRound = new Dim(0), BottomRim = new Dim(rim), SealRecess = new Dim(recess), GrooveRadius = new Dim(0),
        }).Build(options);
        Solid top = drawn.Body("top"), seal = drawn.Body("seal");
        double floor = seal.Bounds.Max.Z - gap, under = top.Bounds.Min.Z - gap;

        return ComponentBuilder.Custom("radial", drawn.Envelope, ctx =>
        {
            void Assume(string name, double? given, double used, string note) => ctx.Use(name, given is double v ? new Dim(v) : null, used, note);
            Assume("top round", TopRound, round, "6 % of the diameter, 0.3 to 0.8");
            Assume("crimp depth", CrimpDepth, depth, "6 % of the diameter");
            Assume("crimp height", CrimpHeight, neck, "just over the rolled end");
            Assume("rim width", RimWidth, rim, "the rolled end, 9 % of the diameter");
            Assume("seal recess", Template.SealRecess?.Nominal, recess, "6 % of the diameter");

            // What the template assumed for the parts it drew: the leads, the mark and the vent.
            foreach (UsedDimension d in drawn.Report.Assumptions)
            {
                ctx.Use(d.Name, d.Value, d.Unit);
            }

            foreach (string warning in drawn.Report.Warnings)
            {
                ctx.Warn(warning);
            }

            // The can's outline, x from the axis and y up from its base: over the seal, round the
            // rolled end, up the neck and the side, and over the edge to the template's top.
            double mouth = r - rim, turn = depth * Math.Cos(NeckTurn), rise = depth * Math.Sin(NeckTurn);
            StepProfile outline = StepProfile.Begin(new Vec2(0, floor)).LineTo(new Vec2(mouth, floor), "floor")
                .LineTo(new Vec2(mouth, rim / 2), "mouth")
                .ArcTo(new Vec2(r, rim / 2), new Vec2(r - (rim / 2), rim / 2), name: "rolled end")
                .LineTo(new Vec2(r, neck - half), "bead")
                .ArcTo(new Vec2(r - depth + turn, neck - rise), new Vec2(r - depth, neck - half), name: "neck")
                .ArcTo(new Vec2(r - depth + turn, neck + rise), new Vec2(r, neck), clockwise: true, name: "neck")
                .ArcTo(new Vec2(r, neck + half), new Vec2(r - depth, neck + half), name: "neck")
                .LineTo(new Vec2(r, length - round), "side")
                .ArcTo(new Vec2(r - round, length), new Vec2(r - round, length - round), name: "edge")
                .LineTo(new Vec2(r - round, under), "top's edge").LineTo(new Vec2(0, under), "top's floor").Close("axis");
            Solid can = Feature.Revolve(outline, Workplane.XZ, Vec2.Zero, Vec2.UnitY, name: "can");

            // One solid with the top: as two bodies they meet on a circle that each is faceted along
            // in its own way, which shows as gaps round the top.
            Part part = new Part(drawn.Part.Name).Add("can", can.Translated(new Vec3(0, 0, gap)).Union(top), ctx.Palette.Aluminium);
            foreach (PartBody body in drawn.Part.Bodies.Where(b => b.Name is not ("sleeve" or "top")))
            {
                part = part.Add(body.Name, body.Solid, body.Solid.Appearance);
            }

            return (part, [.. drawn.Terminals.Select(t => new TerminalSpec(t.Name, t.Body, t.Function, Contact: t.SeatingContact[0]))]);
        }, options);
    }
}
