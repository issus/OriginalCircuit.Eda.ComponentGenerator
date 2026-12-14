using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// MELF and MiniMELF bodies (request 20261214-1600): the STEP library's Melf template, glass with a
/// black band for a diode, plastic for a resistor.
/// </summary>
public class MelfBodyTests
{
    /// <summary>onsemi 1N914 MiniMELF / SOD-80: L 3.3–3.7, D 1.4–1.6, caps 0.25–0.5.</summary>
    private static PackageDefinition MiniMelf(string parameters = """{ "polarised": true }""", double? band = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("melf", new()
        {
            ["L"] = Dimension.Range(3.3, 3.7), ["D"] = Dimension.Range(1.4, 1.6), ["T"] = Dimension.Range(0.25, 0.5),
        }, parameters);
        if (band is double b)
        {
            p.Dims["B"] = b;
        }

        return p;
    }

    private static (BodyResult? Body, IssueList Issues) Body(PackageDefinition p)
    {
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    [Fact]
    public void A_polarised_MiniMELF_is_glass_with_a_band_and_a_contact_under_each_cap()
    {
        (BodyResult? body, IssueList issues) = Body(MiniMelf());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        // Each cap's seating contact is centred L / 2 − T / 2 out: 1.75 − 0.1875.
        Assert.Equal([-1.5625, 1.5625], body!.Terminals.OrderBy(t => t.X).Select(t => Math.Round(t.X, 4)));
        Assert.Contains("MANIFOLD_SOLID_BREP('band'", body.StepText, StringComparison.Ordinal);
        BodyLens glass = Assert.Single(body.Lenses);
        Assert.Equal(0.6, glass.Opacity);
        Assert.Equal(1.5, body.Height, 6);
    }

    [Fact]
    public void A_resistor_MELF_is_opaque_plastic_without_a_band()
    {
        (BodyResult? body, _) = Body(MiniMelf("{}"));
        Assert.DoesNotContain("'band'", body!.StepText, StringComparison.Ordinal);
        Assert.Empty(body.Lenses);
        Assert.Single(Body(MiniMelf("""{ "material": "glass" }""")).Body!.Lenses);
        Assert.Empty(Body(MiniMelf("""{ "polarised": true, "material": "plastic" }""")).Body!.Lenses);
    }

    [Fact]
    public void Colours_and_the_band_width_change_the_body()
    {
        string plain = Body(MiniMelf()).Body!.StepText;
        PackageDefinition red = MiniMelf();
        red.Body = new BodyOptions { StripeColour = "#C00000" };
        Assert.Contains("0.752941", Body(red).Body!.StepText, StringComparison.Ordinal);
        Assert.NotEqual(plain, Body(MiniMelf(band: 0.8)).Body!.StepText);
    }

    [Fact]
    public void A_band_past_the_cathode_half_is_refused_and_one_on_a_resistor_ignored()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("melf")!.Describe(MiniMelf(band: 1.5), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(".B", StringComparison.Ordinal));

        issues = new IssueList();
        Assert.NotNull(PackageFamilies.Find("melf")!.Describe(MiniMelf("{}", band: 0.5), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path.EndsWith(".B", StringComparison.Ordinal));
    }
}
