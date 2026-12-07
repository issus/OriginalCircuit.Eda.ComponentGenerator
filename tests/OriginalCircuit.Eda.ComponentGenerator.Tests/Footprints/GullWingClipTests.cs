using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Footprints;
using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Generation;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

/// <summary>IPC lands of gull-wing leads stop at the body edge: the lead leaves the body at its side.</summary>
public class GullWingClipTests
{
    private static double BodyEdge(PackageGeometry g, LeadRow row) =>
        (row.Side is PackageSide.Left or PackageSide.Right ? g.BodyLength.Min : g.BodyWidth.Min) / 2;

    public static TheoryData<string> Families() => [.. FamilyGenerationTests.Samples.Keys.Order(StringComparer.Ordinal)];

    [Theory]
    [MemberData(nameof(Families))]
    public void No_gull_wing_land_reaches_under_the_body(string family)
    {
        PackageGeometry g = PackageFamilyTests.Describe(FamilyGenerationTests.Samples[family]());
        foreach (FootprintVariant level in new[] { FootprintVariant.IpcLeast, FootprintVariant.IpcNominal, FootprintVariant.IpcMost })
        {
            IpcLandPattern pattern = IpcCalculator.Calculate(g, level, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
            foreach (RowLand land in pattern.Rows)
            {
                bool clips = land.Row.LeadType == LeadType.GullWing && !land.Row.IsTab;
                if (clips)
                {
                    Assert.True(land.Inner >= BodyEdge(g, land.Row) - 1e-9, $"{family} {level} {land.Row.Side}: land reaches in to {land.Inner}, inside the body edge {BodyEdge(g, land.Row)}");
                }
                else
                {
                    Assert.DoesNotContain("heel clipped", land.Explanation, StringComparison.Ordinal);
                }
            }
        }
    }

    [Fact]
    public void A_quad_flat_pack_clips_each_pair_of_rows_at_its_own_body_width()
    {
        // E1 7 ± 0.1 across the left and right rows, D1 5 ± 0.1 across the top and bottom rows.
        PackageGeometry g = PackageFamilyTests.Describe(PackageFamilyTests.Package("qfp", new()
        {
            ["D"] = Dimension.Tolerance(7.0, 0.2), ["D1"] = Dimension.Tolerance(5.0, 0.1), ["E"] = Dimension.Tolerance(9.0, 0.2), ["E1"] = Dimension.Tolerance(7.0, 0.1),
            ["A"] = new Dimension(null, null, 1.6), ["e"] = 0.8, ["b"] = Dimension.Range(0.3, 0.45), ["L"] = Dimension.Range(0.45, 0.75),
        }, """{ "nd": 8, "ne": 4 }"""));
        IpcLandPattern pattern = IpcCalculator.Calculate(g, FootprintVariant.IpcNominal, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        foreach (RowLand land in pattern.Rows)
        {
            Assert.Contains("heel clipped", land.Explanation, StringComparison.Ordinal);
            Assert.Equal(land.Row.Side is PackageSide.Left or PackageSide.Right ? 3.45 : 2.45, land.Inner, 9);
        }
    }
}
