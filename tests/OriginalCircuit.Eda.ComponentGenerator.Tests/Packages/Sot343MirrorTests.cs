using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Infineon's SOT343 is the mirror image of JEDEC's SOT-143: its wide lead is pin 2, at the bottom
/// left, e1 below pin 1. params.widePin 2 draws it.
/// </summary>
public class Sot343MirrorTests
{
    /// <summary>A SOT-343 (SC-70-4): pitch 1.30, the wide lead 0.55–0.70 at 1.15 from the other left pin.</summary>
    private static PackageDefinition Sot343(string? parameters) => PackageFamilyTests.Package("sot-143", new()
    {
        ["D"] = Dimension.Range(1.80, 2.20), ["E1"] = Dimension.Range(1.15, 1.35), ["E"] = Dimension.Range(1.80, 2.40), ["A"] = new Dimension(null, null, 1.10),
        ["e"] = 1.30, ["e1"] = 1.15, ["b"] = Dimension.Range(0.25, 0.40), ["b1"] = Dimension.Range(0.55, 0.70), ["L"] = Dimension.Range(0.26, 0.46),
    }, parameters);

    [Fact]
    public void Wide_pin_2_mirrors_the_left_row()
    {
        PackageGeometry g = PackageFamilyTests.Describe(Sot343("""{ "widePin": 2 }"""));
        LeadRow left = g.Rows.Single(r => r.Side == PackageSide.Left);
        Lead pin1 = left.Leads.Single(l => l.Designator == "1"), pin2 = left.Leads.Single(l => l.Designator == "2");
        Assert.Equal(0.65, pin1.Offset, 9);
        Assert.Null(pin1.Width);
        Assert.Equal(-0.5, pin2.Offset, 9);
        Assert.Equal(0.625, pin2.Width!.Value.Nominal, 9);

        // The JEDEC order is unchanged: pin 1 wide, 1.15 above pin 2.
        LeadRow jedec = PackageFamilyTests.Describe(Sot343(null)).Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(0.5, jedec.Leads.Single(l => l.Designator == "1").Offset, 9);
        Assert.Equal(-0.65, jedec.Leads.Single(l => l.Designator == "2").Offset, 9);
    }

    [Fact]
    public void Pad_2_is_the_wide_one_and_the_body_matches_the_pads()
    {
        PackageDefinition p = Sot343("""{ "widePin": 2 }""");
        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(PackageFamilyTests.Describe(p), "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            Pad wide = f.Pads.MaxBy(x => x.Bounds.Height)!;
            Assert.Equal("2", wide.Designator);
            Assert.True(wide.Centre.X < 0 && wide.Centre.Y < 0, $"{f.Name}: pad 2 at {wide.Centre}");
        }

        // The body's leads follow: its terminal contacts are checked against the pads, pin by pin.
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(-0.5, body!.Terminals.Single(t => t.Name == "2").Y, 2);
        Assert.Equal(0.65, body.Terminals.Single(t => t.Name == "1").Y, 2);
        Assert.NotEqual(BodyGenerator.Generate(Sot343(null), "X", new IssueList())!.StepText, body.StepText);
    }

    [Fact]
    public void Only_a_left_pin_can_be_the_wide_one()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("sot-143")!.Describe(Sot343("""{ "widePin": 3 }"""), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.widePin");
    }

    [Fact]
    public void Without_e1_the_wide_lead_is_flush_with_the_lead_across_from_it()
    {
        PackageDefinition p = Sot343("""{ "widePin": 2 }""");
        p.Dims.Remove("e1");
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("sot-143")!.Describe(p, issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "package.dims.e1");

        // e + (b - b1)/2 = 1.30 + (0.325 - 0.625)/2 = 1.15: pin 2's lower edge, -0.5 - 0.3125, meets
        // pin 3's, -0.65 - 0.1625.
        Lead pin2 = g.Rows.Single(r => r.Side == PackageSide.Left).Leads.Single(l => l.Designator == "2");
        Assert.Equal(-0.5, pin2.Offset, 9);
        Assert.Equal(1.15, OriginalCircuit.Eda.ComponentGenerator.Packages.Families.Sot143Family.Pitch1(p), 9);
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(-0.5, body!.Terminals.Single(t => t.Name == "2").Y, 2);
    }
}
