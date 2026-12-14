using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// Two terminals of unequal length (request 20261214-1910): a MicroSMP's long cathode pad against its
/// short anode lead, as flat-lead or placed dfn terminals. Each land's heel comes from its own
/// terminal, and the pair keeps the minimum spacing across E − T1 − T2.
/// </summary>
public class UnequalTerminalTests
{
    /// <summary>
    /// A MicroSMP-like (DO-219AD) part: E 2.30–2.70 over the leads on a 2.1 moulding, the cathode's
    /// exposed underside 1.10–1.50 long, the anode's 0.50–0.70; E − T1 − T2 = 0.6 nominal.
    /// </summary>
    private static PackageDefinition MicroSmp(string family = "flat-lead")
    {
        PackageDefinition p = family == "flat-lead"
            ? PackageFamilyTests.Package("flat-lead", new()
            {
                ["D"] = new Dimension(1.25, 1.35, 1.45), ["E1"] = new Dimension(2.0, 2.1, 2.2), ["E"] = new Dimension(2.30, 2.50, 2.70),
                ["A"] = new Dimension(0.60, 0.65, 0.70),
            })
            : PackageFamilyTests.Package("dfn", new()
            {
                ["D"] = new Dimension(1.25, 1.35, 1.45), ["E"] = new Dimension(2.30, 2.50, 2.70), ["A"] = new Dimension(0.60, 0.65, 0.70),
            });
        p.Terminals =
        [
            new TerminalDefinition { Side = TerminalSide.Left, Offset = 0, Number = "1", Width = new Dimension(0.90, 1.00, 1.10), Length = new Dimension(1.10, 1.30, 1.50) },
            new TerminalDefinition { Side = TerminalSide.Right, Offset = 0, Number = "2", Width = new Dimension(0.50, 0.60, 0.70), Length = new Dimension(0.50, 0.60, 0.70) },
        ];
        return p;
    }

    [Fact]
    public void A_flat_lead_terminal_may_run_past_the_middle_short_of_the_lead_facing_it()
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("flat-lead")!.Describe(MicroSmp(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(g);
        BodyResult? body = BodyGenerator.Generate(MicroSmp(), "MicroSMP", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(2, body!.Terminals.Select(t => t.Name).Distinct().Count());

        PackageDefinition meeting = MicroSmp();
        meeting.Terminals![1].Length = new Dimension(1.0, 1.1, 1.25);
        var refused = new IssueList();
        Assert.Null(PackageFamilies.Find("flat-lead")!.Describe(meeting, refused));
        Assert.Contains(refused.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("meets lead", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("flat-lead", FootprintVariant.IpcLeast)]
    [InlineData("flat-lead", FootprintVariant.IpcNominal)]
    [InlineData("flat-lead", FootprintVariant.IpcMost)]
    [InlineData("dfn", FootprintVariant.IpcNominal)]
    [InlineData("dfn", FootprintVariant.IpcMost)]
    public void The_pair_keeps_the_minimum_spacing_within_the_terminals_gap(string family, FootprintVariant variant)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(MicroSmp(family));
        IpcLandPattern lands = IpcCalculator.Calculate(g, variant, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        RowLand cathode = lands.Rows.Single(r => r.Row.Leads[0].Designator == "1"), anode = lands.Rows.Single(r => r.Row.Leads[0].Designator == "2");
        double gap = cathode.Inner + anode.Inner;
        Assert.True(gap >= 0.2 - 1e-9, $"lands {gap} apart");

        // Each land still reaches its own terminal's inner end (cathode 1.25 − 1.3 = −0.05 from the
        // centre, past it; anode 1.25 − 0.6 = 0.65) and lies within the terminals' 0.6 gap.
        Assert.True(cathode.Inner <= -0.05 + 1e-9, $"cathode land inner edge {cathode.Inner}");
        Assert.True(anode.Inner <= 0.65 + 1e-9, $"anode land inner edge {anode.Inner}");
        Assert.DoesNotContain(issues.All, i => i.Message.Contains("-0.1", StringComparison.Ordinal));
    }

    [Fact]
    public void Lands_closing_well_inside_the_terminals_gap_are_reported_with_E_less_both_terminals()
    {
        var issues = new IssueList();
        IpcCalculator.Calculate(PackageFamilyTests.Describe(MicroSmp()), FootprintVariant.IpcMost, new FootprintStyle(), IpcDataSet.Ipc7351_2005, issues);
        Assert.All(issues.All.Where(i => i.Severity == IssueSeverity.Warning), i => Assert.Contains("(E − T1 − T2)", i.Message, StringComparison.Ordinal));
    }
}
