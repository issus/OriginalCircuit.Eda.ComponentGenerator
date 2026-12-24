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

        // The shutdown pin goes on the upper slope beside the positive supply, 100 mil toward the
        // apex (request 20261217-1510), and the triangle keeps v2's 800 mil.
        SymbolPart part = Assert.Single(r.Symbol.Parts);
        Assert.Equal((new Vec2(100, 200), SymbolSide.Top, new Vec2(100, 600)), (P(r, "6").Location, P(r, "6").Side, P(r, "6").HotSpot));
        Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], part.Outline!);
        Assert.Equal(new Vec2(0, 270), P(r, "2").Location);
        Assert.Equal(new Vec2(400, 0), P(r, "1").Location);
    }

    /// <summary>
    /// TI LM393 in WSON-8 (request 20261217-0100): the exposed pad is a second GND. It sits beside pin 4
    /// toward the apex, not beside the inverting input, with a grid's room either way.
    /// </summary>
    [Fact]
    public void A_second_supply_pin_goes_beside_its_namesake_away_from_the_inputs()
    {
        var (r, issues) = Generate(
        [
            Pin("1", "1OUT"), Pin("2", "1IN-"), Pin("3", "1IN+"), Pin("4", "GND"),
            Pin("5", "2IN+"), Pin("6", "2IN-"), Pin("7", "2OUT"), Pin("8", "VCC"), Pin("9", "GND"),
        ], "comparator");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal(2, r.Symbol.Parts.Count);
        Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], r.Symbol.Parts[0].Outline!);
        Assert.Equal(new Vec2(0, 270), P(r, "8").Location);
        Assert.Equal(new Vec2(0, -270), P(r, "4").Location);
        Assert.Equal((new Vec2(100, -200), SymbolSide.Bottom, -600.0), (P(r, "9").Location, P(r, "9").Side, P(r, "9").HotSpot.Y));

        // At least one empty grid (100 mil) between the second GND and either input, both ways.
        Assert.All(new[] { "2", "3" }, input => Assert.True(Math.Abs(P(r, "9").Location.X - P(r, input).Location.X) >= 200, $"pin 9 crowds input {input}"));
        Assert.Equal(["1", "2", "3", "4", "8", "9"], r.Symbol.Parts[0].Pins.Select(p => p.Number).Order(StringComparer.Ordinal));
    }

    /// <summary>
    /// A pin's own electrical type counts only under a profile that takes types from roles, as in the
    /// other layouts. The house profile makes every pin passive: a comparator's inputs, supplies and
    /// open-collector output alike (request 20261217-0100 item 1).
    /// </summary>
    [Theory]
    [InlineData("passive", PinElectrical.Passive, PinElectrical.Passive, PinElectrical.Passive)]
    [InlineData("role", PinElectrical.OpenCollector, PinElectrical.Input, PinElectrical.Power)]
    public void A_comparators_electrical_types_follow_the_profile(string types, PinElectrical output, PinElectrical input, PinElectrical supply)
    {
        var profile = new StyleProfile();
        profile.Symbol.PinElectricalTypes = types;
        var issues = new IssueList();
        ComponentDefinition definition = Definition([new { number = "1", name = "OUT", electrical = "open-collector" }, Pin("2", "VSS"), Pin("3", "VIN+"), Pin("4", "VIN-"), Pin("5", "VDD")], new { layout = "comparator" });
        SymbolResult? r = SymbolGenerator.Generate(definition, profile, issues);
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal((output, input, input), (P(r, "1").Electrical, P(r, "3").Electrical, P(r, "4").Electrical));
        Assert.Equal((supply, supply), (P(r, "2").Electrical, P(r, "5").Electrical));
    }

    /// <summary>
    /// The triangle keeps v2's 800 mil whatever the supply names (request 20261217-1510): VDD over
    /// GND, 3 mil too long at v2's 50 mil margins, comes 10 mil closer to the slopes.
    /// </summary>
    [Fact]
    public void Supply_names_come_closer_to_the_slopes_rather_than_grow_the_triangle()
    {
        var (r, issues) = Generate([Pin("1", "OUT"), Pin("2", "GND"), Pin("3", "IN+"), Pin("4", "IN-"), Pin("5", "VDD")], "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], Assert.Single(r.Symbol.Parts).Outline!);
        Assert.Equal((new Vec2(0, 270), 40.0), (P(r, "5").Location, P(r, "5").NameMarginMils));
        Assert.Equal((new Vec2(0, -270), 40.0), (P(r, "2").Location, P(r, "2").NameMarginMils));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);

        // V+ over V- keeps v2's margins.
        var (v, _) = Generate(s_dualOpAmp, "opamp");
        Assert.Equal(50.0, P(v!, "8").NameMarginMils);
    }

    /// <summary>Names too long to meet across the 800 mil triangle (VCC+ over VCC-) keep it, with a warning.</summary>
    [Fact]
    public void Long_supply_names_keep_the_triangle_and_warn()
    {
        var (r, issues) = Generate([Pin("1", "OUT"), Pin("2", "VCC-"), Pin("3", "IN+"), Pin("4", "IN-"), Pin("5", "VCC+")], "comparator");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], Assert.Single(r.Symbol.Parts).Outline!);
        Assert.Equal((new Vec2(0, 270), new Vec2(0, 600)), (P(r, "5").Location, P(r, "5").HotSpot));
        Assert.Equal(new Vec2(0, -270), P(r, "2").Location);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "symbol.layout" && i.Message.Contains("VCC+", StringComparison.Ordinal));
    }

    /// <summary>A comparator's chip select (Microchip MCP6043's low-power select) sits beside the supply.</summary>
    [Fact]
    public void A_chip_select_goes_on_the_upper_slope()
    {
        var (r, issues) = Generate([Pin("1", "OUT"), Pin("2", "VSS"), Pin("3", "VIN+"), Pin("4", "VIN-"), Pin("5", "CS"), Pin("6", "VDD")], "comparator");
        Assert.True(r is not null, string.Join("\n", issues.All));
        SymbolPart part = Assert.Single(r.Symbol.Parts);
        Assert.Equal((new Vec2(100, 200), SymbolSide.Top), (P(r, "5").Location, P(r, "5").Side));
        Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], part.Outline!);
    }

    /// <summary>A pin placed on the left, or any other control pin (a latch), stays at the left edge.</summary>
    [Fact]
    public void A_latch_or_a_pin_placed_left_stays_at_the_edge()
    {
        var (latch, issues) = Generate([Pin("1", "OUT"), Pin("2", "VSS"), Pin("3", "VIN+"), Pin("4", "VIN-"), Pin("5", "LE"), Pin("6", "VDD")], "comparator");
        Assert.True(latch is not null, string.Join("\n", issues.All));
        Assert.Equal((new Vec2(-200, 0), SymbolSide.Left), (P(latch, "5").Location, P(latch, "5").Side));

        object placed = new { number = "5", name = "SHDN", placement = new { side = "left" } };
        var (left, more) = Generate([Pin("1", "OUT"), Pin("2", "VSS"), Pin("3", "VIN+"), Pin("4", "VIN-"), placed, Pin("6", "VDD")], "comparator");
        Assert.True(left is not null, string.Join("\n", more.All));
        Assert.Equal(new Vec2(-200, 0), P(left, "5").Location);
    }

    /// <summary>
    /// TI TLV4113 in HVSSOP-10 (request 20261217-1510, #2164): each amplifier's shutdown on its own
    /// part beside VDD's place, and the PowerPAD's second GND a step further toward the apex, clear
    /// of the shutdown's name.
    /// </summary>
    [Fact]
    public void Each_amplifier_s_shutdown_goes_on_its_own_part()
    {
        object Pn(string number, string name, string? channel = null, string? role = null, bool? activeLow = null) => new { number, name, channel, role, activeLow };
        var (r, issues) = Generate(
        [
            Pn("1", "1OUT", "1"), Pn("2", "1IN-", "1"), Pn("3", "1IN+", "1"), Pn("4", "GND", role: "ground"),
            Pn("5", "1SHDN", "1", "control.enable", true), Pn("6", "2SHDN", "2", "control.enable", true),
            Pn("7", "2IN+", "2"), Pn("8", "2IN-", "2"), Pn("9", "2OUT", "2"), Pn("10", "VDD", role: "power.in"), Pn("11", "GND", role: "ground"),
        ], "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Equal(2, r.Symbol.Parts.Count);
        Assert.All(r.Symbol.Parts, part => Assert.Equal([new Vec2(-200, 400), new Vec2(400, 0), new Vec2(-200, -400)], part.Outline!));
        Assert.Contains(r.Symbol.Parts[0].Pins, p => p.Number == "5" && p.Location == new Vec2(100, 200) && p.Side == SymbolSide.Top);
        Assert.Contains(r.Symbol.Parts[1].Pins, p => p.Number == "6" && p.Location == new Vec2(100, 200) && p.Side == SymbolSide.Top);
        Assert.Equal(new Vec2(0, -270), P(r, "4").Location);
        Assert.Equal((new Vec2(200, -130), SymbolSide.Bottom), (P(r, "11").Location, P(r, "11").Side));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }
    [Fact]
    public void Channels_are_read_from_spaced_names_and_from_the_pin_s_channel()
    {
        var (spaced, issues) = Generate([Pin("1", "Out A"), Pin("2", "-In A"), Pin("3", "+In A"), Pin("4", "V-"), Pin("5", "+In B"), Pin("6", "-In B"), Pin("7", "Out B"), Pin("8", "V+")], "opamp");
        Assert.True(spaced is not null, string.Join("\n", issues.All));
        Assert.Equal(2, spaced.Symbol.Parts.Count);
        Assert.Equal(["1", "2", "3", "4", "8"], spaced.Symbol.Parts[0].Pins.Select(p => p.Number).Order(StringComparer.Ordinal));

        object Chan(string number, string name, string channel) => new { number, name, channel };
        var (given, more) = Generate([Chan("1", "OUT", "1"), Chan("2", "IN-", "1"), Chan("3", "IN+", "1"), Pin("4", "V-"), Chan("5", "IN+", "2"), Chan("6", "IN-", "2"), Chan("7", "OUT", "2"), Pin("8", "V+")], "opamp");
        Assert.True(given is not null, string.Join("\n", more.All));
        Assert.Equal(["5", "6", "7"], given.Symbol.Parts[1].Pins.Select(p => p.Number).Order(StringComparer.Ordinal));
        Assert.DoesNotContain(more.All, i => i.Path.EndsWith(".channel", StringComparison.Ordinal));
    }

    /// <summary>
    /// TI THS4041 (SLOS237B p.16 Figure 66; request 20261219-1800): both offset-null pins on the
    /// lower slope, left of the negative supply, as the datasheet draws the nulling pot between them,
    /// on the one part. The worker places them on the bottom; NULL names alone do the same.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Offset_null_pins_go_on_the_lower_slope(bool placed)
    {
        object Null(string number) => placed ? new { number, name = "NULL", role = "config.strap", placement = new { side = "bottom" } } : new { number, name = "NULL" };
        var (r, issues) = Generate([Null("1"), Pin("2", "IN-"), Pin("3", "IN+"), Pin("4", "V-"), Pin("6", "OUT"), Pin("7", "V+"), Null("8")], "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Single(r.Symbol.Parts);
        Assert.Equal((new Vec2(-100, -330), SymbolSide.Bottom, false), (P(r, "1").Location, P(r, "1").Side, P(r, "1").ShowName));
        Assert.Equal((new Vec2(0, -270), SymbolSide.Bottom, false), (P(r, "8").Location, P(r, "8").Side, P(r, "8").ShowName));
        Assert.Equal(-600, P(r, "1").Location.Y - P(r, "1").Length);
        Assert.Equal(new Vec2(100, -200), P(r, "4").Location);
        Assert.Equal(new Vec2(0, 270), P(r, "7").Location);
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void Offset_null_pins_sit_left_of_both_negative_supplies()
    {
        var (r, issues) = Generate([Pin("1", "NULL"), Pin("2", "IN-"), Pin("3", "IN+"), Pin("4", "V-"), Pin("6", "OUT"), Pin("7", "V+"), Pin("8", "NULL"), new { number = "9", name = "GND", role = "ground" }], "opamp");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.Single(r.Symbol.Parts);
        Assert.Equal([-100.0, 0, 100, 200], new[] { "1", "8", "4", "9" }.Select(n => P(r, n).Location.X));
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

    [Fact]
    public void A_gates_inputs_read_by_name_whatever_their_numbers()
    {
        // TI SN74AUP2G08 (RSE0008A; request 20261221-2100): 1B and 2B have the lower numbers.
        var (r, issues) = Generate([Pin("1", "1B"), Pin("2", "1A"), Pin("3", "2Y"), Pin("4", "GND"), Pin("5", "2B"), Pin("6", "2A"), Pin("7", "1Y"), Pin("8", "VCC")], "logic");
        Assert.True(r is not null, string.Join("\n", issues.All));
        Assert.True(P(r, "2").Location.Y > P(r, "1").Location.Y, "1A above 1B");
        Assert.True(P(r, "6").Location.Y > P(r, "5").Location.Y, "2A above 2B");
        Assert.True(P(r, "1").Location.Y > P(r, "6").Location.Y, "gate 1 above gate 2");
    }
}
