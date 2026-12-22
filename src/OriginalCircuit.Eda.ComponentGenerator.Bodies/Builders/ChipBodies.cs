using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Mech.STEP.Components;
using OriginalCircuit.Mech.STEP.Modeling;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>Chip resistors, capacitors and inductors: the STEP library's <see cref="ChipPassive"/> template.</summary>
internal static class ChipBodies
{
    public static PackageTemplate Build(PackageDefinition package, string name, Palette palette) => new ChipPassive
    {
        Name = name,
        Kind = package.Family switch
        {
            "chip-resistor" => OriginalCircuit.Eda.ComponentGenerator.Packages.Families.ChipFamily.IsFuse(package) ? ChipKind.Fuse : ChipKind.Resistor,
            "chip-inductor" => ChipKind.Inductor,
            _ => ChipKind.Capacitor,
        },
        L = BodyGenerator.ToDim(package.Dims["L"]),
        W = BodyGenerator.ToDim(package.Dims["W"]),
        T = BodyGenerator.ToDim(package.Dims["H"]),
        // A resistor's top electrode may differ from its underside one (KOA RK73H: c on top, d below).
        Band = BodyGenerator.ToDim(package.Dims.TryGetValue("T1", out Dimension top) ? top : package.Dims["T"]),
        BandBottom = package.Dims.ContainsKey("T1") ? BodyGenerator.ToDim(package.Dims["T"]) : null,
    };

    /// <summary>A wire-wound chip inductor: the STEP library's <see cref="WireWoundChipInductor"/> template.</summary>
    public static PackageTemplate Coil(PackageDefinition package, string name, Palette palette) => new WireWoundChipInductor
    {
        Name = name,
        L = BodyGenerator.ToDim(package.Dims["L"]),
        W = BodyGenerator.ToDim(package.Dims["W"]),
        H = BodyGenerator.ToDim(package.Dims["H"]),
        TerminalLength = BodyGenerator.ToDim(package.Dims["T"]),
        TerminalThickness = Opt(package, "c"),
        WindingWidth = Opt(package, "W1"),
        WireDiameter = Opt(package, "d"),
        FlangeLength = Opt(package, "F"),
        CoatThickness = Opt(package, "Hc"),
        Turns = package.Params is not null && package.Params.TryGetValue("turns", out System.Text.Json.JsonElement turns) && turns.TryGetInt32(out int n) ? n : null,
    };

    /// <summary>
    /// A four-terminal wire-wound chip (balun, common-mode choke; request 20261217-0400): the STEP
    /// library's <see cref="FourTerminalChipCoil"/> template, two terminals on each flange at the
    /// family's pitch, F the flange (default T), T1 the terminals' rise up the end, P the top plate.
    /// </summary>
    public static PackageTemplate Coil4(PackageDefinition package, string name, Palette palette) => new FourTerminalChipCoil
    {
        Name = name,
        L = BodyGenerator.ToDim(package.Dims["L"]),
        W = BodyGenerator.ToDim(package.Dims["W"]),
        H = BodyGenerator.ToDim(package.Dims["H"]),
        F = BodyGenerator.ToDim(package.Dims.TryGetValue("F", out Dimension f) ? f : package.Dims["T"]),
        TerminalWidth = BodyGenerator.ToDim(package.Dims["b"]),
        TerminalPitch = new Dim(OriginalCircuit.Eda.ComponentGenerator.Packages.Families.FourTerminalChipCoilFamily.Pitch(package)),
        TerminalLength = BodyGenerator.ToDim(package.Dims["T"]),
        TerminalHeight = Opt(package, "T1"),
        PlateThickness = Opt(package, "P"),
        WindingWidth = Opt(package, "W1"),
        WireDiameter = Opt(package, "d"),
        Turns = package.Params is not null && package.Params.TryGetValue("turns", out System.Text.Json.JsonElement turns) && turns.TryGetInt32(out int n) ? n : null,
    };

    /// <summary>
    /// A MELF or MiniMELF: the STEP library's <see cref="Melf"/> template (request 20261214-1600), a
    /// cylinder with a tin cap at each end and, when polarised, a cathode band by pin 1's cap.
    /// params.material glass (the default when polarised) is translucent amber with a black band,
    /// plastic (the default otherwise) opaque; body.colour paints the body, tinting glass, and
    /// body.stripeColour the band. B sets the band's width.
    /// </summary>
    public static PackageTemplate Melf(PackageDefinition package, string name, Palette palette)
    {
        bool polarised = Flag(package, "polarised");
        string material = Text(package, "material") ?? (polarised ? "glass" : "plastic");
        bool glass = material == "glass";
        Appearance? body = package.Body?.Colour is null ? null
            : glass ? palette.Epoxy with { Transparency = palette.Glass.Transparency } : palette.Epoxy;

        // Glass's default band is the template's black epoxy, which body.colour repaints: keep it black.
        Appearance? band = package.Body?.StripeColour is not null ? palette.Band
            : glass && package.Body?.Colour is not null ? Palette.Default.Epoxy : null;
        return new Melf
        {
            Name = name,
            L = BodyGenerator.ToDim(package.Dims["L"]), D = BodyGenerator.ToDim(package.Dims["D"]), T = BodyGenerator.ToDim(package.Dims["T"]),
            BandWidth = polarised ? Opt(package, "B") : new Dim(0),
            Body = glass ? MelfBody.Glass : MelfBody.Plastic,
            BodyColour = body,
            BandColour = band,
        };
    }

    private static bool Flag(PackageDefinition package, string key) =>
        package.Params is not null && package.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.True;

    private static string? Text(PackageDefinition package, string key) =>
        package.Params is not null && package.Params.TryGetValue(key, out JsonElement e) && e.ValueKind == JsonValueKind.String ? e.GetString() : null;

    private static Dim? Opt(PackageDefinition package, string key) =>
        package.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;
}
