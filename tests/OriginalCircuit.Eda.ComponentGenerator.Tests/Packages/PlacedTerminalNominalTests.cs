using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Placed dfn terminals judged at their nominal sizes (request 20261217-0400 item 11, #2055 Sunlord
/// SLFL): an end cap the full width of its edge, and a bottom strip 0.70 ± 0.10 long on a 0.80 body.
/// </summary>
public class PlacedTerminalNominalTests
{
    private static PackageDefinition Slfl()
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(0.8, 0.05), ["E"] = Dimension.Tolerance(1.6, 0.05), ["A"] = Dimension.Tolerance(0.5, 0.05),
        });
        p.Terminals =
        [
            new TerminalDefinition { Number = "1", Side = TerminalSide.Left, Offset = 0, Width = Dimension.Tolerance(0.8, 0.05), Length = Dimension.Tolerance(0.3, 0.1) },
            new TerminalDefinition { Number = "2", Side = TerminalSide.Bottom, Offset = 0.35, Width = Dimension.Tolerance(0.3, 0.05), Length = Dimension.Tolerance(0.7, 0.1) },
        ];
        return p;
    }

    [Fact]
    public void A_full_width_cap_and_a_near_full_strip_are_terminals()
    {
        var issues = new IssueList();
        OriginalCircuit.Eda.ComponentGenerator.Packages.PackageGeometry? g = OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("dfn")!.Describe(Slfl(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(g);

        IReadOnlyList<FootprintResult> results = FootprintGenerator.Generate(g, "SLFL", null, Rotation.None, new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, results.Count);
        Assert.All(results, r => Assert.Equal(["1", "2"], r.Footprint.Pads.Select(p => p.Designator).Order(StringComparer.Ordinal)));
        double[] lengths = [.. results.Select(r => r.Footprint.Pads.Single(p => p.Designator == "2").Height)];
        Assert.Equal(3, lengths.Distinct().Count());

        Assert.NotNull(BodyGenerator.Generate(Slfl(), "SLFL", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
    }

    [Fact]
    public void A_terminal_past_its_edge_at_nominal_is_refused()
    {
        PackageDefinition p = Slfl();
        p.Terminals![0].Width = Dimension.Tolerance(0.85, 0.05);
        p.Terminals[1].Length = Dimension.Tolerance(0.8, 0.05);
        var issues = new IssueList();
        Assert.Null(OriginalCircuit.Eda.ComponentGenerator.Packages.PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.terminals[0]" && i.Severity == IssueSeverity.Error);
        Assert.Contains(issues.All, i => i.Path == "package.terminals[1].length" && i.Severity == IssueSeverity.Error);
    }
}
