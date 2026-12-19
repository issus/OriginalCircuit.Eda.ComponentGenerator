using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Dual-row lead numbering with empty places (request 20261219-1030: Broadcom ASSR-601J, an SO-16
/// with 12 leads numbered 1-10, 15 and 16): params.numbering "places" keeps each lead's place
/// number, as a dip does; the default numbers the leads in sequence.
/// </summary>
public class DualRowNumberingTests
{
    private static PackageDefinition So16(string parameters) => PackageFamilyTests.Package("soic", new()
    {
        ["D"] = new Dimension(9.8, 9.9, 10.0), ["E1"] = new Dimension(3.8, 3.9, 4.0), ["E"] = Dimension.Range(5.8, 6.2),
        ["A"] = new Dimension(null, null, 1.75), ["A1"] = Dimension.Range(0.1, 0.25), ["e"] = 1.27,
        ["b"] = Dimension.Range(0.31, 0.51), ["c"] = Dimension.Range(0.1, 0.25), ["L"] = Dimension.Range(0.4, 1.27),
        ["E2"] = Dimension.Range(2.0, 2.2), ["D2"] = Dimension.Range(3.0, 3.2),
    }, parameters);

    private static (PackageGeometry Geometry, string Pad) Describe(string parameters)
    {
        PackageDefinition p = So16(parameters);
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("soic")!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (g!, g!.ExposedPads.Single().Designator);
    }

    private static List<string> Numbers(PackageGeometry g) => g.AllLeads.Select(x => x.Lead.Designator).Order(Comparer<string>.Create((a, b) => int.Parse(a, System.Globalization.CultureInfo.InvariantCulture).CompareTo(int.Parse(b, System.Globalization.CultureInfo.InvariantCulture)))).ToList();

    [Fact]
    public void Places_numbering_keeps_each_lead_s_place_number()
    {
        (PackageGeometry g, string pad) = Describe("""{ "pinsPerSide": 8, "omit": [11, 12, 13, 14], "numbering": "places" }""");
        Assert.Equal(["1", "2", "3", "4", "5", "6", "7", "8", "9", "10", "15", "16"], Numbers(g));
        Assert.Equal("17", pad);

        // Lead 15 sits at place 15: the second lead from the top of the right row.
        (LeadRow row15, Lead lead15) = g.AllLeads.Single(x => x.Lead.Designator == "15");
        (LeadRow row10, Lead lead10) = g.AllLeads.Single(x => x.Lead.Designator == "10");
        Assert.Equal(row10.Side, row15.Side);
        Assert.Equal(5 * 1.27, Math.Abs(lead15.Offset - lead10.Offset), 6);
    }

    [Fact]
    public void The_body_numbers_its_leads_as_the_footprint_does()
    {
        var issues = new IssueList();
        string step = OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(So16("""{ "pinsPerSide": 8, "omit": [11, 12, 13, 14], "numbering": "places" }"""), "X", issues)!.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains("'pin15'", step, StringComparison.Ordinal);
        Assert.DoesNotContain("'pin11'", step, StringComparison.Ordinal);

        string sequence = OriginalCircuit.Eda.ComponentGenerator.Bodies.BodyGenerator.Generate(So16("""{ "pinsPerSide": 8, "omit": [11, 12, 13, 14] }"""), "X", issues)!.StepText;
        Assert.Contains("'pin11'", sequence, StringComparison.Ordinal);
        Assert.DoesNotContain("'pin15'", sequence, StringComparison.Ordinal);
    }

    [Fact]
    public void The_default_numbers_the_leads_in_sequence()
    {
        (PackageGeometry g, string pad) = Describe("""{ "pinsPerSide": 8, "omit": [11, 12, 13, 14] }""");
        Assert.Equal([.. Enumerable.Range(1, 12).Select(i => i.ToString(System.Globalization.CultureInfo.InvariantCulture))], Numbers(g));
        Assert.Equal("13", pad);
        Assert.Equal(Numbers(g), Numbers(Describe("""{ "pinsPerSide": 8, "omit": [11, 12, 13, 14], "numbering": "sequence" }""").Geometry));
    }

    [Fact]
    public void An_unknown_numbering_is_refused()
    {
        PackageDefinition p = So16("""{ "pinsPerSide": 8, "numbering": "zigzag" }""");
        var issues = new IssueList();
        PackageFamilies.Find("soic")!.Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.numbering");
    }
}
