using System.Text.Json;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A qfn of kind LCC is a ceramic leadless chip carrier (request 20261219-2130 item 1: ADI
/// HMC520ALC4): a black ceramic body with gold terminals unless body.colour says otherwise.
/// </summary>
public class LccKindTests
{
    private static string Step(string? kind, string? colour = null)
    {
        PackageDefinition p = FamilyGenerationTests.Samples["qfn"]();
        if (kind is not null)
        {
            p.Params ??= [];
            p.Params["kind"] = JsonSerializer.SerializeToElement(kind);
        }

        p.Body = colour is null ? null : new BodyOptions { Colour = colour };
        var issues = new IssueList();
        string? step = BodyGenerator.Generate(p, "X", issues)?.StepText;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return step!;
    }

    [Fact]
    public void An_lcc_is_black_ceramic_with_gold_terminals()
    {
        string lcc = Step("LCC");
        Assert.Contains("'black ceramic'", lcc, StringComparison.Ordinal);
        Assert.Contains("'gold flash'", lcc, StringComparison.Ordinal);
        string qfn = Step("QFN");
        Assert.DoesNotContain("'black ceramic'", qfn, StringComparison.Ordinal);
    }

    [Fact]
    public void The_body_colour_still_wins()
    {
        Assert.DoesNotContain("'black ceramic'", Step("LCC", "#F0F0F0"), StringComparison.Ordinal);
    }
}
