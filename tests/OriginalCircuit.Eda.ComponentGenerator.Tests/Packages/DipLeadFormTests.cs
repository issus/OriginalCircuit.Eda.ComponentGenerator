using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Toshiba's DIP lead forms (request 20261219-2030): the wide lead form, 7.62 at the body formed out
/// to 10.16 at the board (eF and eA), and the DIP4's bevel along the pin 1-2 edge.
/// </summary>
public class DipLeadFormTests
{
    private static PackageDefinition Wide(double? formed)
    {
        PackageDefinition p = DipFamilyTests.Pdip8();
        p.Dims["eA"] = 10.16;
        if (formed is double f)
        {
            p.Dims["eF"] = f;
        }

        return p;
    }

    private static (PackageGeometry? Geometry, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (PackageFamilies.Find("dip")!.Describe(p, issues), issues);
    }

    private static string? Step(PackageDefinition p, IssueList issues) => BodyGenerator.Generate(p, "X", issues)?.StepText;

    [Fact]
    public void A_wide_lead_form_keeps_the_holes_at_eA_and_splays_the_body_leads()
    {
        (PackageGeometry? straight, _) = Describe(Wide(null));
        (PackageGeometry? splayed, IssueList issues) = Describe(Wide(7.62));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(JsonSerializer.Serialize(straight!.Rows), JsonSerializer.Serialize(splayed!.Rows));

        var built = new IssueList();
        string? formed = Step(Wide(7.62), built);
        Assert.False(built.HasErrors, string.Join("; ", built.All));
        Assert.NotEqual(Step(Wide(null), new IssueList()), formed);
    }

    [Theory]
    [InlineData(10.16)]
    [InlineData(6.0)]
    public void eF_must_lie_between_the_body_and_eA(double formed)
    {
        (_, IssueList issues) = Describe(Wide(formed));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.eF");
    }

    [Fact]
    public void A_dip_takes_a_pin_1_bevel()
    {
        // Toshiba's DIP4: the bevel with a dimple in place of the end notch.
        PackageDefinition p = DipFamilyTests.Pdip8();
        p.Body = new BodyOptions { Pin1Bevel = 0.3, Pin1Dot = true };
        var issues = new IssueList();
        string? bevelled = Step(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.pin1Bevel");
        PackageDefinition plain = DipFamilyTests.Pdip8();
        plain.Body = new BodyOptions { Pin1Dot = true };
        Assert.NotEqual(Step(plain, new IssueList()), bevelled);
    }

    /// <summary>The bevel also cuts through the default end notch (STEP 0f308fd).</summary>
    [Fact]
    public void The_bevel_works_with_the_end_notch()
    {
        PackageDefinition p = DipFamilyTests.Pdip8();
        p.Body = new BodyOptions { Pin1Bevel = 0.3 };
        var issues = new IssueList();
        string? bevelled = Step(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(Step(DipFamilyTests.Pdip8(), new IssueList()), bevelled);
    }
}
