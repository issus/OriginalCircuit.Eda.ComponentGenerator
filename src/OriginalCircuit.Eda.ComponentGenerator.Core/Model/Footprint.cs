using OriginalCircuit.Eda.ComponentGenerator.Geometry;

namespace OriginalCircuit.Eda.ComponentGenerator.Model;

/// <summary>Which land pattern a footprint is.</summary>
public enum FootprintVariant
{
    /// <summary>The manufacturer's recommended land pattern.</summary>
    Manufacturer,

    /// <summary>IPC-7351 least material condition (density level C).</summary>
    IpcLeast,

    /// <summary>IPC-7351 nominal material condition (density level B).</summary>
    IpcNominal,

    /// <summary>IPC-7351 most material condition (density level A).</summary>
    IpcMost,
}

/// <summary>Helpers for <see cref="FootprintVariant"/>.</summary>
public static class FootprintVariants
{
    /// <summary>Every variant, in the order footprints are written to a library.</summary>
    public static IReadOnlyList<FootprintVariant> All { get; } =
        [FootprintVariant.Manufacturer, FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost];

    /// <summary>The variant's manifest identifier ("mfr", "ipc-l", "ipc-n", "ipc-m").</summary>
    public static string Id(this FootprintVariant variant) => variant switch
    {
        FootprintVariant.Manufacturer => "mfr",
        FootprintVariant.IpcLeast => "ipc-l",
        FootprintVariant.IpcNominal => "ipc-n",
        _ => "ipc-m",
    };

    /// <summary>The IPC density letter (L, N, M), or null for the manufacturer pattern.</summary>
    public static char? DensityLetter(this FootprintVariant variant) => variant switch
    {
        FootprintVariant.IpcLeast => 'L',
        FootprintVariant.IpcNominal => 'N',
        FootprintVariant.IpcMost => 'M',
        _ => null,
    };
}

/// <summary>
/// The 3D body of a footprint: a STEP model placed on the footprint, and the outline and heights
/// the PCB editor uses for clearance checks.
/// </summary>
/// <param name="ModelName">The model's file name ("TI SOT-23-6 DBV0006A.step").</param>
/// <param name="StepText">The STEP file's text.</param>
/// <param name="Outline">The body's footprint outline on the board, counter-clockwise.</param>
/// <param name="StandoffHeight">The height of the body's underside above the board.</param>
/// <param name="OverallHeight">The height of the body's top above the board.</param>
public sealed record FootprintBody(string ModelName, string StepText, IReadOnlyList<Vec2> Outline, double StandoffHeight, double OverallHeight)
{
    /// <summary>The model's rotation about Z, degrees counter-clockwise.</summary>
    public double RotationZ { get; init; }

    /// <summary>Where the model's origin sits on the footprint.</summary>
    public Vec2 Offset { get; init; }

    /// <summary>The body colour shown when the model is not rendered, as 0xRRGGBB.</summary>
    public int Colour { get; init; } = 0x404040;

    /// <summary>How opaque Altium draws the body, 0 to 1 (BodyOpacity3D): below 1 for an LED's lens.</summary>
    public double Opacity { get; init; } = 1;

    /// <summary>
    /// Translucent parts of the model (an LED's tinted lens) as bodies of their own, placed with this
    /// one. Altium sets opacity per body and ignores a STEP file's transparency, so a lens drawn in
    /// the same model shows solid (request 20261214-0900).
    /// </summary>
    public IReadOnlyList<FootprintBody> Lenses { get; init; } = [];

    /// <summary>The body turned by <paramref name="rotation"/> about the footprint origin.</summary>
    public FootprintBody Rotated(Rotation rotation) => this with
    {
        Outline = Outline.Select(rotation.Apply).ToList(),
        Offset = rotation.Apply(Offset),
        RotationZ = Geometry.Rotation.FromDegrees(RotationZ + rotation.Degrees).Degrees,
        Lenses = [.. Lenses.Select(l => l.Rotated(rotation))],
    };
}

/// <summary>An EDA-neutral footprint (land pattern) with its graphics and 3D body.</summary>
/// <param name="Name">The footprint name.</param>
/// <param name="Variant">Which land pattern it is.</param>
public sealed record Footprint(string Name, FootprintVariant Variant)
{
    /// <summary>A one-line description.</summary>
    public string Description { get; init; } = "";

    /// <summary>The component's overall height above the board.</summary>
    public double Height { get; init; }

    /// <summary>The pads.</summary>
    public IReadOnlyList<Pad> Pads { get; init; } = [];

    /// <summary>The graphics on every non-copper layer (and any copper shapes).</summary>
    public IReadOnlyList<FootprintGraphic> Graphics { get; init; } = [];

    /// <summary>The 3D body, if any.</summary>
    public FootprintBody? Body { get; init; }

    /// <summary>The footprint turned by <paramref name="rotation"/> about its origin.</summary>
    public Footprint Rotated(Rotation rotation) => rotation.Degrees == 0 ? this : this with
    {
        Pads = Pads.Select(p => p.Rotated(rotation)).ToList(),
        Graphics = Graphics.Select(g => g.Rotated(rotation)).ToList(),
        Body = Body?.Rotated(rotation),
    };

    /// <summary>The graphics on <paramref name="layer"/>.</summary>
    public IEnumerable<FootprintGraphic> On(FootprintLayer layer) => Graphics.Where(g => g.Layer == layer);
}
