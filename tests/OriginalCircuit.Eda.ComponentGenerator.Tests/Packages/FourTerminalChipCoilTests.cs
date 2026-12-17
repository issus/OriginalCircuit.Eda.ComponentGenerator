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
/// Four-terminal wire-wound chips (request 20261217-0400): TDK ATB2012 baluns, common-mode chokes.
/// </summary>
public class FourTerminalChipCoilTests
{
    /// <summary>
    /// TDK ATB2012 (rf_balun_atb2012_en p.3): 2.0 ± 0.2 × 1.2 ± 0.2 × 1.2 ± 0.1, terminals 0.35 wide
    /// with 0.5 between them, 0.4 long, 0.4 up the end, a 0.37 ferrite plate on top.
    /// </summary>
    private static PackageDefinition Atb2012(Action<PackageDefinition>? edit = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("chip-coil-4", new()
        {
            ["L"] = Dimension.Tolerance(2.0, 0.2), ["W"] = Dimension.Tolerance(1.2, 0.2), ["H"] = Dimension.Tolerance(1.2, 0.1),
            ["T"] = Dimension.Tolerance(0.4, 0.1), ["b"] = Dimension.Tolerance(0.35, 0.05), ["g"] = 0.5, ["T1"] = 0.4, ["P"] = 0.37,
        });
        edit?.Invoke(p);
        return p;
    }

    [Fact]
    public void Its_four_terminals_are_numbered_counter_clockwise_from_the_top_left()
    {
        PackageGeometry g = PackageFamilyTests.Describe(Atb2012());
        Assert.Equal(["1", "2"], g.Rows.Single(r => r.Side == PackageSide.Left).Leads.Select(l => l.Designator));
        Assert.Equal(0.425, g.Rows.Single(r => r.Side == PackageSide.Left).Leads.Single(l => l.Designator == "1").Offset, 9);
        Assert.Equal(-0.425, g.Rows.Single(r => r.Side == PackageSide.Right).Leads.Single(l => l.Designator == "3").Offset, 9);
        Assert.Equal("INDWW4 0805_2012 - 1.3MM", PackageFamilies.Find("chip-coil-4")!.DefaultPackageName(Atb2012()));

        var issues = new IssueList();
        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        foreach (Footprint f in results.Select(r => r.Footprint))
        {
            Pad Pin(string n) => f.Pads.Single(p => p.Designator == n);
            Assert.True(Pin("1").Centre.X < 0 && Pin("1").Centre.Y > 0, f.Name);
            Assert.True(Pin("2").Centre.X < 0 && Pin("2").Centre.Y < 0, f.Name);
            Assert.True(Pin("3").Centre.X > 0 && Pin("3").Centre.Y < 0, f.Name);
            Assert.True(Pin("4").Centre.X > 0 && Pin("4").Centre.Y > 0, f.Name);
            Assert.True(Pin("1").Bounds.Min.Y - Pin("2").Bounds.Max.Y >= new FootprintStyle().MinPadSpacing - 1e-6, $"{f.Name}: pads 1 and 2 too close");
        }
    }

    [Fact]
    public void Its_body_is_the_four_terminal_chip_coil_and_matches_the_pads()
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(Atb2012(), "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4"], body!.Terminals.Select(t => t.Name).Order(StringComparer.Ordinal));
        BodyTerminal one = body.Terminals.Single(t => t.Name == "1");
        Assert.True(one.X < 0 && one.Y > 0);
        Assert.Contains("ferrite", body.StepText, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("g", 0.6, "package.dims.g")]
    [InlineData("T", 1.1, "package.dims.T")]
    public void Terminals_that_do_not_fit_are_refused(string dim, double value, string path)
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("chip-coil-4")!.Describe(Atb2012(p => p.Dims[dim] = value), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Pitch_and_gap_are_not_both_given()
    {
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("chip-coil-4")!.Describe(Atb2012(p => p.Dims["e"] = 0.85), issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.g");
    }
}
