using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A BGA's lid, bare die and window strip on the STEP template (requests 20261219-2300 item 1: TI
/// ALV0441A and AMC0441A lidded FCBGAs; 20261221-2230: Micron FBGA-96's 1.8 mm underside strip).
/// </summary>
public class BgaTopTests
{
    private static PackageDefinition Part(string parameters, params (string Name, double Value)[] dims)
    {
        PackageDefinition p = BgaFamilyTests.Ufbga64(parameters);
        foreach ((string name, double value) in dims)
        {
            p.Dims[name] = value;
        }

        return p;
    }

    private static string Step(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "BGA", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body!.StepText;
    }

    [Fact]
    public void A_lidded_part_has_a_flanged_lid()
    {
        string plain = Step(Part("""{ "rows": 8, "columns": 8, "kind": "lidded" }"""));
        string flanged = Step(Part("""{ "rows": 8, "columns": 8, "kind": "lidded" }""", ("Dc", 4.4), ("Tf", 0.1), ("Dt", 3.6)));
        Assert.Contains("'lid'", plain, StringComparison.Ordinal);
        Assert.Contains("'substrate'", plain, StringComparison.Ordinal);
        Assert.NotEqual(plain, flanged);
    }

    [Fact]
    public void A_bare_die_part_shows_its_die()
    {
        Assert.Contains("'die'", Step(Part("""{ "rows": 8, "columns": 8, "kind": "bare-die" }""", ("Dc", 3.0))), StringComparison.Ordinal);
    }

    [Fact]
    public void A_window_part_has_its_underside_strip()
    {
        // Columns 4 and 5 left empty for the window, the strip down the middle.
        string step = Step(Part("""{ "rows": 8, "columns": 8, "omit": ["A4:H5"] }""", ("A1", 0.2), ("Ws", 0.6), ("Hs", 0.06)));
        Assert.Contains("'strip'", step, StringComparison.Ordinal);
    }

    [Fact]
    public void A_body_under_A_max_at_its_nominal_heights_is_a_note()
    {
        // Request 20261219-2300 item 6 (TI ZCE): A1 0.13 + A2 0.30 tops out at 0.43 under A 0.6 max.
        var issues = new IssueList();
        BodyResult body = BodyGenerator.Generate(Part("""{ "rows": 8, "columns": 8 }""", ("A1", 0.13), ("A2", 0.3)), "BGA", issues)!;
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains(body.Notes, n => n.StartsWith("the body tops out at 0.43", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "rows": 8, "columns": 8 }""", "Tf")]
    [InlineData("""{ "rows": 8, "columns": 8, "kind": "lidded" }""", "Dt")]
    [InlineData("""{ "rows": 8, "columns": 8 }""", "Hs")]
    [InlineData("""{ "rows": 8, "columns": 8, "kind": "wafer-level" }""", "Dc")]
    public void Misplaced_top_dimensions_are_refused(string parameters, string dim)
    {
        var issues = new IssueList();
        new BgaFamily().Describe(Part(parameters, (dim, 0.1)), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == $"package.dims.{dim}");
    }
}
