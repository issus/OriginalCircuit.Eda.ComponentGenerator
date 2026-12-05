using OriginalCircuit.Eda.ComponentGenerator.Footprints.Ipc;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Tests.Core;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Footprints;

public class IpcCalculatorTests
{
    private static PackageGeometry Resistor0603() =>
        PackageFamilies.Find("chip-resistor")!.Describe(ChipFamilyTests.Resistor0603(), new IssueList())!;

    // 0603 resistor, L 1.6±0.1, W 0.8±0.1, T 0.25±0.2, F 0.1, P 0.05, IPC-7351 (2005) Table 3-5:
    //   √(CL²+F²+P²) = √(0.04+0.01+0.0025) = 0.2291;  Smin = 1.5 − 0.9 = 0.6;
    //   Stol(RMS) = √(0.2² + 2·0.4²) = 0.6;  Smax = 1.2;  √(0.36+0.0125) = 0.6103.
    //   Z = 1.5 + 2·JT + 0.2291 rounded up to 0.2;  G = 1.2 + 0.1 − 0.6103 = 0.6897 rounded down to 0.2 → 0.6;
    //   X = 0.7 + 2·JS + 0.2291 rounded up to 0.1.
    [Theory]
    [InlineData(FootprintVariant.IpcLeast, 2.2, 0.6, 0.9, 0.10)]   // JT 0.15 → Z 2.029; JS −0.05 → X 0.829
    [InlineData(FootprintVariant.IpcNominal, 2.6, 0.6, 1.0, 0.25)] // JT 0.35 → Z 2.429; JS 0    → X 0.929
    [InlineData(FootprintVariant.IpcMost, 3.0, 0.6, 1.1, 0.50)]    // JT 0.55 → Z 2.829; JS 0.05 → X 1.029
    public void Chip_0603_matches_hand_calculation(FootprintVariant variant, double z, double g, double x, double courtyard)
    {
        IpcLandPattern p = IpcCalculator.Calculate(Resistor0603(), variant, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        Assert.Equal(2, p.Rows.Count);
        foreach (RowLand row in p.Rows)
        {
            Assert.Equal(z / 2, row.Outer, 9);
            Assert.Equal(g / 2, row.Inner, 9);
            Assert.Equal(x, Assert.Single(row.Widths).Value, 9);
        }

        Assert.Equal(courtyard, p.CourtyardExcess, 9);
    }

    [Fact]
    public void Data_set_covers_every_lead_type()
    {
        foreach (LeadType type in Enum.GetValues<LeadType>())
        {
            IpcLeadTypeData d = IpcDataSet.Ipc7351_2005.For(type, 1.27);
            Assert.Equal(3, d.Outer.Length);
            Assert.Equal(3, d.Inner.Length);
            Assert.Equal(3, d.Side.Length);
            Assert.Equal(3, d.Courtyard.Length);
            Assert.True(d.Round.Outer > 0 && d.Round.Inner > 0 && d.Round.Side > 0);
        }

        Assert.Equal("3-3", IpcDataSet.Ipc7351_2005.For(LeadType.GullWing, 0.65 - 0.025).Table);
        Assert.Equal("3-2", IpcDataSet.Ipc7351_2005.For(LeadType.GullWing, 0.65).Table);
    }

    [Fact]
    public void Pad_width_is_limited_by_pitch()
    {
        // A row of wide leads at a tight pitch: the land must leave the minimum gap.
        var row = new LeadRow(PackageSide.Left, LeadType.GullWing, Definitions.Dimension.Range(2.9, 3.1), Definitions.Dimension.Range(0.4, 0.8),
            Definitions.Dimension.Range(0.35, 0.45), [new Lead("1", 0.25), new Lead("2", -0.25)]);
        var pkg = new PackageGeometry("test", 4, 1.5, 1, [row, row with { Side = PackageSide.Right, Leads = [new Lead("3", -0.25), new Lead("4", 0.25)] }]);
        IpcLandPattern p = IpcCalculator.Calculate(pkg, FootprintVariant.IpcMost, new FootprintStyle(), IpcDataSet.Ipc7351_2005, new IssueList());
        Assert.All(p.Rows.SelectMany(r => r.Widths.Values), w => Assert.Equal(0.3, w, 9));
    }
}
