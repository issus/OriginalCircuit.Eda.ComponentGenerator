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
    public void A_gapBefore_on_the_top_pin_of_a_side_starts_it_lower()
    {
        // The lane's ACS716: gapBefore on VZCR, the top of the right side (request 20261222-0100 item 4).
        object[] pins = [.. s_acs716.Take(3), Pin("10", "VZCR", "analog.out", 1), .. s_acs716.Skip(4)];
        (SymbolPart part, IssueList issues) = Generate(pins);
        double top = part.Pins.Where(p => p.Side == SymbolSide.Left).Max(p => p.Location.Y);
        Assert.Equal(100, top - part.Pins.Single(p => p.Name == "VZCR").Location.Y);
        Assert.DoesNotContain(issues.All, i => i.Path.EndsWith(".gapBefore", StringComparison.Ordinal));
    }

    [Fact]
    public void A_gapBefore_in_channel_rows_opens_rows()
    {
        object Gated(string number, string name, int? gap) => gap is int g ? new { number, name, placement = new { gapBefore = g } } : new { number, name };
        object[] Pins(int? gap) => [Gated("1", "1A", null), Gated("2", "1B", null), Gated("3", "1Y", gap), Gated("4", "GND", null), Gated("5", "VCC", null)];
        SymbolPart At(int? gap)
        {
            var issues = new IssueList();
            SymbolResult? r = SymbolGenerator.Generate(SymbolGeneratorTests.Definition(Pins(gap), new { layout = "logic" }), new StyleProfile(), issues);
            Assert.False(issues.HasErrors, string.Join("; ", issues.All));
            return Assert.Single(r!.Symbol.Parts);
        }

        double Drop(SymbolPart part) => part.Pins.Single(p => p.Name == "1A").Location.Y - part.Pins.Single(p => p.Name == "1Y").Location.Y;
        Assert.Equal(0, Drop(At(null)));
        // 1Y already has two blank rows above it (level with VCC, then the group gap): four drops it two.
        Assert.Equal(0, Drop(At(2)));
        Assert.Equal(200, Drop(At(4)));
    }

    [Fact]
    public void A_gapBefore_the_op_amp_layout_drops_is_reported()
    {
        object Amp(string number, string name, int? gap = null) => gap is int g ? new { number, name, placement = new { gapBefore = g } } : new { number, name };
        var issues = new IssueList();
        SymbolGenerator.Generate(SymbolGeneratorTests.Definition([Amp("1", "OUT"), Amp("2", "V-"), Amp("3", "IN+", 1), Amp("4", "IN-"), Amp("5", "V+")], new { layout = "opamp" }), new StyleProfile(), issues);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "pins[2].placement.gapBefore");
    }
}
