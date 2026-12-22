using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// An output and its reference stand a blank row apart (the owner's rule, request 20261222-0030:
/// VIOUT | VZCR on Allegro ACS716), and a gapBefore the layout drops says so.
/// </summary>
public class ReferenceOutputTests
{
    private static object Pin(string number, string name, string? role = null, int? gapBefore = null) => gapBefore is int g
        ? new { number, name, role, placement = new { gapBefore = g } }
        : role is null ? new { number, name } : new { number, name, role };

    private static (SymbolPart Part, IssueList Issues) Generate(params object[] pins)
    {
        var issues = new IssueList();
        SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, null), new StyleProfile(), issues);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        return (Assert.Single(r!.Symbol.Parts), issues);
    }

    private static readonly object[] s_acs716 =
    [
        Pin("1", "IP+"), Pin("5", "IP-"), Pin("9", "GND"), Pin("10", "VZCR"), Pin("11", "FILTER", "config.strap"),
        Pin("12", "VIOUT", "analog.out"), Pin("13", "FAULT", "status.out"), Pin("14", "VCC"),
    ];

    [Theory]
    [InlineData("VZCR")]
    [InlineData("REFOUT")]
    [InlineData("VREF_OUT")]
    public void A_reference_output_sits_a_row_below_the_analog_output(string name)
    {
        object[] pins = [.. s_acs716.Take(3), Pin("10", name), .. s_acs716.Skip(4)];
        (SymbolPart part, _) = Generate(pins);
        SymbolPin output = part.Pins.Single(p => p.Name == "VIOUT"), reference = part.Pins.Single(p => p.Name == name);
        Assert.Equal(SymbolSide.Right, reference.Side);
        Assert.Equal(200, output.Location.Y - reference.Location.Y);
    }

    [Fact]
    public void A_gapBefore_on_the_right_opens_rows()
    {
        object[] pins = [.. s_acs716.Take(3), Pin("10", "VZCR", "analog.out"), Pin("11", "FILTER", "config.strap"), Pin("12", "VIOUT", "analog.out", 2), .. s_acs716.Skip(6)];
        (SymbolPart part, IssueList issues) = Generate(pins);
        Assert.Equal(300, part.Pins.Single(p => p.Name == "VZCR").Location.Y - part.Pins.Single(p => p.Name == "VIOUT").Location.Y);
        Assert.DoesNotContain(issues.All, i => i.Path.EndsWith(".gapBefore", StringComparison.Ordinal));
    }

    [Fact]
    public void A_gapBefore_on_the_top_pin_of_a_side_is_reported()
    {
        // The lane's ACS716: gapBefore on VZCR, which draws at the top of the right side.
        object[] pins = [.. s_acs716.Take(3), Pin("10", "VZCR", "analog.out", 1), .. s_acs716.Skip(4)];
        (_, IssueList issues) = Generate(pins);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "pins[3].placement.gapBefore");
    }
}
