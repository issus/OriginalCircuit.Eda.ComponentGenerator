using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;

/// <summary>
/// Every family with a 3D body template generates its PcbLib and STEP model without warnings: the
/// body builds, and every body terminal's contact lies on the pad of the same number.
/// </summary>
public class FamilyGenerationTests
{
    public static TheoryData<string> Families()
    {
        var data = new TheoryData<string>();
        foreach (string id in Samples.Keys)
        {
            data.Add(id);
        }

        return data;
    }

    internal static readonly Dictionary<string, Func<PackageDefinition>> Samples = new(StringComparer.Ordinal)
    {
        ["soic"] = PackageFamilyTests.So14,
        ["sot-23"] = () => PackageFamilyTests.Sot23_6(),
        ["sot-23-5"] = () => PackageFamilyTests.Sot23_6("""{ "pinsPerSide": 3, "omit": [5] }"""),
        ["sop"] = () => PackageFamilyTests.Package("sop", new()
        {
            ["D"] = Dimension.Range(2.9, 3.1), ["E1"] = Dimension.Range(2.9, 3.1), ["E"] = Dimension.Range(4.75, 5.05), ["A"] = new Dimension(null, null, 1.1),
            ["A1"] = Dimension.Range(0.05, 0.15), ["e"] = 0.65, ["b"] = Dimension.Range(0.25, 0.38), ["c"] = Dimension.Range(0.13, 0.23), ["L"] = Dimension.Range(0.4, 0.8),
        }, """{ "pinsPerSide": 4, "kind": "MSOP" }"""),
        ["sot-223"] = () => PackageFamilyTests.Package("sot-223", new()
        {
            ["D"] = Dimension.Range(6.3, 6.7), ["E1"] = Dimension.Range(3.3, 3.7), ["E"] = Dimension.Range(6.7, 7.3), ["A"] = new Dimension(null, null, 1.8),
            ["A1"] = Dimension.Range(0.02, 0.1), ["e"] = 2.3, ["b"] = Dimension.Range(0.6, 0.8), ["b2"] = Dimension.Range(2.9, 3.1), ["c"] = Dimension.Range(0.24, 0.32), ["L"] = Dimension.Range(0.75, 1.1),
        }, """{ "pinsPerSide": 3 }"""),
        ["sot-143"] = () => PackageFamilyTests.Package("sot-143", new()
        {
            ["D"] = Dimension.Range(2.8, 3.0), ["E1"] = Dimension.Range(1.2, 1.4), ["E"] = Dimension.Range(2.1, 2.5), ["A"] = new Dimension(null, null, 1.1),
            ["e"] = 1.9, ["e1"] = 1.7, ["b"] = Dimension.Range(0.38, 0.48), ["b1"] = Dimension.Range(0.78, 0.89), ["L"] = Dimension.Range(0.15, 0.45),
        }),
        ["qfp"] = () => PackageFamilyTests.Qfp(8, 8),
        ["qfn"] = () => PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(4, 0.1), ["E"] = Dimension.Tolerance(4, 0.1), ["A"] = new Dimension(0.8, 0.85, 0.9), ["A1"] = Dimension.Range(0, 0.05), ["e"] = 0.5,
            ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5), ["D2"] = Dimension.Tolerance(2.6, 0.1), ["E2"] = Dimension.Tolerance(2.6, 0.1),
        }, """{ "nd": 6, "ne": 6 }"""),
        ["sod"] = () => PackageFamilyTests.Package("sod", new()
        {
            ["E1"] = Dimension.Range(2.55, 2.85), ["D"] = Dimension.Range(1.4, 1.8), ["E"] = Dimension.Range(3.55, 3.85), ["A"] = new Dimension(null, null, 1.1),
            ["b"] = Dimension.Range(0.5, 0.7), ["L"] = Dimension.Range(0.25, 0.4),
        }, """{ "kind": "SOD-123" }"""),
        ["sod-flat"] = () => PackageFamilyTests.Package("sod", new()
        {
            ["E1"] = Dimension.Range(2.6, 2.8), ["D"] = Dimension.Range(1.6, 1.8), ["E"] = Dimension.Range(3.4, 3.8), ["A"] = Dimension.Range(0.9, 1.1),
            ["b"] = Dimension.Range(0.7, 0.9), ["L"] = Dimension.Range(0.4, 0.6),
        }, """{ "form": "flat", "kind": "SOD-123F" }"""),
        ["do-214"] = () => PackageFamilyTests.Package("do-214", new()
        {
            ["E1"] = Dimension.Range(4.0, 4.6), ["D"] = Dimension.Range(2.29, 2.92), ["E"] = Dimension.Range(4.8, 5.28), ["A"] = Dimension.Range(1.91, 2.41),
            ["b"] = Dimension.Range(1.27, 1.63), ["c"] = Dimension.Range(0.15, 0.31), ["L"] = Dimension.Range(0.76, 1.52),
        }, """{ "kind": "SMA" }"""),
        ["moulded-capacitor"] = () => PackageFamilyTests.Package("moulded-capacitor", new()
        {
            ["L"] = Dimension.Tolerance(3.5, 0.2), ["W"] = Dimension.Tolerance(2.8, 0.2), ["H"] = Dimension.Tolerance(1.9, 0.2),
            ["F"] = Dimension.Tolerance(2.2, 0.1), ["S"] = Dimension.Tolerance(0.8, 0.3),
        }, """{ "caseCode": "3528-21" }"""),
        ["sot-89"] = () => PackageFamilyTests.Package("sot-89", new()
        {
            ["D"] = Dimension.Range(4.4, 4.6), ["E1"] = Dimension.Range(2.4, 2.6), ["E"] = Dimension.Range(3.95, 4.25), ["A"] = Dimension.Range(1.4, 1.6),
            ["e"] = 1.5, ["b"] = Dimension.Range(0.36, 0.48), ["b1"] = Dimension.Range(0.44, 0.56), ["b2"] = Dimension.Range(1.62, 1.83), ["L"] = Dimension.Range(0.8, 1.2),
        }),
        ["power-tab"] = () => PackageFamilyTests.Package("power-tab", new()
        {
            ["D"] = Dimension.Range(5.97, 6.22), ["E"] = Dimension.Range(6.35, 6.73), ["H"] = Dimension.Range(9.4, 10.4), ["A"] = Dimension.Range(2.18, 2.38),
            ["e"] = 2.285, ["b"] = Dimension.Range(0.64, 0.89), ["L"] = Dimension.Range(0.9, 1.5),
            ["b3"] = Dimension.Range(5.21, 5.46), ["L3"] = Dimension.Range(0.89, 1.27), ["D1"] = Dimension.Range(4.95, 5.46),
        }, """{ "leads": 3, "cutLead": 2, "kind": "TO-252" }"""),
        ["chip-array"] = () => PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(2.0, 0.1), ["E"] = Dimension.Tolerance(1.0, 0.1), ["A"] = Dimension.Tolerance(0.45, 0.05), ["e"] = 0.5,
            ["b"] = Dimension.Tolerance(0.3, 0.05), ["L"] = Dimension.Tolerance(0.2, 0.1),
        }, """{ "pinsPerSide": 4 }"""),
        ["chip-array-concave"] = () => PackageFamilyTests.Package("chip-array", new()
        {
            ["D"] = Dimension.Tolerance(3.2, 0.2), ["E"] = Dimension.Tolerance(1.6, 0.2), ["A"] = Dimension.Tolerance(0.5, 0.1), ["e"] = 0.8,
            ["b"] = Dimension.Tolerance(0.4, 0.1), ["L"] = Dimension.Tolerance(0.3, 0.1),
        }, """{ "pinsPerSide": 4, "style": "concave" }"""),
        ["aluminium-electrolytic"] = () => PackageFamilyTests.Package("aluminium-electrolytic", new()
        {
            ["D"] = Dimension.Tolerance(6.3, 0.5), ["H"] = Dimension.Tolerance(5.8, 0.3), ["A"] = Dimension.Tolerance(6.6, 0.2),
            ["C"] = Dimension.Tolerance(7.3, 0.3), ["W"] = Dimension.Range(0.5, 0.8), ["P"] = Dimension.Tolerance(2.2, 0.2),
        }),
        ["wound-inductor"] = () => PackageFamilyTests.Package("wound-inductor", new()
        {
            ["L"] = Dimension.Tolerance(4.0, 0.2), ["W"] = Dimension.Tolerance(4.0, 0.2), ["H"] = new Dimension(null, null, 2.1),
            ["b"] = Dimension.Tolerance(1.5, 0.2), ["T"] = Dimension.Tolerance(1.0, 0.2),
        }),
        ["wound-inductor-unshielded"] = () => PackageFamilyTests.Package("wound-inductor", new()
        {
            ["L"] = Dimension.Tolerance(5.2, 0.2), ["W"] = Dimension.Tolerance(5.2, 0.2), ["H"] = new Dimension(null, null, 3.0),
            ["b"] = Dimension.Tolerance(1.8, 0.2), ["T"] = Dimension.Tolerance(1.2, 0.2),
        }, """{ "style": "unshielded" }"""),
        ["wound-inductor-semi-shielded"] = () => PackageFamilyTests.Package("wound-inductor", new()
        {
            ["L"] = Dimension.Tolerance(6.0, 0.2), ["W"] = Dimension.Tolerance(6.0, 0.2), ["H"] = new Dimension(null, null, 4.5),
            ["b"] = Dimension.Tolerance(6.0, 0.2), ["T"] = Dimension.Tolerance(1.75, 0.1),
        }, """{ "style": "semi-shielded" }"""),
        ["lga"] = () => PackageFamilyTests.Package("lga", new()
        {
            ["D"] = Dimension.Tolerance(3.0, 0.1), ["E"] = Dimension.Tolerance(3.0, 0.1), ["A"] = new Dimension(null, null, 0.86), ["e"] = 0.5,
            ["b"] = Dimension.Tolerance(0.25, 0.05), ["L"] = Dimension.Tolerance(0.475, 0.05),
        }, """{ "nd": 4, "ne": 4 }"""),
        ["bga"] = () => BgaFamilyTests.Ufbga64(),
        ["rf-transformer-wrapped"] = () => RfTransformerFamilyTests.Db714(),
        ["rf-transformer-castellated"] = () => RfTransformerFamilyTests.Mapd011007(),
        ["rf-transformer-gull-wing"] = () => RfTransformerFamilyTests.Maba011056(),
        ["bga-wafer-level"] = () => BgaFamilyTests.Ufbga64("""{ "rows": 8, "columns": 8, "omit": ["D4:E5"], "kind": "wafer-level" }"""),
    };

    [Fact]
    public async Task Footprint_names_clashing_in_31_characters_are_an_error_not_a_failure()
    {
        // AltiumSharp cuts storage names to 31 characters and does not yet number clashes (fix sent upstream).
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib],
            Part = new PartInfo { Manufacturer = "A Manufacturer With A Long Name" },
            Package = PackageFamilyTests.So14(),
            Orientation = new OrientationDefinition { Pin1 = Pin1Position.TopLeft },
        };
        definition.Package.Name = "SOIC-14";
        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition);
        Assert.False(result.Success);
        Assert.Contains(result.Issues, i => i.Path == "package.name" && i.Message.Contains("31 characters", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(Families))]
    public async Task Generates_pcblib_and_step_without_warnings(string sample)
    {
        PackageDefinition package = Samples[sample]();
        package.Name = "PKG";
        PackageFamily family = PackageFamilies.Find(package.Family)!;
        var definition = new ComponentDefinition
        {
            Outputs = [OutputKind.PcbLib, OutputKind.Step],
            Part = new PartInfo { Manufacturer = "Test" },
            Package = package,
            Orientation = new OrientationDefinition { Pin1 = family.IsTwoTerminal ? Pin1Position.Left : Pin1Position.TopLeft },
        };

        GenerationResult result = await new ComponentGenerator().GenerateAsync(definition);
        Assert.True(result.Success, string.Join("\n", result.Issues));
        Assert.DoesNotContain(result.Issues, i => i.Severity == IssueSeverity.Warning);
        Assert.NotNull(result.File(GeneratedFileKind.Step));
        Assert.NotNull(result.File(GeneratedFileKind.PcbLib));
    }
}
