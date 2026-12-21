using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Modeling;
using StepDim = OriginalCircuit.Mech.STEP.Components.Dim;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>
/// The rf-transformer body: the STEP library's RfTransformer template (STEP 9f6addb, a9f9e4a;
/// request 20261222-0130), its dims and params passed through. A clockwise part is the template's
/// clockwise layout (pin 1 at the bottom of the left side) turned a quarter turn clockwise, so
/// pin 1 is at the top left with the rows along the top and bottom, as the footprint lays it out.
/// </summary>
internal static class RfTransformerBodies
{
    /// <summary>The template's rotation for a clockwise part (anticlockwise degrees).</summary>
    public const int ClockwiseTurn = -90;

    public static PackageTemplate Build(PackageDefinition p, string name, Palette palette)
    {
        string style = RfTransformerFamily.Style(p);
        double c = RfTransformerFamily.Thickness(p) ?? (style == "wrapped" ? 0.1 : 0);
        bool clockwise = Bool(p, "clockwise");
        int perSide = Int(p, "pinsPerSide") ?? 3;

        // The family's L runs from the terminal's outer edge; the template's wrapped strip runs L
        // back under the base from the base's edge, c in from the outer face.
        StepDim length = style == "wrapped" ? Less(p.Dims["L"], c) : BodyGenerator.ToDim(p.Dims["L"]);
        return new RfTransformer
        {
            Name = name,
            D = BodyGenerator.ToDim(p.Dims["D"]),
            E = BodyGenerator.ToDim(p.Dims["E"]),
            E1 = style == "gull-wing" ? BodyGenerator.ToDim(p.Dims["E1"]) : null,
            A = new StepDim(p.Dims["A"].Max),
            StandOff = Opt(p, "A1"),
            TerminalStyle = style switch
            {
                "castellated" => RfTerminalStyle.Castellated,
                "gull-wing" => RfTerminalStyle.GullWing,
                _ => RfTerminalStyle.Wrapped,
            },
            PinsPerSide = perSide,
            Pitch = p.Dims.TryGetValue("e", out Dimension e) ? BodyGenerator.ToDim(e) : default,
            Omit = IntList(p, "omit") is { Count: > 0 } omit ? omit : null,
            NumberByPlace = Str(p, "numbering") == "places" ? true : null,
            Clockwise = clockwise ? true : null,
            Unwired = StrList(p, "unwired") is { Count: > 0 } unwired ? [.. unwired.Select(u => u.Trim())] : null,
            TerminalWidth = BodyGenerator.ToDim(p.Dims["b"]),
            TerminalLength = length,
            TerminalThickness = RfTransformerFamily.Thickness(p) is double t ? new StepDim(t) : null,
            TopLength = Num(p, "topLength"),
            CastellationDiameter = Num(p, "castellationDiameter"),
            LeadExitHeight = Num(p, "leadExitHeight"),
            TerminalColour = p.Body?.TerminalFinish is TerminalFinish finish ? Finish(finish, palette) : null,
            BaseThickness = Num(p, "baseThickness"),
            Core = Str(p, "core") == "ring" ? RfCoreShape.Ring : RfCoreShape.Binocular,
            CoreAxis = Str(p, "coreAxis") == "along" ? RfCoreAxis.AlongRows : RfCoreAxis.AcrossRows,
            CoreLength = Num(p, "coreLength"),
            CoreWidth = Num(p, "coreWidth"),
            CoreRound = Num(p, "coreRound"),
            HoleDiameter = Num(p, "holeDiameter"),
            HoleSpacing = Num(p, "holeSpacing"),
            RingWall = Num(p, "ringWall"),
            GlueThickness = Num(p, "glueThickness"),
            GlueSpread = Num(p, "glueSpread"),
            GlueColour = Str(p, "glueColour") is string glue ? Appearance.FromHex(glue, "glue") : null,
            WireDiameter = Num(p, "wireDiameter"),
            Turns = Int(p, "turns"),
            WireColours = StrList(p, "wireColours") is { Count: > 0 } wires ? [.. wires.Select(w => Appearance.FromHex(w, "magnet wire"))] : null,
            TopHatThickness = Num(p, "topHatThickness"),
            TopHatLength = Num(p, "topHatLength"),
            TopHatWidth = Num(p, "topHatWidth"),
            TopHatColour = Str(p, "topHatColour") is string hat ? Appearance.FromHex(hat, "top hat") : null,
            Rotation = clockwise ? ClockwiseTurn : 0,
        };
    }

    /// <summary>A terminal plating's colour from the palette.</summary>
    public static Appearance Finish(TerminalFinish finish, Palette palette) => finish switch
    {
        TerminalFinish.Gold => palette.Gold,
        TerminalFinish.Silver => palette.Silver,
        _ => palette.Tin,
    };

    /// <summary>A dimension less a constant, its limits with it.</summary>
    private static StepDim Less(Dimension d, double by) =>
        d.GivenMin is null && d.GivenMax is null
            ? new StepDim(Math.Round(d.Nominal - by, 6))
            : new StepDim(Math.Round(d.Nominal - by, 6), Math.Round(d.Min - by, 6), Math.Round(d.Max - by, 6));

    private static StepDim? Opt(PackageDefinition p, string key) => p.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;

    private static StepDim? Num(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Number && e.TryGetDouble(out double v) ? new StepDim(v) : null;

    private static int? Int(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.TryGetInt32(out int v) ? v : null;

    private static string? Str(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static bool Bool(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.True;

    private static List<int> IntList(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? [.. e.EnumerateArray().Where(x => x.TryGetInt32(out _)).Select(x => x.GetInt32())]
            : [];

    private static List<string> StrList(PackageDefinition p, string key) =>
        p.Params is not null && p.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.Array
            ? [.. e.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!)]
            : [];
}
