using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Core;

public class ChipFamilyTests
{
    internal static PackageDefinition Resistor0603() => new()
    {
        Family = "chip-resistor",
        Dims =
        {
            ["L"] = Dimension.Tolerance(1.6, 0.1),
            ["W"] = Dimension.Tolerance(0.8, 0.1),
            ["H"] = Dimension.Tolerance(0.45, 0.1),
            ["T"] = Dimension.Tolerance(0.25, 0.2),
        },
    };

    [Fact]
    public void Describes_two_rows_in_ipc_zero_orientation()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("chip-resistor")!.Describe(Resistor0603(), issues)!;
        Assert.False(issues.HasErrors);
        Assert.Equal(2, g.Rows.Count);
        Assert.Equal(PackageSide.Left, g.Rows[0].Side);
        Assert.Equal("1", g.Rows[0].Leads[0].Designator);
        Assert.Equal(LeadType.Chip, g.Rows[0].LeadType);
        Assert.Equal(0.75, g.Rows[0].TipDistance.Min, 9);
        Assert.Equal(0.55, g.Height, 9);
        Assert.False(g.Polarised);
    }

    [Fact]
    public void Below_1608_uses_the_small_chip_table()
    {
        PackageDefinition p = Resistor0603();
        p.Dims["L"] = Dimension.Tolerance(1.0, 0.05);
        p.Dims["W"] = Dimension.Tolerance(0.5, 0.05);
        p.Dims["T"] = Dimension.Tolerance(0.25, 0.1);
        PackageGeometry g = PackageFamilies.Find("chip-resistor")!.Describe(p, new IssueList())!;
        Assert.Equal(LeadType.ChipSmall, g.Rows[0].LeadType);
    }

    [Fact]
    public void Missing_and_unknown_dimensions_are_reported_by_path()
    {
        PackageDefinition p = Resistor0603();
        p.Dims.Remove("T");
        p.Dims["w"] = 1;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("chip-resistor")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.T" && i.Severity == IssueSeverity.Error);
        Assert.Contains(issues.All, i => i.Path == "package.dims.w" && i.Message.Contains("'W'", StringComparison.Ordinal));
    }

    [Fact]
    public void Inverted_limits_are_an_error()
    {
        PackageDefinition p = Resistor0603();
        p.Dims["L"] = new Dimension(1.7, null, 1.5);
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("chip-resistor")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.L");
    }

    [Fact]
    public void Missing_tolerance_is_a_warning()
    {
        PackageDefinition p = Resistor0603();
        p.Dims["W"] = 0.8;
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("chip-resistor")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.W" && i.Severity == IssueSeverity.Warning);
    }

    [Theory]
    [InlineData("chip-resistor", "RES 0603_1608")]
    [InlineData("chip-capacitor", "CAP 0603_1608 - 0.55MM")]
    public void Default_names_follow_v2(string family, string expected)
    {
        PackageDefinition p = Resistor0603();
        p.Family = family;
        Assert.Equal(expected, PackageFamilies.Find(family)!.DefaultPackageName(p));
    }
}
