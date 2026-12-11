using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A terminal corner chamfered with different legs along X and Y (request 20261211-2215): Toshiba
/// DFN4D (TCR3DM11A), each terminal's inner corner cut about 0.14 along X by 0.08 along Y.
/// </summary>
public class UnequalChamferTests
{
    private static PackageDefinition Dfn4d(double sizeX = 0.14, double? sizeY = 0.08, CornerShape shape = CornerShape.Chamfer)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(1.0, 0.05), ["E"] = Dimension.Tolerance(1.0, 0.05), ["A"] = Dimension.Range(0.34, 0.40), ["A1"] = 0, ["A3"] = 0.10,
        });
        TerminalDefinition T(TerminalSide side, double offset, string number, PadCorner corner) => new()
        {
            Side = side, Offset = offset, Number = number, Width = Dimension.Tolerance(0.25, 0.05), Length = Dimension.Tolerance(0.15, 0.04),
            Corners = [new CornerDefinition { Corner = corner, Shape = shape, Size = sizeX, SizeY = sizeY }],
        };
        p.Terminals =
        [
            T(TerminalSide.Left, 0.325, "1", PadCorner.BottomRight), T(TerminalSide.Left, -0.325, "2", PadCorner.TopRight),
            T(TerminalSide.Right, -0.325, "3", PadCorner.TopLeft), T(TerminalSide.Right, 0.325, "4", PadCorner.BottomLeft),
        ];
        return p;
    }

    [Fact]
    public void The_body_takes_a_chamfer_with_unequal_legs()
    {
        var issues = new IssueList();
        BodyResult body = Assert.IsType<BodyResult>(BodyGenerator.Generate(Dfn4d(), "X", issues));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(["1", "2", "3", "4"], body.Terminals.Select(t => t.Name).Distinct().Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData(0.14, 0.3, CornerShape.Chamfer)]
    [InlineData(0.14, 0.0, CornerShape.Chamfer)]
    [InlineData(0.05, 0.08, CornerShape.Round)]
    public void A_wrong_Y_leg_is_refused(double sizeX, double sizeY, CornerShape shape)
    {
        var issues = new IssueList();
        PackageFamilies.Find("dfn")!.Describe(Dfn4d(sizeX, sizeY, shape), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path.EndsWith(".sizeY", StringComparison.Ordinal));
    }
}
