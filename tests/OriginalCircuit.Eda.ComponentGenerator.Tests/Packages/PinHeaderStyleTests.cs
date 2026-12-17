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
/// Breakaway pin headers on the STEP library's template: vertical and right angle, through-hole and
/// surface mount. Rows run down Y, row 1 on the left and pin 1 at its top; a right-angle insulator
/// lies to the right of its holes, and one row's surface-mount feet alternate, pin 1's to the right.
/// </summary>
public class PinHeaderStyleTests
{
    private static PackageDefinition Header(Dictionary<string, Dimension> dims, string parameters) => PackageFamilyTests.Package("pin-header", dims, parameters);

    private static PackageDefinition RightAngle(int rows = 2) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 5.08, ["L"] = 3.0, ["L1"] = 6.0, ["L2"] = 1.5, ["E"] = 2.54 },
        $$"""{ "pins": 5, "rows": {{rows}}, "style": "right-angle" }""");

    private static PackageDefinition SurfaceMount(int rows, double span) => Header(
        new() { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 3.18, ["E1"] = span },
        $$"""{ "pins": 6, "rows": {{rows}}, "mount": "smd" }""");

    private static PackageGeometry Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find(p.Family)!.Describe(p, issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return g!;
    }

    private static Footprint Generate(PackageDefinition p, ManufacturerLandPattern? pads = null)
    {
        var issues = new IssueList();
        Footprint f = Assert.Single(FootprintGenerator.Generate(Describe(p), "HDR", pads, Rotation.None, new StyleProfile(), issues)).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "HDR", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body;
    }

    /// <summary>Every body terminal's contact lies on the footprint's pad of the same number.</summary>
    private static void TerminalsOnPads(BodyResult body, Footprint f)
    {
        Assert.Equal(f.Pads.Count, body.Terminals.Count);
        Assert.All(body.Terminals, t => Assert.True(
            f.Pads.Single(p => p.Designator == t.Name).Bounds.Contains(new Vec2(t.X, t.Y), 1e-3),
            $"terminal {t.Name} at ({t.X}, {t.Y}) is off its pad"));
    }

    [Fact]
    public void A_right_angle_header_lies_right_of_its_holes_and_the_courtyard_takes_in_its_posts()
    {
        PackageGeometry g = Describe(RightAngle());

        // The nearest holes are at x 1.27: the insulator's rear 1.5 beyond, 2.54 deep, the posts 6.0 further.
        Assert.Equal(2.77, g.Outline!.Min(v => v.X), 6);
        Assert.Equal(5.31, g.Outline!.Max(v => v.X), 6);
        Assert.Equal(6.35, g.Outline!.Max(v => v.Y), 6);
        Footprint f = Generate(RightAngle());
        FootprintLine[] courtyard = [.. f.Graphics.OfType<FootprintLine>().Where(l => l.Layer == FootprintLayer.TopCourtyard)];
        Assert.True(courtyard.Max(l => Math.Max(l.Start.X, l.End.X)) >= 11.31 - 1e-6, "the courtyard reaches past the posts' tips");
        Assert.Equal(new Vec2(-1.27, 5.08), f.Pads.Single(p => p.Designator == "1").Centre);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void A_right_angle_header_s_body_terminals_sit_on_their_holes(int rows)
    {
        PackageDefinition p = RightAngle(rows);
        TerminalsOnPads(Body(p), Generate(p));
    }

    [Fact]
    public void Several_rows_of_vertical_posts_are_named_by_place()
    {
        PackageDefinition p = ThroughHoleFamilyTests.Header();
        TerminalsOnPads(Body(p), Generate(p, ThroughHoleFamilyTests.HeaderPads()));
    }

    [Fact]
    public void One_row_of_surface_mount_feet_alternates_pin_1_to_the_right()
    {
        PackageGeometry g = Describe(SurfaceMount(1, 5.0));
        LeadRow right = g.Rows.Single(r => r.Side == PackageSide.Right), left = g.Rows.Single(r => r.Side == PackageSide.Left);
        Assert.Equal(["1", "3", "5"], right.Leads.Select(l => l.Designator).Order(StringComparer.Ordinal));
        Assert.Equal(["2", "4", "6"], left.Leads.Select(l => l.Designator).Order(StringComparer.Ordinal));

        // The feet reach E1/2 out; each contact runs from under the post's far side to the tip.
        Assert.Equal(2.5, right.TipDistance.Nominal, 6);
        Assert.Equal(2.5 + 0.32, right.TerminalLength.Nominal, 6);

        PackageDefinition p = SurfaceMount(1, 5.0);
        Footprint f = Generate(p, new ManufacturerLandPattern { PadWidth = 1.0, PadLength = 3.0, RowSpacing = 3.0 });
        Assert.Equal(new Vec2(1.5, 6.35), f.Pads.Single(x => x.Designator == "1").Centre);
        Assert.Equal(new Vec2(-1.5, 3.81), f.Pads.Single(x => x.Designator == "2").Centre);
        TerminalsOnPads(Body(p), f);
    }

    [Fact]
    public void Two_rows_of_surface_mount_feet_run_outward()
    {
        PackageDefinition p = SurfaceMount(2, 7.5);
        Footprint f = Generate(p, new ManufacturerLandPattern { PadWidth = 1.0, PadLength = 2.5, RowSpacing = 5.5 });
        Assert.Equal(new Vec2(-2.75, 6.35), f.Pads.Single(x => x.Designator == "1").Centre);
        Assert.Equal(new Vec2(2.75, 6.35), f.Pads.Single(x => x.Designator == "2").Centre);
        TerminalsOnPads(Body(p), f);
    }

    [Fact]
    public void A_surface_mount_header_needs_the_manufacturer_s_pads()
    {
        var issues = new IssueList();
        FootprintGenerator.Generate(Describe(SurfaceMount(1, 5.0)), "HDR", null, Rotation.None, new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "landPatterns.manufacturer");
    }

    [Theory]
    [InlineData("""{ "pins": 4, "mount": "smd", "style": "right-angle" }""", null, "package.params.style")]
    [InlineData("""{ "pins": 4, "rows": 3, "mount": "smd" }""", null, "package.params.rows")]
    [InlineData("""{ "pins": 4, "mount": "smd" }""", null, "package.dims.L")]
    [InlineData("""{ "pins": 4, "style": "right-angle" }""", null, "package.dims.A2")]
    [InlineData("""{ "pins": 4 }""", "L1", "package.dims.L1")]
    [InlineData("""{ "pins": 4 }""", "E1", "package.dims.E1")]
    public void Dimensions_and_styles_that_don_t_go_together_are_refused(string parameters, string? extra, string path)
    {
        var dims = new Dictionary<string, Dimension> { ["e"] = 2.54, ["b"] = 0.64, ["A"] = 8.54, ["A2"] = 2.54, ["L"] = 3.0 };
        if (extra is not null)
        {
            dims[extra] = 6.0;
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("pin-header")!.Describe(Header(dims, parameters), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }
}
