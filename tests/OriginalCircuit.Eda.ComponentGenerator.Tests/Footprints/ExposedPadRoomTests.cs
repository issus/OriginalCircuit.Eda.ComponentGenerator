using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>
/// An exposed pad's IPC land is reduced to keep the profile's spacing from the lead lands; when
/// that leaves no land, the footprint is refused rather than written with a negative-size pad.
/// </summary>
public class ExposedPadRoomTests
{
    private static TerminalDefinition T(TerminalSide side, double offset, Dimension? length = null) => new()
    {
        Side = side, Offset = offset, Width = Dimension.Range(0.15, 0.28), Length = length ?? Dimension.Range(0.15, 0.30),
    };

    /// <summary>TI X2SON-4 DQN0004A, 1 × 1 mm, with a centre pad of side <paramref name="pad"/> (TI's is 0.48, turned 45°), or the same terminals on a larger body.</summary>
    private static PackageDefinition X2son4(double pad, double body = 1, Dimension? length = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("dfn", new()
        {
            ["D"] = Dimension.Tolerance(body, 0.05), ["E"] = Dimension.Tolerance(body, 0.05), ["A"] = Dimension.Range(0.35, 0.4),
            ["D2"] = Dimension.Tolerance(pad, 0.05), ["E2"] = Dimension.Tolerance(pad, 0.05),
        });
        p.Terminals = [T(TerminalSide.Left, 0.325, length), T(TerminalSide.Left, -0.325, length), T(TerminalSide.Right, -0.325, length), T(TerminalSide.Right, 0.325, length)];
        return p;
    }

    private static (IReadOnlyList<FootprintResult> Results, IssueList Issues) Generate(PackageDefinition p)
    {
        var issues = new IssueList();
        PackageGeometry g = PackageFamilyTests.Describe(p, issues);
        return (FootprintGenerator.Generate(g, "X", null, Rotation.None, new StyleProfile(), issues), issues);
    }

    [Fact]
    public void An_exposed_pad_the_lead_lands_leave_no_room_for_is_an_error()
    {
        // Terminals 0.30-0.40 long end 0.15 from the centre: even with the lands cut back to them
        // (request 20261217-0400) the pad has no room.
        (_, IssueList issues) = Generate(X2son4(0.48, length: Dimension.Range(0.30, 0.40)));
        Issue[] errors = [.. issues.All.Where(i => i.Severity == IssueSeverity.Error)];
        Assert.Equal(3, errors.Length);
        Assert.All(errors, e => Assert.Contains("pad 5's land would be -0.1 x 0.48 mm", e.Message, StringComparison.Ordinal));
        Assert.DoesNotContain(issues.All, i => i.Message.Contains("reduced from", StringComparison.Ordinal));
    }

    [Fact]
    public void An_exposed_pad_cut_to_under_half_is_a_warning()
    {
        // A 1.9 pad on a 2 mm body under terminals 0.30-0.40 long: even with the lands cut back to
        // them, they leave less than 0.95 of it across the rows.
        (IReadOnlyList<FootprintResult> results, IssueList issues) = Generate(X2son4(1.9, 2, Dimension.Range(0.30, 0.40)));
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Message.Contains("exposed pad 5's land is less than half the pad", StringComparison.Ordinal));
        Assert.All(results.SelectMany(r => r.Footprint.Pads), p => Assert.True(p.Width > 0 && p.Height > 0));
    }
}
