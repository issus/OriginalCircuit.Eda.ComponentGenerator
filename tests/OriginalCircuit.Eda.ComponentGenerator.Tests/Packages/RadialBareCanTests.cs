using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// params.can bare on a radial (request 20261224-0745): a through-hole polymer capacitor's bare
/// aluminium can, with a flat top, its polarity printed there, a crimped neck and a rolled end round
/// the seal, in place of the sleeved can.
/// </summary>
public class RadialBareCanTests
{
    private const string Bare = """{ "polarised": true, "can": "bare" }""";

    private static PackageDefinition Can(double diameter, double height, string parameters = Bare, BodyOptions? body = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("radial", new()
        {
            ["D"] = diameter, ["A"] = height, ["e"] = diameter >= 8 ? 3.5 : diameter >= 5 ? 2.0 : 1.5, ["b"] = 0.45, ["L"] = 3.0,
        }, parameters);
        p.Body = body;
        return p;
    }

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return Assert.IsType<BodyResult>(body);
    }

    private static List<Issue> Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageFamilies.Find("radial")!.Describe(p, issues);
        return [.. issues.All];
    }

    /// <summary>The radii of the STEP text's toroidal surfaces, each as major and minor.</summary>
    private static List<(double Major, double Minor)> Tori(string step) =>
        [.. System.Text.RegularExpressions.Regex.Matches(step, @"TOROIDAL_SURFACE\('[^']*',#\d+,([0-9.E+-]+),([0-9.E+-]+)\)")
            .Select(m => (Math.Round(double.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture), 6), Math.Round(double.Parse(m.Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture), 6)))];

    [Fact]
    public void A_bare_can_is_aluminium_with_its_mark_on_the_top_and_no_sleeve()
    {
        BodyResult can = Body(Can(8, 12));
        Assert.Contains("'bare aluminium can'", can.StepText, StringComparison.Ordinal);
        Assert.Contains("'can marking'", can.StepText, StringComparison.Ordinal);
        Assert.Contains("'rubber seal'", can.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("sleeve", can.StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("stripe", can.StepText, StringComparison.Ordinal);
        Assert.Equal(12.0, can.Height, 6);
        Assert.Equal(-1.75, can.Terminals.Single(t => t.Name == "1").X, 6);
        Assert.Equal(1.75, can.Terminals.Single(t => t.Name == "2").X, 6);
        Assert.Empty(Describe(Can(8, 12)));
    }

    [Fact]
    public void Its_sizes_scale_with_the_diameter()
    {
        // An 8 mm can: a 0.48 edge, a 0.48 crimp, and a rolled end 0.72 wide.
        List<(double Major, double Minor)> tori = Tori(Body(Can(8, 12)).StepText);
        Assert.Contains((3.52, 0.48), tori);
        Assert.Contains((4.0, 0.48), tori);
        Assert.Contains((3.64, 0.36), tori);
    }

    [Fact]
    public void Its_sizes_can_be_given()
    {
        BodyResult can = Body(Can(8, 12, """{ "polarised": true, "can": "bare", "crimpDepth": 0.3, "crimpHeight": 2.0, "rimWidth": 0.6, "topMarkInset": 1.5 }""", new BodyOptions { TopRound = 0.7 }));
        List<(double Major, double Minor)> tori = Tori(can.StepText);
        Assert.Contains((3.3, 0.7), tori);
        Assert.Contains((4.0, 0.3), tori);
        Assert.Contains((3.7, 0.3), tori);
        Assert.DoesNotContain(can.Notes, n => n.Contains("top round", StringComparison.Ordinal) || n.Contains("crimp", StringComparison.Ordinal) || n.Contains("rim width", StringComparison.Ordinal) || n.Contains("top mark inset", StringComparison.Ordinal));
        Assert.Contains(Body(Can(8, 12)).Notes, n => n.StartsWith("assumed crimp height", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(4, 5.8)]
    [InlineData(5, 6)]
    [InlineData(6.3, 5.8)]
    [InlineData(8, 6.5)]
    [InlineData(10, 8)]
    [InlineData(10, 20)]
    public void The_usual_sizes_are_drawn(double diameter, double height)
    {
        BodyResult can = Body(Can(diameter, height));
        Assert.Equal(height, can.Height, 6);
        Assert.DoesNotContain(can.Notes, n => n.StartsWith("simplified", StringComparison.Ordinal));
    }

    [Fact]
    public void Formed_leads_keep_their_kink_and_its_notes()
    {
        PackageDefinition p = Can(8, 12);
        p.Dims["e"] = 5.0;
        p.Dims["e1"] = 3.5;
        p.Dims["A1"] = 2.5;
        BodyResult can = Body(p);
        Assert.Equal(2.5, can.Terminals.Single(t => t.Name == "2").X, 6);
        Assert.Equal(12.0, can.Height, 6);
        Assert.Contains(can.Notes, n => n.StartsWith("assumed joggle angle = 45", StringComparison.Ordinal));
    }

    [Fact]
    public void The_can_and_its_mark_take_the_colours_given()
    {
        string step = Body(Can(8, 12, body: new BodyOptions { Colour = "#FF0000", MarkColour = "#0000FF" })).StepText;
        Assert.DoesNotContain("'bare aluminium can'", step, StringComparison.Ordinal);
        Assert.Matches(@"COLOUR_RGB\('body',1\.?0*,0\.?0*,0\.?0*\)", step);
        Assert.Matches(@"COLOUR_RGB\('polarity mark',0\.?0*,0\.?0*,1\.?0*\)", step);

        // It has no stripe to colour.
        Assert.Contains(Describe(Can(8, 12, body: new BodyOptions { StripeColour = "#0000FF" })), i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.stripeColour");
    }

    [Fact]
    public void It_has_a_mark_and_a_vent_only_when_asked()
    {
        Assert.DoesNotContain("'can marking'", Body(Can(8, 12, """{ "polarised": true, "can": "bare", "stripe": "none" }""")).StepText, StringComparison.Ordinal);
        // A bipolar can is bare without a style, and has no mark.
        Assert.DoesNotContain("'can marking'", Body(Can(8, 12, """{ "can": "bare" }""")).StepText, StringComparison.Ordinal);
        int plain = Body(Can(8, 12)).StepText.Split("ADVANCED_FACE").Length;
        Assert.True(Body(Can(8, 12, """{ "polarised": true, "can": "bare", "vent": "cross" }""")).StepText.Split("ADVANCED_FACE").Length > plain);
    }

    [Fact]
    public void Sleeved_is_the_can_drawn_without_the_setting()
    {
        Assert.Equal(Body(Can(8, 12, """{ "polarised": true }""")).StepText, Body(Can(8, 12, """{ "polarised": true, "can": "sleeved" }""")).StepText);
    }

    [Theory]
    [InlineData("""{ "polarised": true, "can": "bare", "stripe": "negative" }""", "stripe")]
    [InlineData("""{ "polarised": true, "can": "bare", "stripe": "both" }""", "stripe")]
    [InlineData("""{ "polarised": true, "can": "bare", "style": "plain" }""", "can")]
    [InlineData("""{ "polarised": true, "can": "bare", "crimpDepth": 0 }""", "crimpDepth")]
    [InlineData("""{ "polarised": true, "can": "bare", "rimWidth": -1 }""", "rimWidth")]
    [InlineData("""{ "polarised": true, "crimpHeight": 2 }""", "crimpHeight")]
    [InlineData("""{ "can": "bare", "topMarkInset": 1 }""", "topMarkInset")]
    [InlineData("""{ "polarised": true, "can": "round" }""", "can")]
    public void Settings_that_make_no_sense_are_refused(string parameters, string parameter)
    {
        Assert.Contains(Describe(Can(8, 12, parameters)), i => i.Severity == IssueSeverity.Error && i.Path == $"package.params.{parameter}");
    }

    [Theory]
    [InlineData(8, 12, """{ "polarised": true, "can": "bare", "crimpHeight": 0.5 }""", "crimp")]
    [InlineData(8, 2.5, Bare, "crimp")]
    [InlineData(8, 12, """{ "polarised": true, "can": "bare", "crimpDepth": 2.5 }""", "quarter")]
    [InlineData(5, 8, """{ "polarised": true, "can": "bare", "topMarkInset": 2.3 }""", "top mark")]
    public void Sizes_that_don_t_fit_are_errors_that_say_why(double diameter, double height, string parameters, string why)
    {
        var issues = new IssueList();
        Assert.Null(BodyGenerator.Generate(Can(diameter, height, parameters), "X", issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains(why, StringComparison.Ordinal));
    }

    [Fact]
    public void Leads_wider_than_the_rolled_end_leaves_open_are_an_error()
    {
        PackageDefinition p = Can(8, 12);
        p.Dims["e"] = 6.5;
        var issues = new IssueList();
        Assert.Null(BodyGenerator.Generate(p, "X", issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("rolled end", StringComparison.Ordinal));
    }
}
