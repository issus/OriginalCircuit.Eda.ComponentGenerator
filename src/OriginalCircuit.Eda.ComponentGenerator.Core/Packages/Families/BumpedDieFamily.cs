using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

/// <summary>
/// A bare flip-chip die standing on round bumps and stadium-shaped solder bars placed one by one
/// (EPC's eGaN FETs; request 20261214-1000): a plain silicon block, its underside A1 above the board.
/// IPC-7351 (2005) has no land goals for bumped dies or solder bars, so the footprint is the
/// manufacturer's.
/// </summary>
public sealed class BumpedDieFamily : PackageFamily
{
    /// <summary>The most bumps and bars a die may have.</summary>
    public const int MaxBumps = 1024;

    /// <inheritdoc/>
    public override string Id => "die";

    /// <inheritdoc/>
    public override string Title => "Bumped die (flip-chip, solder bars)";

    /// <inheritdoc/>
    public override string Description =>
        "A bare die mounted face down on round bumps and stadium-shaped solder bars, as EPC's eGaN FETs: give each terminal in package.bumps (its number, centre, width, and for a bar its length and rotation). " +
        "The 3D model is a plain silicon block on its bumps and bars. IPC-7351 gives no land pattern for bumped dies, so give landPatterns.manufacturer (explicit pads: obround pads turned as the bars for stadium lands).";

    /// <inheritdoc/>
    public override string? ManufacturerOnly =>
        "IPC-7351 (2005) has no land goals for bumped (flip-chip) dies or solder bars: its area-array lands (14.4) are for collapsing balls on a grid; give the manufacturer's land pattern";

    /// <inheritdoc/>
    public override IReadOnlyList<DimensionSpec> Dimensions { get; } =
    [
        new("D", "Die length along Y"),
        new("E", "Die width along X"),
        new("A", "Seated height: from the board to the top of the die (maximum)"),
        new("A1", "Bump height: from the board to the die's underside"),
        new("A2", "Die thickness, a backside coating included, for the 3D model (default A - A1)", Required: false),
    ];

    /// <inheritdoc/>
    public override IReadOnlyList<ParameterSpec> Parameters { get; } =
    [
        new("bumpShape", ParameterType.String, "The round bumps' shape, for the 3D model: flat (low flat-topped bumps, as EPC's; the default) or ball (solder spheres). Bars are always flat.", Allowed: ["flat", "ball"]),
        new("markPad", ParameterType.String, "With package.body.pin1Dot: the pad whose corner of the die's top carries the orientation dot, as EPC marks the gate (default pad 1; the top-left corner without one)"),
    ];

    /// <inheritdoc/>
    protected override PackageGeometry? Build(PackageReader reader)
    {
        Dimension d = reader.Positive("D"), e = reader.Positive("E"), a = reader.Positive("A"), a1 = reader.Positive("A1");
        if (reader.Failed)
        {
            return null;
        }

        if (a1.Nominal >= a.Max)
        {
            reader.Issues.Error(reader.DimPath("A1"), "The bump height A1 must be less than the seated height A: the die stands above its bumps.");
        }

        if (reader.OptionalDim("A2") is { } die && (die.Min <= 0 || die.Nominal + a1.Nominal > a.Max + 1e-9))
        {
            reader.Issues.Error(reader.DimPath("A2"), "The die thickness A2 must be above zero, and A1 + A2 no more than the seated height A.");
        }

        string path = $"{reader.Path}.bumps";
        List<DieBumpDefinition> bumps = reader.Package.Bumps ?? [];
        if (bumps.Count is 0 or > MaxBumps)
        {
            reader.Issues.Error(path, $"A die stands on its bumps and bars: give 1 to {MaxBumps} in package.bumps.");
            return null;
        }

        // The orientation dot's pad (request 20261215-0100): one of the bumps, and only with a dot.
        if (reader.String("markPad") is string marked)
        {
            if (!bumps.Any(b => b.Number == marked))
            {
                reader.Issues.Error(reader.ParamPath("markPad"), $"markPad names the pad the orientation dot marks: no bump is numbered {marked}.");
            }
            else if (reader.Package.Body?.Pin1Dot != true && reader.Package.Body?.Pin1MarkDiameter is null)
            {
                reader.Issues.Warning(reader.ParamPath("markPad"), "markPad places the die's orientation dot, drawn only with package.body.pin1Dot: it is ignored.");
            }
        }

        var points = new List<PointTerminal>();
        var shapes = new List<(Vec2 A, Vec2 B, double Radius)>();
        for (int i = 0; i < bumps.Count; i++)
        {
            DieBumpDefinition bump = bumps[i];
            string bp = $"{path}[{i}]";
            if (string.IsNullOrWhiteSpace(bump.Number))
            {
                reader.Issues.Error($"{bp}.number", "A bump needs a pad number.");
            }

            if (!double.IsFinite(bump.X) || !double.IsFinite(bump.Y) || !(bump.Width > 0 && double.IsFinite(bump.Width)))
            {
                reader.Issues.Error(bp, "A bump needs a finite centre (x, y) and a width greater than zero.");
                continue;
            }

            if (bump.Length is double length && !(length >= bump.Width - 1e-9 && double.IsFinite(length)))
            {
                reader.Issues.Error($"{bp}.length", $"A bar's length ({PackageReader.F(length)}) is overall, its rounded ends included: at least its width ({PackageReader.F(bump.Width)}).");
                continue;
            }

            if (bump.Rotation is double turn && (!double.IsFinite(turn) || bump.Length is null))
            {
                reader.Issues.Error($"{bp}.rotation", bump.Length is null ? "A round bump has no rotation: give length for a bar." : "The rotation must be a finite number of degrees.");
                continue;
            }

            // The terminal as its centre line and radius: a bar's straight run between its round ends.
            double r = bump.Width / 2, run = ((bump.Length ?? bump.Width) / 2) - r;
            double rad = (bump.Rotation ?? 0) * Math.PI / 180;
            var c = new Vec2(bump.X, bump.Y);
            var along = new Vec2(Math.Cos(rad) * run, Math.Sin(rad) * run);
            (Vec2 A, Vec2 B, double Radius) shape = (c - along, c + along, r);

            // Wholly on the die: each end's round within the die's outline.
            double hx = e.Nominal / 2, hy = d.Nominal / 2;
            if (new[] { shape.A, shape.B }.Any(p => Math.Abs(p.X) + r > hx + 1e-6 || Math.Abs(p.Y) + r > hy + 1e-6))
            {
                reader.Issues.Error(bp, $"Bump {bump.Number} at ({PackageReader.F(bump.X)}, {PackageReader.F(bump.Y)}) runs past the die's edge ({PackageReader.F(e.Nominal)} x {PackageReader.F(d.Nominal)}).");
                continue;
            }

            int clash = shapes.FindIndex(s => Polygon2.SegmentsDistance(s.A, s.B, shape.A, shape.B) < s.Radius + shape.Radius - 1e-6);
            if (clash >= 0)
            {
                reader.Issues.Error(bp, $"Bump {bump.Number} overlaps bump {bumps[clash].Number} (package.bumps[{clash}]): they would be one piece of solder.");
                continue;
            }

            shapes.Add(shape);
            points.Add(new PointTerminal(bump.Number, c));
        }

        return reader.Failed ? null : new PackageGeometry(Id, e, d, a.Max, []) { Points = points, Standoff = a1.Nominal };
    }
}
