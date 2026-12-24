using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// IPC-7351's two chip tables are split by size code: 3-5 for 1608 (0603) and larger, 3-6 for
/// smaller. params.sizeCode gives it; without it a nominal length of 1.5 mm or more does, so an 0603
/// of nominal length 1.55 (Stackpole RMCF0603) is one of the larger (
/// request 20261223-0325).
/// </summary>
public class ChipSizeCodeTests
{
    private static PackageDefinition Chip(string family, double length, string? parameters)
    {
        Dictionary<string, Dimension> dims = family switch
        {
            "chip-coil" => new() { ["L"] = Dimension.Tolerance(length, 0.1), ["W"] = Dimension.Tolerance(length / 2, 0.1), ["H"] = Dimension.Tolerance(length / 2, 0.1), ["T"] = Dimension.Tolerance(length / 5, 0.05) },
            "chip-coil-4" => new() { ["L"] = Dimension.Tolerance(length, 0.1), ["W"] = Dimension.Tolerance(length * 0.8, 0.1), ["H"] = Dimension.Tolerance(length / 2, 0.1), ["T"] = Dimension.Tolerance(length / 5, 0.05), ["b"] = Dimension.Tolerance(length / 5, 0.05), ["e"] = length / 2 },
            "chip-led" or "chip-diode" => new() { ["L"] = Dimension.Tolerance(length, 0.1), ["W"] = Dimension.Tolerance(length / 2, 0.1), ["A"] = Dimension.Tolerance(length / 3, 0.05), ["T"] = Dimension.Tolerance(length / 5, 0.05) },
            _ => new() { ["L"] = Dimension.Tolerance(length, length / 20), ["W"] = Dimension.Tolerance(length / 2, length / 20), ["H"] = Dimension.Tolerance(length / 3, length / 20), ["T"] = Dimension.Tolerance(length / 5, length / 20) },
        };
        return PackageFamilyTests.Package(family, dims, parameters);
    }

    private static (LeadType? Type, IssueList Issues) Read(string family, double length, string? parameters)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find(family)!.Describe(Chip(family, length, parameters), issues);
        return (issues.HasErrors ? null : g?.Rows[0].LeadType, issues);
    }

    [Theory]
    [InlineData("chip-resistor")]
    [InlineData("chip-capacitor")]
    [InlineData("chip-inductor")]
    [InlineData("chip-coil")]
    [InlineData("chip-coil-4")]
    [InlineData("chip-led")]
    [InlineData("chip-diode")]
    public void The_code_picks_the_table_in_every_chip_family(string family)
    {
        // Without a code the length decides: an 0505 is 1.4 long, the shortest 0603s 1.52 to 1.55.
        Assert.Equal(LeadType.ChipSmall, Read(family, 1.4, null).Type);
        Assert.Equal(LeadType.Chip, Read(family, 1.55, null).Type);
        Assert.Equal(LeadType.Chip, Read(family, 1.6, null).Type);

        (LeadType? type, IssueList issues) = Read(family, 1.45, """{ "sizeCode": "0603" }""");
        Assert.True(type == LeadType.Chip, string.Join("; ", issues.All));
        Assert.Equal(LeadType.ChipSmall, Read(family, 1.0, """{ "sizeCode": "0402" }""").Type);
    }

    [Theory]
    [InlineData("01005", 0.4, LeadType.ChipSmall)]
    [InlineData("0201", 0.6, LeadType.ChipSmall)]
    [InlineData("0306", 0.8, LeadType.ChipSmall)]
    [InlineData("0504", 1.27, LeadType.ChipSmall)]
    [InlineData("0612", 1.6, LeadType.Chip)]
    [InlineData("0805", 2.0, LeadType.Chip)]
    [InlineData("2512", 6.3, LeadType.Chip)]
    public void Codes_either_side_of_0603(string code, double length, LeadType expected)
    {
        Assert.Equal(expected, Read("chip-capacitor", length, $$"""{ "sizeCode": "{{code}}" }""").Type);
    }

    [Theory]
    [InlineData("0603", 0.6)] // the metric code of an 0201
    [InlineData("1608", 1.6)]
    [InlineData("1005", 1.0)]
    [InlineData("small", 1.6)]
    [InlineData("", 1.6)]
    public void A_metric_or_unknown_code_is_an_error(string code, double length)
    {
        (_, IssueList issues) = Read("chip-resistor", length, $$"""{ "sizeCode": "{{code}}" }""");
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.sizeCode");
    }

    /// <summary>RMCF0603: the toe goal at N is Table 3-5's 0.35, with or without the code, not Table 3-6's 0.10.</summary>
    [Fact]
    public void The_lands_of_a_short_0603_reach_as_far_as_another_0603s()
    {
        double Overall(string? parameters)
        {
            var issues = new IssueList();
            PackageDefinition p = PackageFamilyTests.Package("chip-resistor", new()
            {
                ["L"] = Dimension.Tolerance(1.55, 0.15), ["W"] = Dimension.Tolerance(0.8, 0.15), ["H"] = Dimension.Tolerance(0.45, 0.15), ["T"] = Dimension.Tolerance(0.3, 0.2),
            }, parameters);
            PackageGeometry g = PackageFamilies.Find("chip-resistor")!.Describe(p, issues)!;
            FootprintResult n = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues).Single(r => r.Footprint.Name == "X-N");
            return n.Footprint.Pads.Max(x => x.Bounds.Max.X) - n.Footprint.Pads.Min(x => x.Bounds.Min.X);
        }

        // Lmin 1.40 + 2 × 0.35 + √(0.3² + 0.1² + 0.05²) = 2.42, up to the table's next 0.2.
        Assert.Equal(2.6, Overall("""{ "sizeCode": "0603" }"""), 6);
        Assert.Equal(2.6, Overall(null), 6);
    }
}
