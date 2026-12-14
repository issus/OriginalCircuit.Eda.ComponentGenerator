using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Mech.STEP.Components;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;
using StepMounting = OriginalCircuit.Mech.STEP.Components.ChipLedMounting;
using StepSide = OriginalCircuit.Mech.STEP.Components.PackageSide;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>Chip LEDs: the STEP library's <see cref="ChipLed"/> template, mounted as the definition says.</summary>
internal static class LedBodies
{
    /// <summary>
    /// The template from the definition, which uses its names: L, W, A and T, and the optional
    /// T2 (TopTerminalLength), S (SubstrateThickness), d (NotchDiameter), c (CoatThickness), L1
    /// and L2 (the lens's base and top lengths), W1 (its width), R (its rounding) and M (the
    /// bottom mark's size). The terminations are in the drawing's top view, as the template wants;
    /// params.rotation turns the whole part, as it turns the footprint's geometry.
    /// </summary>
    public static PackageTemplate ChipLed(PackageDefinition p, string name, Palette palette) => new ChipLed
    {
        Name = name,
        Mounting = ChipLedFamily.Mounting(p) switch
        {
            Packages.Families.ChipLedMounting.Reverse => StepMounting.Reverse,
            Packages.Families.ChipLedMounting.RightAngle => StepMounting.RightAngle,
            _ => StepMounting.Top,
        },
        L = D(p, "L"), W = D(p, "W"), A = D(p, "A"),
        SubstrateThickness = Opt(p, "S"),
        Terminals = p.Terminals is { Count: > 0 } list
            ? [.. list.Select(t => new ChipLedTerminal(t.Side == TerminalSide.Left ? StepSide.Left : StepSide.Right, t.Offset, t.Width.Nominal)
            {
                Castellation = t.Castellation switch
                {
                    Definitions.Castellation.None => ChipLedCastellation.None,
                    Definitions.Castellation.Corner => ChipLedCastellation.Corner,
                    _ => ChipLedCastellation.Middle,
                },
            })]
            : null,
        WrapRound = Flag(p, "wrapRound") ?? true,
        TerminalLength = D(p, "T"),
        TopTerminalLength = Opt(p, "T2"),
        NotchDiameter = Opt(p, "d"),
        CoatThickness = Opt(p, "c"),
        Lens = Text(p, "lens") == "dome" ? ChipLedLens.Dome : ChipLedLens.Block,
        LensLength = Opt(p, "L1"),
        LensTopLength = Opt(p, "L2"),
        LensWidth = Opt(p, "W1"),
        LensRound = Opt(p, "R"),
        Fill = Text(p, "fill") switch
        {
            "diffused" => LedFill.Diffused,
            "phosphor" => LedFill.Phosphor,
            _ => LedFill.Clear,
        },
        BottomMark = Text(p, "bottomMark") switch
        {
            "none" => ChipLedBottomMark.None,
            "triangle" => ChipLedBottomMark.Triangle,
            "tab" => ChipLedBottomMark.Tab,
            _ => ChipLedBottomMark.Bar,
        },
        BottomMarkSize = Opt(p, "M"),
        AnodeFirst = Flag(p, "anodeFirst") ?? false,
        PinFunctions = p.Params is not null && p.Params.TryGetValue("pinFunctions", out JsonElement f) && f.ValueKind == JsonValueKind.Array
            ? [.. f.EnumerateArray().Select(x => x.GetString() ?? "")]
            : null,
        Rotation = p.Params is not null && p.Params.TryGetValue("rotation", out JsonElement r) && r.TryGetInt32(out int degrees) ? degrees : 0,
        Emitters = Emitters(p),
        EmitterAxis = EmitterAxis(p),
    };

    /// <summary>
    /// A lead-less chip diode (request 20261214-1500): the STEP library's <see cref="ChipDiode"/>
    /// template, an opaque block with its terminations and a cathode band on top. L, W, A and T,
    /// and the optional T2 (TopTerminalLength), d (NotchDiameter), c (CoatThickness), B (BandWidth,
    /// 0 for none) and M (the bottom mark's size).
    /// </summary>
    public static PackageTemplate ChipDiode(PackageDefinition p, string name, Palette palette) => new ChipDiode
    {
        Name = name,
        L = D(p, "L"), W = D(p, "W"), A = D(p, "A"),
        WrapRound = Flag(p, "wrapRound") ?? true,
        TerminalLength = D(p, "T"),
        TopTerminalLength = Opt(p, "T2"),
        NotchDiameter = Opt(p, "d"),
        CoatThickness = Opt(p, "c"),
        BandWidth = Opt(p, "B"),
        BandOffset = Opt(p, "B1"),
        TerminalWidth = Opt(p, "b"),
        BottomMark = Text(p, "bottomMark") switch
        {
            "bar" => ChipLedBottomMark.Bar,
            "triangle" => ChipLedBottomMark.Triangle,
            "tab" => ChipLedBottomMark.Tab,
            _ => ChipLedBottomMark.None,
        },
        BottomMarkSize = Opt(p, "M"),
        AnodeFirst = Flag(p, "anodeFirst") ?? false,
        PinFunctions = p.Params is not null && p.Params.TryGetValue("pinFunctions", out JsonElement f) && f.ValueKind == JsonValueKind.Array
            ? [.. f.EnumerateArray().Select(x => x.GetString() ?? "")]
            : null,
    };

