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
/// Leadless ceramic chip carriers (request 20261221-2000 item 1): TI's 20-terminal FK (JEDEC
/// MS-004 typicals), pin 1 at the centre of the top side, counter-clockwise, castellated lands.
/// </summary>
public class LcccFamilyTests
{
    private static PackageDefinition Fk20(string parameters = """{ "nd": 5, "ne": 5 }""") => PackageFamilyTests.Package("lccc", new()
    {
        ["D"] = Dimension.Range(8.69, 9.09), ["E"] = Dimension.Range(8.69, 9.09), ["A"] = Dimension.Range(1.63, 2.03),
        ["e"] = 1.27, ["b"] = Dimension.Range(0.56, 0.71), ["L"] = Dimension.Range(1.14, 1.40),
    }, parameters);

    [Fact]
    public void Pin_1_is_at_the_top_centre_counter_clockwise()
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("lccc")!.Describe(Fk20(), issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Footprint n = FootprintGenerator.Generate(g, "FK", null, Rotation.None, new StyleProfile(), issues)[1].Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(20, n.Pads.Count);

        // Along the top, left to right: 3 2 1 20 19.
        Pad[] top = [.. n.Pads.Where(p => p.Centre.Y > 3).OrderBy(p => p.Centre.X)];
        Assert.Equal(["3", "2", "1", "20", "19"], top.Select(p => p.Designator));
        Assert.Equal(0, top[2].Centre.X, 6);

        // Pin 4 heads the left side; the lands are Table 3-9's, reaching out past the body's edge.
        Assert.True(n.Pads.Single(p => p.Designator == "4").Centre.X < -4);
        Assert.True(top[2].Centre.Y + (top[2].Height / 2) > 9.09 / 2);
        Assert.Contains(FootprintGenerator.Generate(g, "FK", null, Rotation.None, new StyleProfile(), issues)[1].Notes, x => x.Contains("Table 3-9", StringComparison.Ordinal));
    }

    [Fact]
    public void Its_body_s_contacts_sit_on_the_lands()
    {
        var issues = new IssueList();
        PackageDefinition p = Fk20();
        PackageGeometry g = PackageFamilies.Find("lccc")!.Describe(p, issues)!;
        Footprint n = FootprintGenerator.Generate(g, "FK", null, Rotation.None, new StyleProfile(), issues)[1].Footprint;
        BodyResult body = BodyGenerator.Generate(p, "FK", issues)!;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(20, body.Terminals.Count);
        Assert.All(body.Terminals, t => Assert.True(
            n.Pads.Single(pad => pad.Designator == t.Name).Bounds.Contains(new Vec2(t.X, t.Y), 1e-3),
            $"terminal {t.Name} at ({t.X}, {t.Y}) is off its land"));
    }

    [Fact]
    public void An_even_ne_is_refused()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("lccc")!.Describe(Fk20("""{ "nd": 5, "ne": 4 }"""), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.ne");
    }
}
