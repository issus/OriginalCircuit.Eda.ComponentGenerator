using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Packages.Families;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Wafer-level parts on copper pillars rather than solder balls (TI's PowerWCSP: rounded-square
/// pillars 0.155–0.175 on 0.35 pitch, 0.07–0.10 high): the body draws pillars, and the footprint is
/// the manufacturer's, since IPC-7351's ball lands are for collapsing balls.
/// </summary>
public class BgaPillarTests
{
    /// <summary>A 2 × 2 pillar die, 0.7 mm square (an illustrative size, not TI's drawing).</summary>
    private static PackageDefinition Die(string parameters = """{ "rows": 2, "columns": 2, "kind": "wafer-level", "terminals": "pillar" }""", bool height = true)
    {
        PackageDefinition p = PackageFamilyTests.Package("bga", new()
        {
            ["D"] = 0.7, ["E"] = 0.7, ["A"] = new Dimension(null, null, 0.4),
            ["b"] = new Dimension(0.155, 0.165, 0.175), ["e"] = 0.35,
        }, parameters);
        if (height)
        {
            p.Dims["A1"] = new Dimension(0.07, 0.085, 0.10);
        }

        return p;
    }

    private static ManufacturerLandPattern Lands() => new() { PadWidth = 0.2, Shape = PadShapeName.RoundRect, CornerRatio = 0.25 };

    [Fact]
    public void The_body_stands_on_pillars()
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(Die(), "YWD", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["A1", "A2", "B1", "B2"], body.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        Assert.Contains("pillar A1", body.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("ball A1", body.StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void The_footprint_is_the_manufacturer_s_only()
    {
        PackageGeometry g = new BgaFamily().Describe(Die(), new IssueList())!;
        Assert.NotNull(g.ManufacturerOnly);

        var issues = new IssueList();
        FootprintGenerator.Generate(g, "YWD", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");

        issues = new IssueList();
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(g, "YWD", Lands(), Rotation.None, new StyleProfile(), issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(4, result.Footprint.Pads.Count);
        Assert.All(result.Footprint.Pads, p => Assert.Equal(PadShape.RoundedRectangle, p.Shape));
    }

    [Fact]
    public void Balls_keep_the_IPC_lands()
    {
        PackageGeometry g = new BgaFamily().Describe(Die("""{ "rows": 2, "columns": 2, "kind": "wafer-level" }"""), new IssueList())!;
        Assert.Null(g.ManufacturerOnly);
    }

    [Theory]
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "pillar" }""", false, null, "package.dims.A1")]
    [InlineData("""{ "rows": 2, "columns": 2 }""", true, 0.03, "package.dims.R")]
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "pillar" }""", true, 0.1, "package.dims.R")]
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "post" }""", true, null, "package.params.terminals")]
    public void Bad_pillar_definitions_are_refused_at_their_path(string parameters, bool height, double? radius, string path)
    {
        PackageDefinition p = Die(parameters, height);
        if (radius is double r)
        {
            p.Dims["R"] = r;
        }

        var issues = new IssueList();
        new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_pillar_can_stand_on_a_solder_cap()
    {
        // EPC's pillar dies (library part 1495; request 20261214-1000 item 4): a solder cap under
        // each pillar, between it and the board, within A1.
        PackageDefinition capped = Die();
        capped.Dims["A3"] = 0.03;
        capped.Dims["b1"] = 0.18;
        var issues = new IssueList();
        Assert.NotNull(new BgaFamily().Describe(capped, issues));
        BodyResult withCap = Assert.IsType<BodyResult>(BodyGenerator.Generate(capped, "YWD", issues));
        BodyResult plain = Assert.IsType<BodyResult>(BodyGenerator.Generate(Die(), "YWD", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains("'cap", withCap.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("'cap", plain.StepText, StringComparison.Ordinal);
        Assert.Equal(4, withCap.Terminals.Count);
    }

    [Theory]
    [InlineData("""{ "rows": 2, "columns": 2 }""", 0.03, null, "package.dims.A3")] // moulded balls take no cap (a wafer-level die takes A3 as its coating)
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "pillar" }""", 0.085, null, "package.dims.A3")] // the whole of A1
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "pillar" }""", 0.0, null, "package.dims.A3")]
    [InlineData("""{ "rows": 2, "columns": 2, "terminals": "pillar" }""", null, 0.18, "package.dims.b1")] // a diameter without a height
    public void Bad_solder_caps_are_refused_at_their_path(string parameters, double? height, double? diameter, string path)
    {
        PackageDefinition p = Die(parameters);
        if (height is double h)
        {
            p.Dims["A3"] = h;
        }

        if (diameter is double d)
        {
            p.Dims["b1"] = d;
        }

        var issues = new IssueList();
        new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    /// <summary>
    /// Flat bumps that do not collapse (EPC's dies: 250 µm wide, 120 high; library parts 1473 and
    /// 1475, request 20261214-1000 item 2): IPC-7351 gives them no land goals, so the footprint is the
    /// manufacturer's, and the body stands on low round posts rather than spheres.
    /// </summary>
    private static PackageDefinition Bumped()
    {
        PackageDefinition p = Die("""{ "rows": 2, "columns": 2, "kind": "wafer-level", "terminals": "bump" }""", height: false);
        p.Dims["b"] = 0.25;
        p.Dims["A1"] = 0.12;
        return p;
    }

    [Fact]
    public void Flat_bumps_take_the_manufacturer_s_lands_and_stand_on_round_posts()
    {
        PackageGeometry g = new BgaFamily().Describe(Bumped(), new IssueList())!;
        Assert.Contains("do not collapse", g.ManufacturerOnly, StringComparison.Ordinal);

        var issues = new IssueList();
        FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");

        issues = new IssueList();
        FootprintResult result = Assert.Single(FootprintGenerator.Generate(g, "X", new ManufacturerLandPattern { PadWidth = 0.23, Shape = PadShapeName.Octagon }, Rotation.None, new StyleProfile(), issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(4, result.Footprint.Pads.Count);

        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(Bumped(), "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain("ball A1", body.StepText, StringComparison.Ordinal);
        Assert.Equal(4, body.Terminals.Count);
    }

    /// <summary>
    /// Domed bumps (EPC2040's side view: 208 wide, 165 high; library part 1794, request
    /// 20261215-0100 item 4): a solder sphere b across resting on the board, cut off at the body.
    /// </summary>
    [Fact]
    public void Bumps_can_be_domes()
    {
        PackageDefinition domed = Die("""{ "rows": 2, "columns": 2, "kind": "wafer-level", "terminals": "bump", "bumpShape": "ball" }""", height: false);
        domed.Dims["b"] = 0.208;
        domed.Dims["A1"] = 0.165;
        PackageDefinition flat = Bumped();
        flat.Dims["b"] = 0.208;
        flat.Dims["A1"] = 0.165;
        var issues = new IssueList();
        Assert.NotNull(new BgaFamily().Describe(domed, issues));
        BodyResult dome = Assert.IsType<BodyResult>(BodyGenerator.Generate(domed, "X", issues));
        BodyResult post = Assert.IsType<BodyResult>(BodyGenerator.Generate(flat, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains("ball A1", dome.StepText, StringComparison.Ordinal);
        Assert.NotEqual(post.StepText, dome.StepText);
        Assert.Equal(4, dome.Terminals.Count);
    }

    [Theory]
    [InlineData("""{ "rows": 2, "columns": 2, "kind": "wafer-level", "terminals": "pillar", "bumpShape": "ball" }""", 0.12)] // not bumps
    [InlineData("""{ "rows": 2, "columns": 2, "kind": "wafer-level", "terminals": "bump", "bumpShape": "ball" }""", 0.3)]   // higher than wide
    public void Bad_bump_shapes_are_refused(string parameters, double height)
    {
        PackageDefinition p = Die(parameters, height: false);
        p.Dims["b"] = 0.25;
        p.Dims["A1"] = height;
        var issues = new IssueList();
        new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.bumpShape");
    }

    [Theory]
    [InlineData(false, null, "package.dims.A1")] // a bump's height has no typical value
    [InlineData(true, 0.05, "package.dims.R")] // a bump is round
    public void Bad_bump_definitions_are_refused_at_their_path(bool height, double? radius, string path)
    {
        PackageDefinition p = Bumped();
        if (!height)
        {
            p.Dims.Remove("A1");
        }

        if (radius is double r)
        {
            p.Dims["R"] = r;
        }

        var issues = new IssueList();
        new BgaFamily().Describe(p, issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_square_pillar_takes_a_zero_radius()
    {
        PackageDefinition p = Die();
        p.Dims["R"] = 0;
        var issues = new IssueList();
        Assert.NotNull(new BgaFamily().Describe(p, issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(BodyGenerator.Generate(p, "YWD", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }
}
