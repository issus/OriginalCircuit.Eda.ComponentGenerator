using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A flat-lead terminal's own stand-out (request 20261217-1800: onsemi TO-277-3 CASE 340BQ, the
/// cathode tab standing out 0.25 and the anodes 0.35). On PowerDI5 (E 6.51, E1 5.37) the centred
/// stand-out is 0.57: a tab at 0.50 has its tip 0.07 nearer the moulding, anodes at 0.64 0.07 further.
/// </summary>
public class FlatLeadStandOutTests
{
    private static PackageDefinition Unequal(double tab = 0.50, double anodes = 0.64)
    {
        PackageDefinition p = FlatLeadFamilyTests.PowerDi5();
        p.Terminals![0].StandOut = tab;
        p.Terminals[1].StandOut = anodes;
        p.Terminals[2].StandOut = anodes;
        return p;
    }

    private static (OriginalCircuit.Eda.ComponentGenerator.Packages.PackageGeometry? G, IssueList Issues) Describe(PackageDefinition p)
    {
        var issues = new IssueList();
        return (OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find(p.Family)!.Describe(p, issues), issues);
    }

    private static Footprint Nominal(PackageDefinition p)
    {
        (var g, IssueList issues) = Describe(p);
        Footprint f = FootprintGenerator.Generate(g!, "X", null, Rotation.None, new StyleProfile(), issues)
            .Single(r => r.Footprint.Variant == FootprintVariant.IpcNominal).Footprint;
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return f;
    }

    [Fact]
    public void Each_end_has_its_own_tip()
    {
        (var g, IssueList issues) = Describe(Unequal());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3.185, g!.Rows.Single(r => r.Side == OriginalCircuit.Eda.ComponentGenerator.Packages.PackageSide.Right).TipDistance.Nominal, 6);
        Assert.Equal(3.325, g.Rows.Single(r => r.Side == OriginalCircuit.Eda.ComponentGenerator.Packages.PackageSide.Left).TipDistance.Nominal, 6);
    }

    [Fact]
    public void The_lands_follow_the_tips()
    {
        Footprint plain = Nominal(FlatLeadFamilyTests.PowerDi5()), moved = Nominal(Unequal());
        double Shift(string n) => moved.Pads.Single(p => p.Designator == n).Centre.X - plain.Pads.Single(p => p.Designator == n).Centre.X;
        // Both ends move 0.07 toward -X, to within the profile's 0.05 land grid.
        Assert.All(new[] { "1", "2", "3" }, n => Assert.InRange(Shift(n), -0.12, -0.02));
    }

    [Fact]
    public void The_centred_stand_out_changes_nothing()
    {
        Footprint plain = Nominal(FlatLeadFamilyTests.PowerDi5()), same = Nominal(Unequal(0.57, 0.57));
        Assert.Equal(plain.Pads.Select(p => (p.Designator, p.Centre, p.Width, p.Height)), same.Pads.Select(p => (p.Designator, p.Centre, p.Width, p.Height)));
    }

    [Fact]
    public void The_body_s_leads_stand_out_as_given()
    {
        // STEP bcf5db6: each lead's tip at E1/2 + its standOut (the tab at 2.685 + 0.50, the
        // anodes at 2.685 + 0.64), with no warning; the centred stand-out builds the old body.
        static (string Step, IssueList Issues) Build(PackageDefinition p)
        {
            var issues = new IssueList();
            BodyResult body = BodyGenerator.Generate(p, "X", issues)!;
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            return (body.StepText, issues);
        }

        (string plain, _) = Build(FlatLeadFamilyTests.PowerDi5());
        (string moved, IssueList issues) = Build(Unequal());
        Assert.DoesNotContain(issues.All, i => i.Path.Contains("standOut", StringComparison.Ordinal));
        Assert.NotEqual(plain, moved);
        Assert.Contains("3.185", moved, StringComparison.Ordinal);
        Assert.Contains("-3.325", moved, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(0.0, 0.64, "package.terminals[0].standOut")]
    [InlineData(0.50, 0.90, "package.terminals[1].length")]
    public void Refuses_a_bad_stand_out(double tab, double anodes, string path)
    {
        (_, IssueList issues) = Describe(Unequal(tab, anodes));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Only_flat_lead_terminals_take_it()
    {
        PackageDefinition p = PackageFamilyTests.So14();
        p.Terminals = [new TerminalDefinition { Side = TerminalSide.Left, Offset = 0, Width = Dimension.Exact(0.4), Length = Dimension.Exact(0.6), StandOut = 0.3 }];
        (_, IssueList issues) = Describe(p);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Message.Contains("standOut", StringComparison.Ordinal));
    }
}
