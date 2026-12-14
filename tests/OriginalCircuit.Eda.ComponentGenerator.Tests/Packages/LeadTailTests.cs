using System.Globalization;
using System.Text.RegularExpressions;
using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// Through-hole leads in a body reach 3.0 mm below the board, as they are cut on a finished board,
/// not their length as supplied; a shorter given tail is kept (request 20261214-1200).
/// </summary>
public partial class LeadTailTests
{
    [GeneratedRegex(@"CARTESIAN_POINT\('',\((-?[\d.Ee+-]+),(-?[\d.Ee+-]+),(-?[\d.Ee+-]+)\)\)")]
    private static partial Regex Point();

    /// <summary>The lowest Z of the body's model: its leads' tips.</summary>
    private static double Lowest(PackageDefinition package)
    {
        var issues = new IssueList();
        BodyResult? body = BodyGenerator.Generate(package, "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotNull(body);
        return Math.Round(Point().Matches(body.StepText).Min(m => double.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture)), 6);
    }

    [Fact]
    public void A_to220s_leads_are_cut_3_mm_below_the_board()
    {
        // ST TO-220: L − L1 is about 9.8 mm as supplied.
        Assert.Equal(-3.0, Lowest(ThroughHoleFamilyTests.To220()));
    }

    /// <summary>TI LP0003A (TO-92), L 12.7 from the body's underside.</summary>
    private static PackageDefinition To92(bool formed)
    {
        PackageDefinition p = PackageFamilyTests.Package("to-92", new()
        {
            ["E"] = Dimension.Range(4.44, 5.21), ["D"] = Dimension.Range(3.17, 4.19), ["A"] = Dimension.Range(4.32, 5.34),
            ["E1"] = Dimension.Range(3.43, 4.83), ["D1"] = Dimension.Range(2.03, 2.67),
            ["e"] = Dimension.Tolerance(1.27, 0.13), ["b"] = Dimension.Range(0.38, 0.55), ["c"] = Dimension.Range(0.35, 0.43), ["L"] = new Dimension(12.7, null, null),
        }, formed ? """{ "leads": 3, "form": "formed" }""" : """{ "leads": 3 }""");
        if (formed)
        {
            p.Dims["A1"] = new Dimension(null, null, 4.0);
            p.Dims["e1"] = Dimension.Range(2.4, 2.9);
        }

        return p;
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_to92s_leads_are_cut_3_mm_below_the_board_wherever_the_body_stands(bool formed)
    {
        // Formed, the body stands 4.0 up (A1), so L becomes 7.0; straight, it rests on the board and L becomes 3.0.
        Assert.Equal(-3.0, Lowest(To92(formed)));
    }

    private static PackageDefinition Dip(Dimension l) => PackageFamilyTests.Package("dip", new()
    {
        ["D"] = Dimension.Range(9.02, 10.16), ["E1"] = Dimension.Range(6.10, 6.60), ["A"] = Dimension.Range(4.0, 5.08), ["A1"] = Dimension.Range(0.51, 0.6),
        ["A2"] = Dimension.Range(2.92, 4.0), ["e"] = 2.54, ["eA"] = 7.62, ["b"] = Dimension.Range(0.38, 0.53), ["b1"] = Dimension.Range(1.14, 1.78),
        ["c"] = 0.25, ["L"] = l,
    }, """{ "pinsPerSide": 4 }""");

    [Fact]
    public void A_dips_tails_are_cut_to_3_mm_and_a_shorter_tail_is_kept()
    {
        Assert.Equal(-3.0, Lowest(Dip(Dimension.Range(3.18, 3.81))));
        Assert.Equal(-2.7, Lowest(Dip(Dimension.Range(2.5, 2.9))));
    }

    [Fact]
    public void A_radial_parts_as_supplied_leads_are_cut_to_3_mm()
    {
        // A 5 mm LED's leads are about 25 mm as supplied (Cree C503).
        PackageDefinition p = ThroughHoleFamilyTests.Radial();
        p.Dims["L"] = Dimension.Range(24.0, 26.0);
        Assert.Equal(-3.0, Lowest(p));

        p.Dims["L"] = 2.0;
        Assert.Equal(-2.0, Lowest(p));
    }

    [Fact]
    public void An_axial_parts_leads_are_cut_to_3_mm()
    {
        PackageDefinition p = ThroughHoleFamilyTests.Axial();
        p.Dims["L1"] = 25.4;
        Assert.Equal(-3.0, Lowest(p));
    }

    [Fact]
    public void The_cut_notes_the_given_length_without_float_noise()
    {
        // TO-92 #858 printed "given 14.094999999999999" (request 20261214-1300).
        OriginalCircuit.Mech.STEP.Components.Dim cut = BodyGenerator.CutTail(new OriginalCircuit.Mech.STEP.Components.Dim(14.094999999999999), 2.0);
        Assert.Equal(5.0, cut.Nominal);
        Assert.Contains("(given 14.095)", cut.Note, StringComparison.Ordinal);
    }
}