    /// <summary>
    /// A PLCC / mid-power LED: the STEP library's <see cref="PlccLed"/> template on two flat pads, from
    /// the definition's L, W, A, the pads (T1 by b1 and T2 by b2 at the ends of the span L1), and
    /// the optional cup (C, C1, R, H1), lead-frame thickness (c) and mark size (M). The mark goes on
    /// the top corner at the cathode's end: the left, or the right with anodeFirst.
    /// </summary>
    public static PackageTemplate PlccLed(PackageDefinition p, string name, Palette palette)
    {
        bool anodeFirst = PlccLedFamily.AnodeFirst(p);
        (double x1, double x2) = PlccLedFamily.PadCentres(p);
        double t1 = p.Dims["T1"].Nominal, b1 = p.Dims["b1"].Nominal;
        double t2 = p.Dims.TryGetValue("T2", out Dimension t) ? t.Nominal : t1, b2 = p.Dims.TryGetValue("b2", out Dimension b) ? b.Nominal : b1;
        return new PlccLed
        {
            Name = name,
            Terminals = LedTerminals.Pads,
            L = D(p, "L"), W = D(p, "W"), A = D(p, "A"),
            Pads = [new LedPad(x1, 0, t1, b1), new LedPad(x2, 0, t2, b2)],
            PadThickness = Opt(p, "c"),
            Cavity = Text(p, "cavity") switch { "round" => LedCavity.Round, "chamfered" => LedCavity.ChamferedRect, _ => LedCavity.RoundedRect },
            CavityLength = Opt(p, "C"),
            CavityWidth = Opt(p, "C1"),
            CavityCorner = Opt(p, "R"),
            CavityDepth = Opt(p, "H1"),
            Fill = Text(p, "fill") switch { "clear" => LedFill.Clear, "diffused" => LedFill.Diffused, "none" => LedFill.None, _ => LedFill.Phosphor },
            Housing = Text(p, "housing") == "black" ? LedHousing.Black : LedHousing.White,
            Mark = Text(p, "mark") switch { "dot" => LedMark.Dot, "none" => LedMark.None, _ => LedMark.Corner },
            MarkCorner = anodeFirst ? PackageCorner.TopRight : PackageCorner.TopLeft,
            MarkSize = Opt(p, "M"),
            PinFunctions = anodeFirst ? ["A", "K"] : ["K", "A"],
            Emitters = Emitters(p),
            EmitterAxis = EmitterAxis(p),
        };
    }

    /// <summary>
    /// The definition's emitter colours as the STEP library's, whose palette tints the lens (request
    /// 20261214-0500); null when it gives none, which keeps the plain lens.
    /// </summary>
    /// <summary>The definition's band axis as the STEP library's (request 20261214-0910); null keeps the longer side.</summary>
    public static LedEmitterAxis? EmitterAxis(PackageDefinition p) => p.EmitterAxis switch
    {
        Definitions.EmitterAxis.X => LedEmitterAxis.X,
        Definitions.EmitterAxis.Y => LedEmitterAxis.Y,
        _ => null,
    };

    public static IReadOnlyList<LedColour>? Emitters(PackageDefinition p) => p.Emitters is { Count: > 0 } list
        ? [.. list.Select(c => c switch
        {
            EmitterColour.Red => LedColour.Red,
            EmitterColour.Orange => LedColour.Orange,
            EmitterColour.Amber => LedColour.Amber,
            EmitterColour.Yellow => LedColour.Yellow,
            EmitterColour.YellowGreen => LedColour.YellowGreen,
            EmitterColour.Green => LedColour.Green,
            EmitterColour.Blue => LedColour.Blue,
            EmitterColour.Violet => LedColour.Violet,
            EmitterColour.Uv => LedColour.Ultraviolet,
            EmitterColour.Ir => LedColour.Infrared,
            _ => LedColour.White,
        })]
        : null;

    private static StepDim D(PackageDefinition p, string key) => BodyGenerator.ToDim(p.Dims[key]);

    private static StepDim? Opt(PackageDefinition p, string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;

    private static string? Text(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static bool? Flag(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind is JsonValueKind.True or JsonValueKind.False ? e.GetBoolean() : null;
}
