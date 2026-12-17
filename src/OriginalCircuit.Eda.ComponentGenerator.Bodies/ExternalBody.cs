using System.Globalization;
using System.Security.Cryptography;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using OriginalCircuit.Mech.STEP.Core;
using OriginalCircuit.Mech.STEP.Schema;
using OriginalCircuit.Mech.STEP.Tessellation;
using StepMatrix = OriginalCircuit.Mech.STEP.Geometry.Matrix4;
using StepVec3 = OriginalCircuit.Mech.STEP.Geometry.Vec3;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies;

/// <summary>Where an externally modelled body came from, for the report and the manifest.</summary>
/// <param name="Path">The path the definition gives (package.body.model).</param>
/// <param name="Sha256">The SHA-256 of the file as supplied, lower-case hex.</param>
/// <param name="Bytes">The file's size.</param>
public sealed record ExternalModelInfo(string Path, string Sha256, long Bytes);

/// <summary>
/// A 3D body modelled outside the generator and supplied as a STEP file (package.body.model), in
/// place of the family's template. It is embedded as written. It must follow the same conventions
/// as the template bodies: IPC zero orientation, origin at the footprint origin (the body centre),
/// Z = 0 on the board surface, +Z up. Its bounding box is measured and checked against the package,
/// and a model that does not fit (turned, off centre, floating, or in the wrong units) is warned about.
/// </summary>
public static class ExternalBody
{
    /// <summary>The largest model accepted, in bytes.</summary>
    public const int MaxBytes = 32 * 1024 * 1024;

    /// <summary>How far the model may stray from the package's extent before it is warned about (mm).</summary>
    private const double FitTolerance = 0.25;

    /// <summary>How far the model's underside may sit from the board surface (mm).</summary>
    private const double SeatingTolerance = 0.05;

    /// <summary>Reads, measures and checks the model; null with an error at package.body.model when it cannot be used.</summary>
    /// <param name="bytes">The STEP file.</param>
    /// <param name="path">The path the definition gives, for the report.</param>
    /// <param name="modelName">The model's name in the footprints.</param>
    /// <param name="geometry">The package, to check the model against.</param>
    /// <param name="issues">Collects problems.</param>
    public static BodyResult? Load(byte[] bytes, string path, string modelName, PackageGeometry geometry, IssueList issues)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        ArgumentNullException.ThrowIfNull(path);
        ArgumentNullException.ThrowIfNull(modelName);
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(issues);
        const string at = "package.body.model";
        if (bytes.Length == 0 || bytes.Length > MaxBytes)
        {
            issues.Error(at, bytes.Length == 0 ? "The body model file is empty." : $"The body model is larger than {MaxBytes / (1024 * 1024)} MB.");
            return null;
        }

        StepFile file;
        try
        {
            file = StepFile.ParseBytes(bytes);
        }
        catch (StepParseException ex)
        {
            issues.Error(at, $"The body model is not a readable STEP file: {ex.Message}");
            return null;
        }

        (double scale, string unit) = LengthUnit(file);
        StepVec3 min, max;
        int unmeasured;
        try
        {
            var tessellator = new Tessellator(new StepModel(file));
            SceneNode scene = tessellator.TessellateScene();
            unmeasured = tessellator.UnsupportedFaceCount;
            if (Bounds(scene) is not { } box)
            {
                issues.Error(at, "The body model has no solid geometry to embed.");
                return null;
            }

            (min, max) = box;
        }
#pragma warning disable CA1031 // The model is untrusted input to a third-party reader: any failure is the file's, reported, never thrown.
        catch (Exception ex) when (ex is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            issues.Error(at, $"The body model's geometry could not be read: {ex.Message}");
            return null;
        }

        min = new StepVec3(min.X * scale, min.Y * scale, min.Z * scale);
        max = new StepVec3(max.X * scale, max.Y * scale, max.Z * scale);
        var notes = new List<string>();
        string sha = Convert.ToHexStringLower(SHA256.HashData(bytes));
        notes.Add(string.Create(CultureInfo.InvariantCulture, $"external model {path} ({bytes.Length} bytes, SHA-256 {sha}) in place of the {geometry.Family} template; terminals not checked against the lands"));
        notes.Add(string.Create(CultureInfo.InvariantCulture, $"external model extent X {min.X:0.###} to {max.X:0.###}, Y {min.Y:0.###} to {max.Y:0.###}, Z {min.Z:0.###} to {max.Z:0.###} mm{(unit == "mm" ? "" : $" (modelled in {unit})")}"));
        if (unmeasured > 0)
        {
            issues.Warning(at, $"{unmeasured} faces of the body model could not be measured, so its extent may be incomplete.");
        }

