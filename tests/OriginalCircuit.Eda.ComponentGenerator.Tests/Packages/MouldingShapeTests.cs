using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// The moulding's shape (request 20261217-0400): a qfn or dfn body stepped into a full-size base
/// under a drafted lid (MACOM AQFN-12), and a dual-row body's side draft (Mini-Circuits CD542's
/// vertical sides).
/// </summary>
public class MouldingShapeTests
{
    /// <summary>A 3 × 3 qfn, twelve terminals, its base 0.52 high under a lid 2.70 square at the top.</summary>
    internal static PackageDefinition Lidded(string lid) => PackageFamilyTests.Package("qfn", new()
    {
        ["D"] = 3.0, ["E"] = 3.0, ["A"] = Dimension.Range(0.80, 0.90), ["e"] = 0.5, ["b"] = Dimension.Range(0.20, 0.30), ["L"] = Dimension.Range(0.30, 0.50),
        ["Ab"] = 0.52, ["Dl"] = 2.70, ["El"] = 2.70,
    }, $$"""{ "nd": 3, "ne": 3{{lid}} }""");

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body;
    }

    [Fact]
    public void A_lidded_qfn_body_steps_from_its_base_to_the_lid()
    {
        PackageDefinition lidded = Lidded("");
        PackageDefinition plain = Lidded("");
        foreach (string name in new[] { "Ab", "Dl", "El" })
        {
            plain.Dims.Remove(name);
        }

        Assert.NotEqual(Body(plain).StepText, Body(lidded).StepText);
        Assert.NotEqual(Body(lidded).StepText, Body(Lidded(""", "lidDraft": 0""")).StepText);

        // The footprint is the base's: the lid changes only the 3D body.
        Assert.Equal(3.0, PackageFamilyTests.Describe(lidded).BodyLength.Nominal);
    }

    [Theory]
    [InlineData("Dl", 2.95, "package.dims.Dl")]
    [InlineData("Ab", 0.95, "package.dims.Ab")]
    [InlineData("El", null, "package.dims.El")]
    public void A_lid_that_does_not_fit_its_base_is_refused(string name, double? value, string path)
    {
        PackageDefinition p = Lidded("");
        if (value is double v)
        {
            p.Dims[name] = v;
        }
        else
        {
            p.Dims.Remove(name);
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("qfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_lid_draft_needs_a_lid()
    {
        PackageDefinition p = Lidded(""", "lidDraft": 5""");
        foreach (string name in new[] { "Ab", "Dl", "El" })
        {
            p.Dims.Remove(name);
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("qfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.lidDraft");
    }

    /// <summary>A six-lead flat-lead SOT (SOT-563 size).</summary>
    internal static PackageDefinition FlatSot(string draft) => PackageFamilyTests.Package("sot-flat-lead", new()
    {
        ["D"] = Dimension.Range(1.50, 1.70), ["E1"] = Dimension.Range(1.10, 1.30), ["E"] = Dimension.Range(1.50, 1.70), ["A"] = Dimension.Range(0.50, 0.60),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.17, 0.27), ["L"] = Dimension.Range(0.10, 0.30),
    }, $$"""{ "pinsPerSide": 3{{draft}} }""");

    [Fact]
    public void A_dual_row_body_takes_its_draft()
    {
        Assert.NotEqual(Body(FlatSot("")).StepText, Body(FlatSot(""", "draft": 0""")).StepText);

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("sot-flat-lead")!.Describe(FlatSot(""", "draft": 50"""), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.draft");
    }
}
