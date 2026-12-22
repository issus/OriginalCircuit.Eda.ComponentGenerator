using System.Globalization;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// ST's BGA drawings give the substrate (A2) and the mould cap over it (A4) apart (request
/// 20261222-0230 item 11): with A4 the 3D body's substrate is A2 thick, and the cap A4 over it.
/// </summary>
public partial class BgaMouldCapTests
{
    [GeneratedRegex(@"CARTESIAN_POINT\('[^']*',\(([-0-9.E+]+),([-0-9.E+]+),([-0-9.E+]+)\)\)")]
    private static partial Regex Point();

    private static PackageDefinition Part(double? a2, double a4)
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64();
        p.Dims["A1"] = 0.13;
        if (a2 is double substrate)
        {
            p.Dims["A2"] = substrate;
        }

        p.Dims["A4"] = a4;
        return p;
    }

    [Fact]
    public void The_cap_stands_on_a_substrate_A2_thick()
    {
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Part(0.13, 0.3), "BGA", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        double[] z = [.. Point().Matches(body.StepText).Select(m => Math.Round(double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture), 4)).Distinct()];

        // A1 0.13 + A2 0.13: the substrate's top at 0.26; the cap's at 0.56.
        Assert.Equal(0.56, z.Max(), 4);
        Assert.Contains(0.26, z);
    }

    [Theory]
    [InlineData(null, 0.3)]
    [InlineData(0.13, 0.4)]
    public void A4_is_checked(double? a2, double a4)
    {
        var issues = new IssueList();
        new BgaFamily().Describe(Part(a2, a4), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.A4");
    }
}
