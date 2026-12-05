using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Geometry;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;
using static OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols.SymbolGeneratorTests;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>The op amp, comparator and logic layouts, against the v2 symbols they follow.</summary>
public class LayoutTests
{
    private static (SymbolResult? Result, IssueList Issues) Generate(IEnumerable<object> pins, string layout)
    {
        var issues = new IssueList();
        return (SymbolGenerator.Generate(Definition(pins, new { layout }), new StyleProfile(), issues), issues);
    }

    private static SymbolPin P(SymbolResult r, string number) => r.Symbol.AllPins.Single(p => p.Number == number);

    private static readonly object[] s_dualOpAmp =
    [
        Pin("1", "OUT1"), Pin("2", "IN1-"), Pin("3", "IN1+"), Pin("4", "V-"),
        Pin("5", "IN2+"), Pin("6", "IN2-"), Pin("7", "OUT2"), Pin("8", "V+"),
    ];

    [Fact]
    public void Dual_op_amp_matches_the_v2_triangle()
    {
        var (r, issues) = Generate(s_dualOpAmp, "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal(2, r.Symbol.Parts.Count);
        foreach (SymbolPart part in r.Symbol.Parts)
        {
            Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], part.Outline!);
        }

        // v2 LMV358B part 1: + at (-200, 200) above - at (-200, -200), the output at the apex with
        // its name hidden, V+ meeting the slope at (0, 270) and reaching 600 mil, V- mirrored.
        Assert.Equal(("+", new Vec2(-200, 200), SymbolSide.Left), (P(r, "3").Name, P(r, "3").Location, P(r, "3").Side));
        Assert.Equal(("-", new Vec2(-200, -200), SymbolSide.Left), (P(r, "2").Name, P(r, "2").Location, P(r, "2").Side));
        Assert.Equal(new Vec2(400, 0), P(r, "1").Location);
        Assert.False(P(r, "1").ShowName);
        Assert.Equal((new Vec2(0, 270), 330.0, SymbolSide.Top), (P(r, "8").Location, P(r, "8").Length, P(r, "8").Side));
        Assert.Equal((new Vec2(0, -270), 330.0, SymbolSide.Bottom), (P(r, "4").Location, P(r, "4").Length, P(r, "4").Side));
        Assert.Equal(new Vec2(0, 600), P(r, "8").HotSpot);

        // Supplies are on part 1 only; the second amplifier is part 2.
        Assert.Equal(["1", "2", "3", "4", "8"], r.Symbol.Parts[0].Pins.Select(p => p.Number).Order());
        Assert.Equal(["5", "6", "7"], r.Symbol.Parts[1].Pins.Select(p => p.Number).Order());
    }

    [Fact]
    public void Comparator_with_named_supplies_and_an_extra_pin()
    {
        var (r, issues) = Generate([Pin("1", "OUT"), Pin("2", "VDD"), Pin("3", "VIN+"), Pin("4", "VIN-"), Pin("5", "VSS"), Pin("6", "SHDN")], "comparator");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal(SymbolSide.Top, P(r, "2").Side);
        Assert.Equal(SymbolSide.Bottom, P(r, "5").Side);
        Assert.Equal("+", P(r, "3").Name);

        // The shutdown pin goes on a rectangular part of its own.
        Assert.Equal(2, r.Symbol.Parts.Count);
        Assert.Null(r.Symbol.Parts[1].Outline);
        Assert.Equal("6", Assert.Single(r.Symbol.Parts[1].Pins).Number);
    }

    [Fact]
    public void Not_connected_pins_are_hidden_on_an_amplifier()
    {
        var (r, issues) = Generate([Pin("1", "NC"), Pin("2", "-IN"), Pin("3", "+IN"), Pin("4", "V-"), Pin("5", "NC2"), Pin("6", "OUT"), Pin("7", "V+"), Pin("8", "NC3")], "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        SymbolPart part = Assert.Single(r.Symbol.Parts);
        Assert.All(new[] { "1", "5", "8" }, n => Assert.True(P(r, n).Hidden));
    }

    [Fact]
    public void An_amplifier_without_an_output_is_an_error()
    {
        var (r, issues) = Generate([Pin("1", "IN+"), Pin("2", "IN-"), Pin("3", "V+"), Pin("4", "V-")], "opamp");
        Assert.Null(r);
        Assert.Contains(issues.All, i => i.Path == "symbol.layout" && i.Message.Contains("0 outputs", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("+INA", "A")]
    [InlineData("INA+", "A")]
    [InlineData("OUTA", "A")]
    [InlineData("1IN+", "1")]
    [InlineData("IN1-", "1")]
    [InlineData("1OUT", "1")]
    [InlineData("VIN+", "")]
    [InlineData("OUT", "")]
    [InlineData("INP", "")]
    [InlineData("INNB", "B")]
    public void Reads_the_amplifier_from_a_pin_name(string name, string channel) => Assert.Equal(channel, AmplifierLayout.ChannelOf(name));

    [Fact]
    public void Logic_channels_line_inputs_up_with_their_outputs()
    {
        // MC74HC125-style quad buffer: each buffer's enable and input level with its output.
        var pins = new List<object> { Pin("14", "VCC"), Pin("13", "GND") };
        for (int c = 1; c <= 4; c++)
        {
            string n(int k) => ((c - 1) * 3 + k).ToString(System.Globalization.CultureInfo.InvariantCulture);
            pins.Add(new { number = n(1), name = $"{c}OE", activeLow = true });
            pins.Add(Pin(n(2), $"{c}A"));
            pins.Add(Pin(n(3), $"{c}Y"));
        }

        var (r, issues) = Generate(pins, "logic");
        Assert.True(r is not null, string.Join("\n", issues.All));
        SymbolPart part = Assert.Single(r.Symbol.Parts);
        double previous = double.MaxValue;
        for (int c = 1; c <= 4; c++)
        {
            SymbolPin input = part.Pins.Single(p => p.Name == $"{c}A"), output = part.Pins.Single(p => p.Name == $"{c}Y");
            Assert.Equal(SymbolSide.Left, input.Side);
            Assert.Equal(SymbolSide.Right, output.Side);
            double top = part.Pins.Where(p => p.Name.Contains($"{c}", StringComparison.Ordinal)).Max(p => p.Location.Y);
            Assert.Equal(top, output.Location.Y);
            Assert.True(top < previous);
            previous = part.Pins.Where(p => p.Name.Contains($"{c}", StringComparison.Ordinal)).Min(p => p.Location.Y);
        }

        Assert.Equal(part.Pins.Max(p => p.Location.Y), P(r, "14").Location.Y);
        Assert.Equal(part.Pins.Min(p => p.Location.Y), P(r, "13").Location.Y);
    }

    [Fact]
    public void Unknown_layout_is_an_error()
    {
        var (r, issues) = Generate([Pin("1", "VDD")], "hexagon");
        Assert.Null(r);
        Assert.Contains(issues.All, i => i.Path == "symbol.layout");
    }
}
