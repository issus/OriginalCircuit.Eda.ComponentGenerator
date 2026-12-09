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
}
