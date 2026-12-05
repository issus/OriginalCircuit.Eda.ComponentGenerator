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
        Band = BodyGenerator.ToDim(package.Dims["T"]),
    };
}
