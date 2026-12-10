using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A polarised radial part is drawn as an aluminium electrolytic can (the STEP library's
/// RadialCapacitor): sleeve, stripe over the negative lead, groove, rubber seal and, from φ6.3, a
/// cross vent. A plain style keeps the cylinder.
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
    public void The_vent_comes_from_6_3_mm_unless_told_otherwise()
    {
        Assert.Equal(Faces(Can(5)), Faces(Can(5, """{ "polarised": true, "vent": "none" }""")));
        Assert.True(Faces(Can(5, """{ "polarised": true, "vent": "cross" }""")) > Faces(Can(5)));
        Assert.True(Faces(Can(8)) > Faces(Can(8, """{ "polarised": true, "vent": "none" }""")));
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
}
