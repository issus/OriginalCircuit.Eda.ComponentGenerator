using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;

namespace OriginalCircuit.Eda.ComponentGenerator.Packages;

/// <summary>The closed list of package families a definition can name.</summary>
public static class PackageFamilies
{
    private static readonly IReadOnlyList<PackageFamily> s_all =
    [
        new ChipFamily(ChipComponentKind.Resistor),
        new ChipFamily(ChipComponentKind.Capacitor),
        new ChipFamily(ChipComponentKind.Inductor),
        new ChipCoilFamily(),
        new FourTerminalChipCoilFamily(),
        new DualRowFamily(DualRowKind.Soic),
        new DualRowFamily(DualRowKind.Sop),
        new DualRowFamily(DualRowKind.Sot23),
        new DualRowFamily(DualRowKind.SotFlat),
        new DualRowFamily(DualRowKind.Cfp),
        new FlatLeadFamily(),
        new MicroXFamily(),
        new RfTransformerFamily(),
        new Sot143Family(),
        new Sot223Family(),
        new QfpFamily(),
        new NoLeadFamily(NoLeadKind.Qfn),
        new NoLeadFamily(NoLeadKind.Dfn),
        new MouldedDiodeFamily(MouldedDiodeKind.Sod),
        new MouldedDiodeFamily(MouldedDiodeKind.Do214),
        new MouldedCapacitorFamily(),
        new MelfFamily(),
        new Sot89Family(),
        new PowerTabFamily(),
        new Do218Family(),
        new MetalFrameCapacitorFamily(),
        new ChipArrayFamily(),
        new AluminiumElectrolyticFamily(),
        new WoundInductorFamily(),
        new LgaFamily(),
        new Crystal2Family(),
        new Crystal4Family(),
        new SojFamily(),
        new PlccFamily(),
        new LcccFamily(),
        new ToCanFamily(),
        new BgaFamily(),
        new BumpedDieFamily(),
        new RadialFamily(),
        new AxialFamily(),
        new To220Family(),
        new To92Family(),
        new PinHeaderFamily(),
        new DipFamily(),
        new ChipLedFamily(),
        new ChipDiodeFamily(),
        new PlccLedFamily(),
        new CustomFamily(),
    ];

    private static readonly Dictionary<string, PackageFamily> s_byId = s_all.ToDictionary(f => f.Id, StringComparer.Ordinal);

    /// <summary>Every family, in a stable order.</summary>
    public static IReadOnlyList<PackageFamily> All => s_all;

    /// <summary>The family with the given id, or null.</summary>
    public static PackageFamily? Find(string? id) => id is not null && s_byId.TryGetValue(id, out PackageFamily? f) ? f : null;
}