        Check(min, max, geometry, issues, notes);
        (string? opaque, IReadOnlyList<BodyLens> lenses) = SplitLenses(file, scale, notes);
        return new BodyResult(modelName, file.ToText(), Math.Round(max.Z, 6), [], notes)
        {
            External = new ExternalModelInfo(path, sha, bytes.Length),
            OpaqueStepText = opaque,
            Lenses = lenses,
        };
    }

    /// <summary>
    /// The model's translucent solids (a lens a body.cs tinted with LedLensBands) split off, one model
    /// per transparency, as the template bodies are: Altium sets opacity per body and ignores the
    /// STEP file's transparency (request 20261214-0900). (null, []) when nothing is translucent, all
    /// of it is, or the file's structure can't be split (then it stays one body, and the report says why).
    /// </summary>
    private static (string? Opaque, IReadOnlyList<BodyLens> Lenses) SplitLenses(StepFile file, double scale, List<string> notes)
    {
        TranslucencySplit split;
        try
        {
            split = StepTranslucency.Split(file);
        }
#pragma warning disable CA1031 // As above: the model is untrusted, and a failed split only keeps it whole.
        catch (Exception ex) when (ex is not OutOfMemoryException)
#pragma warning restore CA1031
        {
            notes.Add($"external model kept as one body: its translucent parts could not be split off ({ex.Message})");
            return (null, []);
        }

        if (split.Note is string why)
        {
            notes.Add($"external model kept as one body: {why}");
        }

        if (split.Opaque is null || split.Translucent.Count == 0)
        {
            return (null, []);
        }

        var lenses = split.Translucent.Select((t, i) => new BodyLens(
            i == 0 ? "lens" : string.Create(CultureInfo.InvariantCulture, $"lens {i + 1}"),
            t.File.ToText(),
            Math.Round(1 - t.Transparency, 3),
            (Math.Round(t.Bounds.Min.X * scale, 6), Math.Round(t.Bounds.Min.Y * scale, 6), Math.Round(t.Bounds.Min.Z * scale, 6)),
            (Math.Round(t.Bounds.Max.X * scale, 6), Math.Round(t.Bounds.Max.Y * scale, 6), Math.Round(t.Bounds.Max.Z * scale, 6)))).ToList();
        return (split.Opaque.ToText(), lenses);
    }

    /// <summary>Warns when the model's extent does not fit the package.</summary>
    private static void Check(StepVec3 min, StepVec3 max, PackageGeometry geometry, IssueList issues, List<string> notes)
    {
        const string at = "package.body.model";
        static string F(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        if (min.Z > SeatingTolerance)
        {
            issues.Warning(at, $"The body model's underside is {F(min.Z)} mm above the board: Z = 0 is the board surface.");
        }
        else if (min.Z < -SeatingTolerance)
        {
            notes.Add($"external model reaches {F(-min.Z)} mm below the board surface (through-hole leads)");
        }

        if (max.Z > geometry.Height + FitTolerance)
        {
            issues.Warning(at, $"The body model is {F(max.Z)} mm high, taller than the package's {F(geometry.Height)} mm: check its units and that +Z is up.");
        }
        else if (max.Z < geometry.Height / 2)
        {
            issues.Warning(at, $"The body model is {F(max.Z)} mm high, under half the package's {F(geometry.Height)} mm: check its units and that +Z is up.");
        }

        // The model should cover the body and stay within the body and the lead tips.
        Rect2 model = new(new Vec2(min.X, min.Y), new Vec2(max.X, max.Y));
        Rect2 body = geometry.BodyRect;
        Rect2 extent = Extent(geometry).Inflate(FitTolerance);
        bool covers = Inside(model.Inflate(FitTolerance), body);
        bool within = Inside(extent, model);
        if (covers && within)
        {
            return;
        }

        Rect2 turned = new(new Vec2(min.Y, min.X), new Vec2(max.Y, max.X));
        if (Inside(turned.Inflate(FitTolerance), body) && Inside(extent, turned))
        {
            issues.Warning(at, "The body model looks turned a quarter turn: model it in IPC zero orientation, as the footprint is drawn before its rotation.");
        }
        else if (!covers)
        {
            issues.Warning(at, $"The body model ({F(model.Width)} x {F(model.Height)} mm, centred at {F((min.X + max.X) / 2)}, {F((min.Y + max.Y) / 2)}) does not cover the body ({F(body.Width)} x {F(body.Height)} mm at the origin): check its units, orientation and origin.");
        }
        else
        {
            issues.Warning(at, $"The body model reaches X {F(min.X)} to {F(max.X)}, Y {F(min.Y)} to {F(max.Y)} mm, past the package's body and leads: check its origin and orientation.");
        }
    }

    private static bool Inside(Rect2 outer, Rect2 inner) => outer.Contains(inner.Min) && outer.Contains(inner.Max);

    /// <summary>
    /// The package's extent in plan: the body at its largest, the lead tips, and the through-hole
    /// leads at their holes (an axial part's formed leads reach past its body to the hole spacing).
    /// </summary>
    private static Rect2 Extent(PackageGeometry geometry)
    {
        Rect2 r = geometry.BodyMaxRect;
        foreach (LeadRow row in geometry.Rows)
        {
            double tip = row.TipDistance.Max + Vec2.Dot(row.Origin, row.Side.Outward());
            r = row.Side switch
            {
                PackageSide.Left => r.Union(new Rect2(new Vec2(-tip, r.Min.Y), new Vec2(r.Min.X, r.Max.Y))),
                PackageSide.Right => r.Union(new Rect2(new Vec2(r.Max.X, r.Min.Y), new Vec2(tip, r.Max.Y))),
                PackageSide.Bottom => r.Union(new Rect2(new Vec2(r.Min.X, -tip), new Vec2(r.Max.X, r.Min.Y))),
                _ => r.Union(new Rect2(new Vec2(r.Min.X, r.Max.Y), new Vec2(r.Max.X, tip))),
            };
        }

        double lead = (geometry.HoleLead?.Width.Max ?? 0) / 2;
        foreach (PointTerminal p in geometry.Points)
        {
            r = r.Union(new Rect2(new Vec2(p.Centre.X - lead, p.Centre.Y - lead), new Vec2(p.Centre.X + lead, p.Centre.Y + lead)));
        }

        // The part's declared reach (package.outline, a right-angle header's insulator and posts):
        // a model filling it is within the part (request 20261217-2310, Same Sky TS21).
        if (geometry.Extent is Rect2 reach)
        {
            r = r.Union(reach);
        }

        return r;
    }

    /// <summary>
    /// The file's length unit as millimetres per model unit: the SI_UNIT or CONVERSION_BASED_UNIT
    /// record of its LENGTH_UNIT. Millimetres when the file names none.
    /// </summary>
    private static (double Scale, string Unit) LengthUnit(StepFile file)
    {
        foreach (StepEntity e in file.Entities)
        {
            if (!e.Records.Any(r => r.Keyword == "LENGTH_UNIT"))
            {
                continue;
            }

            if (e.Records.FirstOrDefault(r => r.Keyword == "SI_UNIT") is { } si)
            {
                string text = si.ToString();
                return text.Contains(".MILLI.", StringComparison.Ordinal) ? (1, "mm")
                    : text.Contains(".CENTI.", StringComparison.Ordinal) ? (10, "cm")
                    : text.Contains(".MICRO.", StringComparison.Ordinal) ? (0.001, "µm")
                    : (1000, "m");
            }

            if (e.Records.FirstOrDefault(r => r.Keyword == "CONVERSION_BASED_UNIT") is { } conversion)
            {
                string text = conversion.ToString().ToUpperInvariant();
                return text.Contains("INCH", StringComparison.Ordinal) ? (25.4, "inches")
                    : text.Contains("MIL", StringComparison.Ordinal) || text.Contains("THOU", StringComparison.Ordinal) ? (0.0254, "mils")
                    : text.Contains("FOOT", StringComparison.Ordinal) ? (304.8, "feet")
                    : (1, "mm");
            }
        }

        return (1, "mm");
    }

    /// <summary>The bounding box of every mesh in the scene, in world coordinates; null when there is none.</summary>
    private static (StepVec3 Min, StepVec3 Max)? Bounds(SceneNode scene)
    {
        double minX = double.MaxValue, minY = double.MaxValue, minZ = double.MaxValue;
        double maxX = double.MinValue, maxY = double.MinValue, maxZ = double.MinValue;
        bool any = false;
        var stack = new Stack<(SceneNode Node, StepMatrix Parent)>();
        stack.Push((scene, StepMatrix.Identity));
        while (stack.Count > 0)
        {
            (SceneNode node, StepMatrix parent) = stack.Pop();
            StepMatrix world = parent * node.Transform;
            if (node.Mesh is { } mesh)
            {
                foreach (StepVec3 local in mesh.Positions)
                {
                    StepVec3 p = world.TransformPoint(local);
                    any = true;
                    minX = Math.Min(minX, p.X); minY = Math.Min(minY, p.Y); minZ = Math.Min(minZ, p.Z);
                    maxX = Math.Max(maxX, p.X); maxY = Math.Max(maxY, p.Y); maxZ = Math.Max(maxZ, p.Z);
                }
            }

            foreach (SceneNode child in node.Children)
            {
                stack.Push((child, world));
            }
        }

        return any ? (new StepVec3(minX, minY, minZ), new StepVec3(maxX, maxY, maxZ)) : null;
    }
}
