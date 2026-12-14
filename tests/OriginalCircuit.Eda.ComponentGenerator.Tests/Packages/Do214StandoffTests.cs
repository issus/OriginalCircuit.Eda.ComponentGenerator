using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A do-214 drawing's standoff smaller than the lead its J-bends fold under (request 20261214-2100):
/// the body sits on the lead, whether the lead thickness c is given or assumed (0.2).
/// </summary>
public class Do214StandoffTests
{
    /// <summary>MCC SL310A-TP (SMA / DO-214AC): standoff C 0.051–0.203, no usable lead thickness.</summary>
    private static PackageDefinition Sl310a(Dimension? c = null)
    {
        PackageDefinition p = PackageFamilyTests.Package("do-214", new()
        {
            ["E1"] = Dimension.Range(4.06, 4.57), ["D"] = Dimension.Range(2.29, 2.92), ["E"] = Dimension.Range(4.80, 5.59), ["A"] = Dimension.Range(1.91, 2.41),
            ["A1"] = Dimension.Range(0.051, 0.203), ["b"] = Dimension.Range(1.27, 1.63), ["L"] = Dimension.Range(0.76, 1.52),
        }, """{ "kind": "SMA" }""");
        if (c is { } thickness)
        {
            p.Dims["c"] = thickness;
        }

        return p;
    }

    [Fact]
    public void A_standoff_under_the_assumed_lead_seats_the_body_on_the_lead()
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(Sl310a(), "SMA", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(body);

        // As when a thicker lead is given: the same seating, on the given lead instead.
        var given = new IssueList();
        Assert.NotNull(BodyGenerator.Generate(Sl310a(Dimension.Range(0.15, 0.31)), "SMA", given));
        Assert.False(given.HasErrors, string.Join("; ", given.All));
    }
}
