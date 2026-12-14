using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Mech.STEP.Components;

namespace OriginalCircuit.Eda.ComponentGenerator.Bodies.Builders;

/// <summary>Chip resistors, capacitors and inductors: the STEP library's <see cref="ChipPassive"/> template.</summary>
internal static class ChipBodies
{
    public static PackageTemplate Build(PackageDefinition package, string name, Palette palette) => new ChipPassive
    {
        Name = name,
        Kind = package.Family switch
        {
            "chip-resistor" => ChipKind.Resistor,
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

    /// <summary>
    /// A lead-less chip diode (request 20261214-1500), as the template's thick-film resistor: a
    /// substrate under a black coat with its terminations wrapped round the ends, T along the
    /// underside and T2 along the top.
    /// </summary>
    public static PackageTemplate Diode(PackageDefinition package, string name, Palette palette) => new ChipPassive
    {
        Name = name,
        Kind = ChipKind.Resistor,
        L = BodyGenerator.ToDim(package.Dims["L"]),
        W = BodyGenerator.ToDim(package.Dims["W"]),
        T = BodyGenerator.ToDim(package.Dims["A"]),
        Band = BodyGenerator.ToDim(package.Dims.TryGetValue("T2", out Dimension top) ? top : package.Dims["T"]),
        BandBottom = package.Dims.ContainsKey("T2") ? BodyGenerator.ToDim(package.Dims["T"]) : null,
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

    private static Dim? Opt(PackageDefinition package, string key) =>
        package.Dims.TryGetValue(key, out Dimension d) ? BodyGenerator.ToDim(d) : null;
}
