using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Bodies the STEP templates gained for request 20261222-0230: a lidded qfn on a chamfered base
/// (item 8, ADI CP-24-2; STEP a42ca8e) and a DIP's narrower end-lead shoulders (item 10, TI
/// NFG0016E; STEP d56a144).
/// </summary>
public class StepFollowUpTests
{
    private static BodyResult Body(PackageDefinition p)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(p, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return body!;
    }

    [Fact]
    public void A_lid_on_a_chamfered_base_is_chamfered_with_it()
    {
        PackageDefinition p = MouldingShapeTests.Lidded("");
        p.Body = new BodyOptions { CornerChamfer = 0.3 };
        BodyResult body = Body(p);
        Assert.Contains(body.Notes, n => n.Contains("lid chamfer", StringComparison.Ordinal));
    }

    [Fact]
    public void A_dips_end_leads_take_their_own_shoulder()
    {
        PackageDefinition narrow = DipFamilyTests.Pdip8();
        narrow.Dims["b3"] = 0.99;
        Assert.NotEqual(Body(DipFamilyTests.Pdip8()).StepText, Body(narrow).StepText);
    }
}
