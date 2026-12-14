using OriginalCircuit.Eda.ComponentGenerator.Bodies;
using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Packages;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Packages;

/// <summary>
/// A two-terminal DFN longer than it is wide (request 20261214-1500): a dfn's terminals need only
/// clear E, the body across its rows, not D.
/// </summary>
public class TwoTerminalDfnTests
{
    /// <summary>Comchip CDBU00340 (0603 two-terminal DFN): E 1.60-1.80, D 0.80-1.00, L 0.30-0.45.</summary>
    private static PackageDefinition Cdbu00340() => PackageFamilyTests.Package("dfn", new()
    {
        ["E"] = Dimension.Range(1.60, 1.80), ["D"] = Dimension.Range(0.80, 1.00), ["A"] = Dimension.Range(0.45, 0.55),
        ["e"] = 0.5, ["b"] = Dimension.Range(0.55, 0.65), ["L"] = Dimension.Range(0.30, 0.45),
    }, """{ "pinsPerSide": 1 }""");

    [Fact]
    public void Its_terminals_are_checked_against_e_only()
    {
        var issues = new IssueList();
        PackageGeometry? g = PackageFamilies.Find("dfn")!.Describe(Cdbu00340(), issues);
        Assert.True(g is not null, string.Join("; ", issues.All));
        Assert.Equal(["1", "2"], g.AllLeads.Select(x => x.Lead.Designator).Order(StringComparer.Ordinal));

        BodyResult? body = BodyGenerator.Generate(Cdbu00340(), "X", issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(2, body!.Terminals.Count);
    }

    [Fact]
    public void Terminals_that_meet_across_e_are_still_refused()
    {
        PackageDefinition p = Cdbu00340();
        p.Dims["L"] = Dimension.Range(0.70, 0.80);
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.L" && i.Severity == IssueSeverity.Error);
    }

    [Fact]
    public void A_qfn_still_checks_its_terminals_against_the_shorter_side()
    {
        PackageDefinition p = PackageFamilyTests.Package("qfn", new()
        {
            ["E"] = Dimension.Range(1.60, 1.80), ["D"] = Dimension.Range(0.80, 1.00), ["A"] = Dimension.Range(0.45, 0.55),
            ["e"] = 0.5, ["b"] = Dimension.Range(0.2, 0.3), ["L"] = Dimension.Range(0.30, 0.45),
        }, """{ "nd": 1, "ne": 1 }""");
        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("qfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Path == "package.dims.L" && i.Severity == IssueSeverity.Error);
    }

    private static (BodyResult? Body, IssueList Issues) Body(PackageDefinition p)
    {
        var issues = new IssueList();
        return (BodyGenerator.Generate(p, "X", issues), issues);
    }

    [Fact]
    public void A_band_marks_pin_1_in_place_of_the_dot()
    {
        PackageDefinition banded = Cdbu00340();
        banded.Body = new BodyOptions { Pin1Band = true };
        (BodyResult? band, IssueList issues) = Body(banded);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.NotEqual(Body(Cdbu00340()).Body!.StepText, band!.StepText);

        banded.Body.Pin1BandWidth = 0.2;
        Assert.NotEqual(band.StepText, Body(banded).Body!.StepText);
    }

    [Theory]
    [InlineData(null, 0.2, true, "package.body.pin1BandWidth")]
    [InlineData(true, -0.1, true, "package.body.pin1BandWidth")]
    [InlineData(true, null, false, "package.body.pin1Band")]
    public void Band_inputs_that_cannot_be_drawn_are_errors(bool? band, double? width, bool alsoDot, string path)
    {
        PackageDefinition p = Cdbu00340();
        p.Body = new BodyOptions { Pin1Band = band, Pin1BandWidth = width, Pin1Dot = alsoDot ? null : true };
        Assert.Contains(Body(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void A_band_on_a_body_that_cannot_draw_one_is_ignored_with_a_warning()
    {
        PackageDefinition p = PackageFamilyTests.Package("chip-diode", new()
        {
            ["L"] = Dimension.Tolerance(2.0, 0.1), ["W"] = Dimension.Tolerance(1.25, 0.1), ["A"] = 1.0, ["T"] = Dimension.Tolerance(0.5, 0.1),
        });
        p.Body = new BodyOptions { Pin1Band = true };
        (BodyResult? body, IssueList issues) = Body(p);
        Assert.NotNull(body);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "package.body.pin1Band");
    }

    [Fact]
    public void The_band_s_offset_places_it_from_pin_1_s_end()
    {
        // Comchip CDBU0240 prints its band right to the end (request 20261214-1900).
        PackageDefinition banded = Cdbu00340();
        banded.Body = new BodyOptions { Pin1Band = true };
        string standard = Body(banded).Body!.StepText;
        banded.Body.Pin1BandOffset = 0;
        (BodyResult? flush, IssueList issues) = Body(banded);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(standard, flush!.StepText);
    }

    [Theory]
    [InlineData(null, 0.0, "package.body.pin1BandOffset")]
    [InlineData(true, -0.05, "package.body.pin1BandOffset")]
    public void Band_offsets_that_cannot_be_drawn_are_errors(bool? band, double offset, string path)
    {
        PackageDefinition p = Cdbu00340();
        p.Body = new BodyOptions { Pin1Band = band, Pin1BandOffset = offset };
        Assert.Contains(Body(p).Issues.All, i => i.Severity == IssueSeverity.Error && i.Path == path);
    }

    [Fact]
    public void Terminals_may_climb_the_end_faces()
    {
        // CDBU0240's L-shaped terminals: 0.05 plating under the body, rising 0.28-0.35 up the ends.
        PackageDefinition p = Cdbu00340();
        p.Dims["A3"] = 0.05;
        string flat = Body(p).Body!.StepText;
        p.Dims["L3"] = Dimension.Range(0.28, 0.35);
        (BodyResult? risen, IssueList issues) = Body(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(flat, risen!.StepText);
    }

    [Theory]
    [InlineData(0.04, null)]
    [InlineData(0.5, null)]
    public void A_rise_that_cannot_be_drawn_is_refused(double rise, double? pullBack)
    {
        PackageDefinition p = Cdbu00340();
        p.Dims["A3"] = 0.05;
        p.Dims["L3"] = rise;
        if (pullBack is double l1)
        {
            p.Dims["L1"] = l1;
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.L3");
    }

    [Fact]
    public void Pulled_back_terminals_climb_the_end_faces_by_a_narrower_strip()
    {
        // Nexperia PMEG4020EPK (SOD1608; request 20261214-2220): the terminals stop 0.05 short of the
        // ends, and a narrower strip joins each to the end face it climbs.
        PackageDefinition p = Cdbu00340();
        p.Dims["A3"] = 0.05;
        p.Dims["L1"] = 0.05;
        p.Dims["L3"] = 0.3;
        (BodyResult? full, IssueList issues) = Body(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        p.Dims["b3"] = 0.3;
        (BodyResult? strip, issues) = Body(p);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.NotEqual(full!.StepText, strip!.StepText);
    }

    [Theory]
    [InlineData(0.3, null)]  // no rise to climb by
    [InlineData(0.0, 0.3)]   // no width
    [InlineData(0.7, 0.3)]   // wider than the terminals (b 0.55-0.65)
    public void A_strip_that_cannot_be_drawn_is_refused(double strip, double? rise)
    {
        PackageDefinition p = Cdbu00340();
        p.Dims["A3"] = 0.05;
        p.Dims["b3"] = strip;
        if (rise is double l3)
        {
            p.Dims["L3"] = l3;
        }

        var issues = new IssueList();
        Assert.Null(PackageFamilies.Find("dfn")!.Describe(p, issues));
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "package.dims.b3");
    }
}
