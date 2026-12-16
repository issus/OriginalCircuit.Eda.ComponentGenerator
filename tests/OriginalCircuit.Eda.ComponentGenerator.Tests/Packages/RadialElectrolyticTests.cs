using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A polarised radial part is drawn as an aluminium electrolytic can (the STEP library's
/// RadialCapacitor): sleeve, stripe over the negative lead, groove and rubber seal, and a vent only when
/// params.vent asks for one. A plain style keeps the cylinder.
/// </summary>
public class RadialElectrolyticTests
{
    private static PackageDefinition Can(double diameter, string? parameters = """{ "polarised": true }""", BodyOptions? body = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("radial", new()
        {
            ["D"] = Dimension.Tolerance(diameter, 0.5), ["A"] = Dimension.Tolerance(11.0, 1.0),
            ["e"] = Dimension.Tolerance(diameter >= 8 ? 3.5 : 2.0, 0.5), ["b"] = Dimension.Tolerance(0.5, 0.05),
        }, parameters);
        p.Body = body;
        return p;
    }

    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(p, "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body;
    }

    private static int Faces(PackageDefinition p) => Body(p).StepText.Split("ADVANCED_FACE").Length;

    [Fact]
    public void A_polarised_radial_part_is_an_electrolytic_can_with_pin_1_positive_on_the_left()
    {
        BodyResult can = Body(Can(5));
        Assert.Contains("'black sleeve'", can.StepText, StringComparison.Ordinal);
        Assert.Contains("'polarity stripe'", can.StepText, StringComparison.Ordinal);
        Assert.Contains("'rubber seal'", can.StepText, StringComparison.Ordinal);
        Assert.Equal(-1.0, can.Terminals.Single(t => t.Name == "1").X, 6);
        Assert.Equal(1.0, can.Terminals.Single(t => t.Name == "2").X, 6);
        Assert.Equal(12.0, can.Height, 3);

        // Unpolarised, or asked for plainly, it stays a cylinder.
        Assert.DoesNotContain("'black sleeve'", Body(Can(5, null)).StepText, StringComparison.Ordinal);
        Assert.DoesNotContain("'black sleeve'", Body(Can(5, """{ "polarised": true, "style": "plain" }""")).StepText, StringComparison.Ordinal);
        Assert.Contains("'black sleeve'", Body(Can(5, """{ "style": "electrolytic" }""")).StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_can_has_a_vent_only_when_asked()
    {
        Assert.Equal(Faces(Can(5)), Faces(Can(5, """{ "polarised": true, "vent": "none" }""")));
        Assert.True(Faces(Can(5, """{ "polarised": true, "vent": "cross" }""")) > Faces(Can(5)));
        // Not even on a large can (request 20261216-2340).
        Assert.Equal(Faces(Can(8)), Faces(Can(8, """{ "polarised": true, "vent": "none" }""")));
        Assert.True(Faces(Can(8, """{ "polarised": true, "vent": "y" }""")) > Faces(Can(8, """{ "polarised": true, "vent": "none" }""")));
        Assert.True(Faces(Can(8, """{ "polarised": true, "vent": "k" }""")) > Faces(Can(8, """{ "polarised": true, "vent": "none" }""")));
    }

    [Fact]
    public void The_sleeve_and_stripe_take_the_colours_given()
    {
        string step = Body(Can(5, body: new BodyOptions { Colour = "#203080", StripeColour = "#FFFFFF" })).StepText;
        Assert.Contains("COLOUR_RGB('body',0.12549019607843137,0.18823529411764706,0.5019607843137255)", step, StringComparison.Ordinal);
        Assert.Matches(@"COLOUR_RGB\('polarity stripe',1\.?0*,1\.?0*,1\.?0*\)", step);
        Assert.DoesNotContain("'black sleeve'", step, StringComparison.Ordinal);

        var issues = new IssueList();
        BodyGenerator.Generate(Can(5, body: new BodyOptions { StripeColour = "white" }), "X", issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.stripeColour");
    }

    [Fact]
    public void The_seal_recess_is_passed_to_the_body()
    {
        PackageDefinition p = Can(5);
        p.Dims["Hs"] = 0.5;
        Assert.DoesNotContain(Body(p).Notes, n => n.StartsWith("assumed seal recess", StringComparison.Ordinal));
        Assert.Contains(Body(Can(5)).Notes, n => n.StartsWith("assumed seal recess", StringComparison.Ordinal));
    }

    private static PackageDefinition Formed(double? standoff = 2.5, string parameters = """{ "polarised": true }""")
    {
        PackageDefinition p = Can(5, parameters);
        p.Dims["e"] = Dimension.Tolerance(5.0, 0.5);
        p.Dims["e1"] = Dimension.Tolerance(2.0, 0.5);
        if (standoff is double s)
        {
            p.Dims["A1"] = s;
        }

        return p;
    }

    [Fact]
    public void Formed_leads_leave_the_can_at_e1_and_reach_the_holes_at_e()
    {
        BodyResult formed = Body(Formed());
        Assert.Equal(-2.5, formed.Terminals.Single(t => t.Name == "1").X, 6);
        Assert.Equal(2.5, formed.Terminals.Single(t => t.Name == "2").X, 6);
        Assert.Equal(12.0, formed.Height, 3);
        Assert.NotEqual(Body(Can(5)).StepText.Split("ADVANCED_FACE").Length, formed.StepText.Split("ADVANCED_FACE").Length);

        var issues = new IssueList();
        PackageGeometry g = PackageFamilies.Find("radial")!.Describe(Formed(), issues)!;
        Assert.Equal([-2.5, 2.5], g.Points.Select(p => p.Centre.X));
        Assert.Equal(2.5, g.Standoff, 6);
    }

    [Fact]
    public void Formed_leads_need_the_can_s_height_above_the_board()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("radial")!.Describe(Formed(standoff: null), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.A1");
    }

    [Fact]
    public void A_plain_model_says_it_draws_formed_leads_straight()
    {
        var issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("radial")!.Describe(Formed(parameters: """{ "polarised": true, "style": "plain" }"""), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Info && i.Path == "package.dims.e1");
    }

    [Fact]
    public void An_assumed_angle_is_reported_in_degrees()
    {
        Assert.Contains(Body(Can(5)).Notes, n => n.StartsWith("assumed stripe angle = 70\u00B0", StringComparison.Ordinal));
    }

    [Fact]
    public void H0_moves_the_kink_down_to_the_board()
    {
        PackageDefinition low = Formed(standoff: 4.0);
        low.Dims["H0"] = 0.5;
        BodyResult body = Body(low);
        Assert.NotEqual(Body(Formed(standoff: 4.0)).StepText, body.StepText);
        Assert.Equal(2.5, body.Terminals.Single(t => t.Name == "2").X, 6);
    }

    [Fact]
    public void H0_needs_formed_leads_and_room_under_the_can()
    {
        PackageDefinition straight = Can(5);
        straight.Dims["A1"] = 2.5;
        straight.Dims["H0"] = 0.5;
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("radial")!.Describe(straight, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.H0");

        // The joggle's two bends drop about 1.0 even at their steepest (two wire diameters): from
        // 2.0 there is only 0.5 under a 2.5 base.
        PackageDefinition high = Formed();
        high.Dims["H0"] = 2.0;
        var bodyIssues = new IssueList();
        Assert.Null(BodyGenerator.Generate(high, "X", bodyIssues));
        Assert.Contains(bodyIssues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("joggle", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""{ "polarised": true }""", true)]
    [InlineData("""{ "polarised": false, "style": "electrolytic" }""", false)]
    [InlineData("""{ "polarised": true, "stripe": "none" }""", false)]
    [InlineData("""{ "polarised": false, "style": "electrolytic", "stripe": "negative" }""", true)]
    public void A_bipolar_can_has_no_stripe_unless_asked(string parameters, bool striped)
    {
        Assert.Equal(striped, Body(Can(5, parameters)).StepText.Contains("'stripe'", StringComparison.Ordinal));
    }

    [Fact]
    public void A_can_marked_both_sides_has_two_stripes()
    {
        string step = Body(Can(5, """{ "polarised": false, "style": "electrolytic", "stripe": "both" }""")).StepText;
        Assert.Contains("'stripe 2'", step, StringComparison.Ordinal);
        Assert.DoesNotContain("'stripe 2'", Body(Can(5)).StepText, StringComparison.Ordinal);
    }

    [Fact]
    public void A_low_formed_can_takes_a_steeper_joggle()
    {
        // Panasonic ECE-A Figure A: 2.0 formed to 5.0 within a 1.5 mm standoff, too low for 45°.
        BodyResult body = Body(Formed(standoff: 1.5));
        string note = Assert.Single(body.Notes, n => n.StartsWith("assumed joggle angle = ", StringComparison.Ordinal));
        Assert.DoesNotContain("= 45°", note, StringComparison.Ordinal);
        Assert.Equal(2.5, body.Terminals.Single(t => t.Name == "2").X, 6);
    }

    [Fact]
    public void A_given_joggle_angle_is_drawn()
    {
        BodyResult given = Body(Formed(standoff: 4.0, parameters: """{ "polarised": true, "joggleAngle": 30 }"""));
        Assert.DoesNotContain(given.Notes, n => n.StartsWith("assumed joggle angle", StringComparison.Ordinal));
        Assert.NotEqual(Body(Formed(standoff: 4.0)).StepText, given.StepText);
    }

    [Theory]
    [InlineData(false, 30)]
    [InlineData(true, 90)]
    [InlineData(true, 0)]
    public void A_joggle_angle_needs_formed_leads_and_a_lean_up_to_85(bool formed, double angle)
    {
        string parameters = $$"""{ "polarised": true, "joggleAngle": {{angle}} }""";
        PackageDefinition p = formed ? Formed(parameters: parameters) : Can(5, parameters);
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("radial")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.joggleAngle");
    }

    /// <summary>
    /// A laminated-case can (Rubycon CZH, CZJ, PZJ; request 20261216-2300) is marked on its top, not
    /// down its sleeve: stripe top prints a segment of the top on pin 2's side.
    /// </summary>
    [Fact]
    public void A_can_marked_on_its_top_has_no_stripe()
    {
        string top = Body(Can(8, """{ "polarised": true, "stripe": "top" }""")).StepText;
        string striped = Body(Can(8)).StepText;
        Assert.Contains("'can marking'", top, StringComparison.Ordinal);
        Assert.DoesNotContain("'polarity stripe'", top, StringComparison.Ordinal);
        Assert.DoesNotContain("'can marking'", striped, StringComparison.Ordinal);
        Assert.NotEqual(top, Body(Can(8, """{ "polarised": true, "stripe": "top", "topMarkInset": 2.0 }""")).StepText);
    }

    [Theory]
    [InlineData("""{ "polarised": true, "topMarkInset": 1.0 }""")]
    [InlineData("""{ "polarised": true, "stripe": "top", "topMarkInset": 4.0 }""")]
    [InlineData("""{ "polarised": true, "stripe": "top", "topMarkInset": -0.5 }""")]
    public void A_bad_top_mark_inset_is_refused(string parameters)
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("radial")!.Describe(Can(8, parameters), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.params.topMarkInset");
    }
}
