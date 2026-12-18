using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>package.body.topRound (request 20261217-1530): a filleted top edge on gull-wing and DIP bodies.</summary>
public class TopRoundTests
{
    private static (BodyResult? Body, IssueList Issues) Build(PackageDefinition p, double? round)
    {
        p.Body = round is null ? null : new BodyOptions { TopRound = round };
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    [Fact]
    public void A_gull_wing_body_takes_its_top_round()
    {
        (BodyResult? plain, IssueList a) = Build(PackageFamilyTests.So14(), null);
        (BodyResult? round, IssueList b) = Build(PackageFamilyTests.So14(), 0.2);
        Assert.False(a.HasErrors || b.HasErrors, string.Join("; ", a.All.Concat(b.All)));
        Assert.NotEqual(plain!.StepText, round!.StepText);
        Assert.DoesNotContain(b.All, i => i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_flat_lead_body_takes_its_top_round()
    {
        // request 20261217-1800: onsemi TO-277-3 wanted the house's rounded moulded edges.
        (BodyResult? plain, _) = Build(FlatLeadFamilyTests.PowerDi5(), null);
        (BodyResult? round, IssueList issues) = Build(FlatLeadFamilyTests.PowerDi5(), 0.15);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain!.StepText, round!.StepText);
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_flat_sod_body_takes_its_top_round()
    {
        static PackageDefinition Sod123Fl() => PackageFamilyTests.Package("sod", new()
        {
            ["E1"] = Dimension.Range(2.6, 2.8), ["D"] = Dimension.Range(1.6, 1.8), ["E"] = Dimension.Range(3.4, 3.8), ["A"] = Dimension.Range(0.9, 1.1),
            ["b"] = Dimension.Range(0.7, 0.9), ["L"] = Dimension.Range(0.4, 0.6),
        }, """{ "form": "flat", "kind": "SOD-123FL" }""");
        (BodyResult? plain, _) = Build(Sod123Fl(), null);
        (BodyResult? round, IssueList issues) = Build(Sod123Fl(), 0.15);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(plain!.StepText, round!.StepText);
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_qfn_body_rounds_its_moulding_and_a_lidded_one_its_lid()
    {
        // STEP 4c7f53a: a qfn/dfn moulding is square-edged unless asked. A plain qfn rounds its
        // moulding; MACOM AQFN-12's lid (2.70 on a 3.00 base) takes the round, its 0.05 ledge not.
        PackageDefinition Qfn() => PackageFamilyTests.Package("qfn", new()
        {
            ["D"] = Dimension.Tolerance(4.0, 0.1), ["E"] = Dimension.Tolerance(4.0, 0.1), ["A"] = Dimension.Range(0.8, 0.9),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.18, 0.3), ["L"] = Dimension.Range(0.3, 0.5),
        }, """{ "nd": 5, "ne": 5 }""");
        foreach (Func<PackageDefinition> make in new Func<PackageDefinition>[] { Qfn, () => MouldingShapeTests.Lidded("") })
        {
            (BodyResult? plain, _) = Build(make(), null);
            (BodyResult? round, IssueList issues) = Build(make(), 0.1);
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
            Assert.NotEqual(plain!.StepText, round!.StepText);
        }
    }

    [Fact]
    public void An_anti_vibration_holder_takes_the_round_and_a_plain_can_warns()
    {
        // request 20261218-0800 (Nichicon UCM -AV, Knowles AFK; STEP 26754f4): the moulded holder's
        // posts round; a plain electrolytic's metal can has no moulded edge for it.
        (BodyResult? plain, _) = Build(AluminiumElectrolyticTests.AntiVibration(), null);
        (BodyResult? round, IssueList issues) = Build(AluminiumElectrolyticTests.AntiVibration(), 0.2);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Path == "package.body.topRound");
        Assert.NotEqual(plain!.StepText, round!.StepText);

        (_, IssueList can) = Build(AluminiumElectrolyticTests.AntiVibration("""{ }"""), 0.2);
        Assert.Contains(can.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_body_without_one_warns()
    {
        // A chip resistor's coat has no moulded top edge to round.
        (_, IssueList issues) = Build(OriginalCircuit.Eda.ComponentGenerator.Tests.Core.ChipFamilyTests.Resistor0603(), 0.1);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.topRound");
    }

    [Fact]
    public void A_round_must_be_positive()
    {
        (_, IssueList issues) = Build(PackageFamilyTests.So14(), 0);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.body.topRound");
    }
}
