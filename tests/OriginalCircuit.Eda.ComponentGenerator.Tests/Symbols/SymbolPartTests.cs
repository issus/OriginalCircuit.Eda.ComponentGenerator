using OriginalCircuit.Eda.ComponentGenerator.Definitions;
using OriginalCircuit.Eda.ComponentGenerator.Model;
using OriginalCircuit.Eda.ComponentGenerator.Profile;
using OriginalCircuit.Eda.ComponentGenerator.Symbols;
using OriginalCircuit.Eda.ComponentGenerator.Validation;

namespace OriginalCircuit.Eda.ComponentGenerator.Tests.Symbols;

/// <summary>
/// How a symbol is split into parts: no part taller than the height limit (3000 mil by default,
/// about what fits an A4 sheet, counting the gaps between groups), and one part per channel.
/// </summary>
public class SymbolPartTests
{
    private static (SymbolResult? Result, IssueList Issues) Generate(IEnumerable<object> pins, object? symbol = null)
    {
        var issues = new IssueList();
        return (SymbolGenerator.Generate(SymbolGeneratorTests.Definition(pins, symbol), new StyleProfile(), issues), issues);
    }

    /// <summary>
    /// Seven 4-bit ports and two supplies: 28 pins on the right, under the 30 a side that splits a
    /// part, but 34 rows with the gaps between ports, a body 3500 mil tall.
    /// </summary>
    private static List<object> Ports(object? placement = null)
    {
        var pins = new List<object>
        {
            new { number = "1", name = "VDD", role = "power.in", placement },
            new { number = "2", name = "GND", role = "ground", placement },
        };
        for (int port = 0; port < 7; port++)
        {
            for (int bit = 0; bit < 4; bit++)
            {
                pins.Add(new { number = $"{3 + (port * 4) + bit}", name = $"P{(char)('A' + port)}{bit}", role = "io.port", placement });
            }
        }

        return pins;
    }

    [Fact]
    public void A_part_too_tall_with_its_gaps_is_split_to_fit()
    {
        (SymbolResult? tall, IssueList tallIssues) = Generate(Ports(), new { maxPartHeight = 5000 });
        Assert.False(tallIssues.HasErrors, string.Join("; ", tallIssues.All));
        Assert.Equal(3500, Assert.Single(tall!.Symbol.Parts).Body.Height, 3);

        (SymbolResult? r, IssueList issues) = Generate(Ports());
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(r!.Symbol.Parts.Count > 1);
        Assert.All(r.Symbol.Parts, p => Assert.True(p.Body.Height <= 3000, $"part {p.Id} is {p.Body.Height} mil tall"));
        Assert.Equal(30, r.Symbol.AllPins.Count());
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
        Assert.Contains(r.Notes, n => n.Contains("within 3000 mil", StringComparison.Ordinal));

        // A port stays whole: each one's four pins on one part.
        foreach (char port in "ABCDEFG")
        {
            Assert.Single(r.Symbol.Parts, p => p.Pins.Any(x => x.Name.StartsWith($"P{port}", StringComparison.Ordinal)));
        }
    }

    [Fact]
    public void A_part_split_by_hand_and_still_too_tall_is_reported()
    {
        (SymbolResult? r, IssueList issues) = Generate(Ports(new { side = "right", part = 1 }));
        Assert.NotNull(r);
        Assert.Single(r.Symbol.Parts);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Warning && i.Path == "symbol" && i.Message.Contains("over the 3000 mil limit", StringComparison.Ordinal));
    }

    [Fact]
    public void A_limit_too_small_for_four_pins_is_refused()
    {
        (SymbolResult? r, IssueList issues) = Generate(Ports(), new { maxPartHeight = 400 });
        Assert.Null(r);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "symbol.maxPartHeight");
    }

    /// <summary>A dual DAC: the device's supply, ground and reference, then each channel's output and feedback.</summary>
    private static readonly object[] s_dualDac =
    [
        new { number = "1", name = "VDD", role = "power.in" },
        new { number = "2", name = "GND", role = "ground" },
        new { number = "3", name = "REF", role = "power.ref" },
        new { number = "4", name = "VOUTA", role = "analog.out", channel = "A" },
        new { number = "5", name = "FBA", role = "analog.in", channel = "A" },
        new { number = "6", name = "VOUTB_SENSE", role = "analog.out", channel = "B" },
        new { number = "7", name = "FBB", role = "analog.in", channel = "B" },
    ];

    [Fact]
    public void Each_channel_is_its_own_part_after_the_device_pins()
    {
        (SymbolResult? r, IssueList issues) = Generate(s_dualDac);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<SymbolPart> parts = r!.Symbol.Parts;
        Assert.Equal(3, parts.Count);
        Assert.Equal(["GND", "REF", "VDD"], parts[0].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["FBA", "VOUTA"], parts[1].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["FBB", "VOUTB_SENSE"], parts[2].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));

        // Laid out alike: the same body, each pin where its twin is.
        Assert.Equal(parts[2].Body, parts[1].Body);
        Assert.Equal(parts[1].Pins.Select(p => (p.Side, p.Location)), parts[2].Pins.Select(p => (p.Side, p.Location)));
    }

    [Fact]
    public void Supplies_alone_in_no_channel_go_on_the_first_channel_s_part()
    {
        // TI SN65LVDM051 (request 20261213-2330): two LVDS transceivers, only VCC and GND in no channel.
        object[] pins =
        [
            new { number = "16", name = "VCC", role = "power.in" },
            new { number = "8", name = "GND", role = "ground" },
            new { number = "1", name = "1D", role = "bus.lvds.di", channel = "1" },
            new { number = "4", name = "1DE", role = "bus.lvds.de", channel = "1" },
            new { number = "2", name = "1R", role = "bus.lvds.ro", channel = "1" },
            new { number = "14", name = "1Y", role = "bus.lvds.y", channel = "1" },
            new { number = "13", name = "1Z", role = "bus.lvds.z", channel = "1" },
            new { number = "15", name = "1A", role = "bus.lvds.a", channel = "1" },
            new { number = "3", name = "1B", role = "bus.lvds.b", channel = "1" },
            new { number = "7", name = "2D", role = "bus.lvds.di", channel = "2" },
            new { number = "5", name = "2DE", role = "bus.lvds.de", channel = "2" },
            new { number = "6", name = "2R", role = "bus.lvds.ro", channel = "2" },
            new { number = "11", name = "2Y", role = "bus.lvds.y", channel = "2" },
            new { number = "12", name = "2Z", role = "bus.lvds.z", channel = "2" },
            new { number = "10", name = "2A", role = "bus.lvds.a", channel = "2" },
            new { number = "9", name = "2B", role = "bus.lvds.b", channel = "2" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<SymbolPart> parts = r!.Symbol.Parts;
        Assert.Equal(2, parts.Count);
        Assert.Contains(parts[0].Pins, p => p.Name == "VCC");
        Assert.Contains(parts[0].Pins, p => p.Name == "GND");
        Assert.Contains(parts[0].Pins, p => p.Name == "1D");
        Assert.All(parts[1].Pins, p => Assert.StartsWith("2", p.Name, StringComparison.Ordinal));
        Assert.Equal(parts[0].Body.Width, parts[1].Body.Width);

        // The supplies above the channel's pins and the ground below, as on any part.
        double Y(string name) => parts[0].Pins.Single(p => p.Name == name).Location.Y;
        Assert.True(Y("VCC") > Y("1DE") && Y("1D") > Y("GND"));
    }

    [Fact]
    public void Supplies_in_no_channel_keep_part_1_when_a_pin_names_its_part()
    {
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in", placement = new { side = "left", part = 1 } },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "OUT1", role = "analog.out", channel = "1" },
            new { number = "4", name = "OUT2", role = "analog.out", channel = "2" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, r!.Symbol.Parts.Count);
        Assert.Equal(["GND", "VDD"], r.Symbol.Parts[0].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Channels_take_every_part_when_every_pin_names_one_in_natural_order()
    {
        object[] pins =
        [
            new { number = "1", name = "IN10", role = "analog.in", channel = "10" },
            new { number = "2", name = "OUT10", role = "analog.out", channel = "10" },
            new { number = "3", name = "IN2", role = "analog.in", channel = "2" },
            new { number = "4", name = "OUT2", role = "analog.out", channel = "2" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(2, r!.Symbol.Parts.Count);
        Assert.Contains(r.Symbol.Parts[0].Pins, p => p.Name == "IN2");
        Assert.Contains(r.Symbol.Parts[1].Pins, p => p.Name == "IN10");
    }

    [Fact]
    public void Device_pins_may_take_parts_of_their_own_and_the_channels_follow()
    {
        // A data bus on part 2: the channels follow on parts 3 and 4.
        object[] pins =
        [
            .. s_dualDac,
            new { number = "8", name = "D0", role = "io.port", group = "D", index = 0, placement = new { side = "left", part = 2 } },
            new { number = "9", name = "D1", role = "io.port", group = "D", index = 1, placement = new { side = "left", part = 2 } },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<SymbolPart> parts = r!.Symbol.Parts;
        Assert.Equal(4, parts.Count);
        Assert.Equal(["GND", "REF", "VDD"], parts[0].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(["D0", "D1"], parts[1].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Contains(parts[2].Pins, p => p.Name == "VOUTA");
        Assert.Contains(parts[3].Pins, p => p.Name == "VOUTB_SENSE");
    }

    [Fact]
    public void A_pin_naming_both_a_channel_and_a_part_is_refused()
    {
        object[] pins = [.. s_dualDac, new { number = "8", name = "LDACA", role = "control.other", channel = "A", placement = new { side = "left", part = 2 } }];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.Null(r);
        Assert.Contains(issues.All, i => i.Severity == IssueSeverity.Error && i.Path == "pins[7].placement.part");
    }

    [Fact]
    public void Channels_with_other_pins_are_sized_on_their_own()
    {
        // Two current-output channels (output and feedback) and two voltage-output ones (output only). VDD, the only
        // pin in no channel, goes on channel 1's part, which is still sized with channel 2 (request 20261213-2330).
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "IOUT1_RETURN", role = "analog.out", channel = "1" },
            new { number = "3", name = "IFB1_SENSE_INPUT", role = "analog.in", channel = "1" },
            new { number = "4", name = "IOUT2", role = "analog.out", channel = "2" },
            new { number = "5", name = "IFB2", role = "analog.in", channel = "2" },
            new { number = "6", name = "VOUT3", role = "analog.out", channel = "3" },
            new { number = "7", name = "VOUT4", role = "analog.out", channel = "4" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        IReadOnlyList<SymbolPart> parts = r!.Symbol.Parts;
        Assert.Equal(4, parts.Count);
        Assert.Equal(["IFB1_SENSE_INPUT", "IOUT1_RETURN", "VDD"], parts[0].Pins.Select(p => p.Name).Order(StringComparer.Ordinal));
        Assert.Equal(parts[0].Body.Width, parts[1].Body.Width);
        Assert.Equal(parts[2].Body.Width, parts[3].Body.Width);
        Assert.True(parts[2].Body.Width < parts[0].Body.Width, $"{parts[2].Body.Width} vs {parts[0].Body.Width}");
    }

    [Fact]
    public void A_pin_given_only_a_part_keeps_its_role_s_side()
    {
        // Si5344: clock outputs moved to part 2 with no side stay on the right, as their role
        // draws them; an input stays on the left, and a side given by hand still wins.
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "5", name = "OUT0", role = "clock.out", placement = new { part = 2 } },
            new { number = "6", name = "OUT1", role = "clock.out", placement = new { part = 2 } },
            new { number = "7", name = "IN0", role = "clock.in", placement = new { part = 2 } },
            new { number = "8", name = "OUT2", role = "clock.out", placement = new { side = "left", part = 2 } },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        SymbolPart part2 = r!.Symbol.Parts[1];
        Assert.Equal(SymbolSide.Right, part2.Pins.Single(p => p.Name == "OUT0").Side);
        Assert.Equal(SymbolSide.Right, part2.Pins.Single(p => p.Name == "OUT1").Side);
        Assert.Equal(SymbolSide.Left, part2.Pins.Single(p => p.Name == "IN0").Side);
        Assert.Equal(SymbolSide.Left, part2.Pins.Single(p => p.Name == "OUT2").Side);
    }

    private static int PartOf(SymbolResult r, string name) => r.Symbol.Parts.First(p => p.Pins.Any(x => x.Name == name)).Id;

    [Fact]
    public void A_split_keeps_each_group_whole_and_the_supplies_on_part_1()
    {
        // Si5344: the crystal's four pins (X1, XA, XB, X2) go on one part, and the grounds stay on
        // part 1 with the supply, however the left side is cut.
        var pins = new List<object>
        {
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "VDDA", role = "power.in" },
            new { number = "3", name = "GND", role = "ground" },
            new { number = "4", name = "GND", role = "ground" },
            new { number = "5", name = "GND", role = "ground" },
            new { number = "6", name = "X1", role = "clock.xtal", group = "XTAL" },
            new { number = "7", name = "XA", role = "clock.xtal", group = "XTAL" },
            new { number = "8", name = "XB", role = "clock.xtal", group = "XTAL" },
            new { number = "9", name = "X2", role = "clock.xtal", group = "XTAL" },
            new { number = "10", name = "IN0", role = "clock.in" },
            new { number = "11", name = "IN1", role = "clock.in" },
            new { number = "12", name = "RST", role = "control.reset" },
        };
        for (int i = 0; i < 8; i++)
        {
            pins.Add(new { number = $"{20 + i}", name = $"OUT{i}", role = "clock.out" });
        }

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 8 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(r!.Symbol.Parts.Count > 1);
        Assert.Single(new[] { "X1", "XA", "XB", "X2" }.Select(n => PartOf(r, n)).Distinct());
        Assert.Equal(PartOf(r, "IN0"), PartOf(r, "IN1"));
        Assert.All(r.Symbol.Parts.SelectMany(p => p.Pins.Where(x => x.Name is "GND" or "VDD" or "VDDA").Select(_ => p.Id)), id => Assert.Equal(1, id));
    }

    [Fact]
    public void Groups_move_to_the_shorter_side_before_a_part_is_added()
    {
        // Si4133: the VCO inductor pins, passive, move to the right, and the symbol fits one part.
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "EN", role = "control.enable" },
            new { number = "3", name = "L1A", role = "analog.in", electrical = "passive", group = "VCO1" },
            new { number = "4", name = "L1B", role = "analog.in", electrical = "passive", group = "VCO1" },
            new { number = "5", name = "L2A", role = "analog.in", electrical = "passive", group = "VCO2" },
            new { number = "6", name = "L2B", role = "analog.in", electrical = "passive", group = "VCO2" },
            new { number = "7", name = "GND", role = "ground" },
            new { number = "8", name = "GND", role = "ground" },
            new { number = "9", name = "AGND", role = "ground.analog" },
            new { number = "10", name = "OUT", role = "clock.out" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 8 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        SymbolPart part = Assert.Single(r!.Symbol.Parts);
        Assert.Equal(SymbolSide.Right, part.Pins.Single(p => p.Name == "L1A").Side);
        Assert.Equal(SymbolSide.Right, part.Pins.Single(p => p.Name == "L1B").Side);
        Assert.Equal(SymbolSide.Left, part.Pins.Single(p => p.Name == "VDD").Side);
        Assert.Equal(SymbolSide.Left, part.Pins.Single(p => p.Name == "AGND").Side);
        Assert.Contains(r.Notes, n => n.Contains("moved to the right to balance the sides", StringComparison.Ordinal));
    }

    [Fact]
    public void A_group_taller_than_a_part_is_split_without_splitting_a_net()
    {
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "VDD", role = "power.in" },
            new { number = "3", name = "VDD", role = "power.in" },
            new { number = "4", name = "VDDIO", role = "power.in" },
            new { number = "5", name = "VDDIO", role = "power.in" },
            new { number = "6", name = "VDDIO", role = "power.in" },
            new { number = "7", name = "OUT", role = "clock.out" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 4 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(2, r!.Symbol.Parts.Count);
        foreach (string net in new[] { "VDD", "VDDIO" })
        {
            Assert.Single(r.Symbol.Parts, p => p.Pins.Any(x => x.Name == net));
        }

        Assert.Contains(r.Notes, n => n.Contains("so it is split over parts 1 to 2", StringComparison.Ordinal));
    }

    [Fact]
    public void A_symbol_that_fits_one_part_balanced_is_not_split()
    {
        // TI LMX2571 (request 20261211-0110): two groups beside the supplies make the left side too
        // tall. One moved to the right, beside a port, fits one part; the split's row count, held
        // to fewer pins a side than the left has, gave up and sent the port to a second part.
        // (Passive pins: an input or output keeps its side, as the next test shows.)
        var pins = new List<object>
        {
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
        };
        for (int i = 0; i < 4; i++)
        {
            pins.Add(new { number = $"{3 + i}", name = $"A{i}", role = "analog.in", electrical = "passive", group = "A" });
            pins.Add(new { number = $"{7 + i}", name = $"B{i}", role = "analog.in", electrical = "passive", group = "B" });
        }

        for (int i = 0; i < 6; i++)
        {
            pins.Add(new { number = $"{11 + i}", name = $"PA{i}", role = "io.port" });
        }

        (SymbolResult? tall, _) = Generate(pins, new { maxPartHeight = 10000 });
        double height = Assert.Single(tall!.Symbol.Parts).Body.Height;

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPartHeight = height - 200 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        SymbolPart part = Assert.Single(r!.Symbol.Parts);
        Assert.True(part.Body.Height <= height - 200);
        Assert.Contains(r.Notes, n => n.Contains("so that the symbol fits one part", StringComparison.Ordinal));
        Assert.DoesNotContain(issues.All, i => i.Severity == IssueSeverity.Warning);
    }

    [Fact]
    public void Balancing_never_puts_an_input_on_the_right_or_an_output_on_the_left()
    {
        // TI LMK04828 (request 20261211-0150): balancing had moved clock inputs and input selects to
        // the output side. The same pins as above but inputs: they stay on the left, and the
        // symbol is split rather than balanced.
        var pins = new List<object>
        {
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
        };
        for (int i = 0; i < 4; i++)
        {
            pins.Add(new { number = $"{3 + i}", name = $"A{i}", role = "clock.in", group = "A" });
            pins.Add(new { number = $"{7 + i}", name = $"B{i}", role = "control.other", group = "B" });
        }

        for (int i = 0; i < 6; i++)
        {
            pins.Add(new { number = $"{11 + i}", name = $"OUT{i}", role = "clock.out" });
        }

        (SymbolResult? tall, _) = Generate(pins, new { maxPartHeight = 10000 });
        double height = Assert.Single(tall!.Symbol.Parts).Body.Height;

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPartHeight = height - 200 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        var drawn = r!.Symbol.AllPins.ToList();
        Assert.All(drawn.Where(p => p.Name[0] is 'A' or 'B'), p => Assert.Equal(SymbolSide.Left, p.Side));
        Assert.All(drawn.Where(p => p.Name.StartsWith("OUT", StringComparison.Ordinal)), p => Assert.Equal(SymbolSide.Right, p.Side));
        Assert.DoesNotContain(r.Notes, n => n.Contains("moved to the", StringComparison.Ordinal));
    }

    [Fact]
    public void An_spi_peripheral_s_bus_keeps_the_left_side_when_split()
    {
        // TI LMK03806 (request 20261211-0120): MICROWIRE LE, CLK and DATA on a peripheral stay on
        // the left, as inputs, however the sides are balanced.
        object[] pins =
        [
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "LE", role = "bus.spi" },
            new { number = "4", name = "CLK", role = "bus.spi" },
            new { number = "5", name = "DATA", role = "bus.spi" },
            new { number = "6", name = "OUT", role = "clock.out" },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 4, spi = "peripheral" });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.All(r!.Symbol.AllPins.Where(p => p.Name is "LE" or "CLK" or "DATA"), p => Assert.Equal(SymbolSide.Left, p.Side));
    }

    [Fact]
    public void A_role_s_groups_go_on_one_part_when_they_fit_one()
    {
        // TI LMK03806: twelve clock outputs in six pairs. Rather than fill part 1's right side a
        // pair at a time and leave the rest for part 2, all twelve go on the part with room for them.
        var pins = new List<object>
        {
            new { number = "1", name = "VDD", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
        };
        for (int i = 0; i < 14; i++)
        {
            pins.Add(new { number = $"{3 + i}", name = $"AIN{i}", role = "analog.in", placement = new { side = "left" } });
        }

        for (int i = 0; i < 7; i++)
        {
            pins.Add(new { number = $"{20 + i}", name = $"STAT{i}", role = "status.out" });
        }

        for (int i = 0; i < 12; i++)
        {
            pins.Add(new { number = $"{30 + i}", name = $"CLKout{i}", role = "clock.out", group = $"CLK{i / 2}" });
        }

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 18 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.True(r!.Symbol.Parts.Count > 1);
        Assert.Single(Enumerable.Range(0, 12).Select(i => PartOf(r, $"CLKout{i}")).Distinct());
        Assert.Equal(1, PartOf(r, "STAT0"));
    }

    [Fact]
    public void A_small_leftover_group_joins_an_earlier_part_and_the_control_pins_stay_on_part_1()
    {
        // TI LMK05028 (request 20261211-0130): the row count put the mode pins alone on a third
        // part, and the serial port and status pins after the clock outputs on part 2. As laid out,
        // part 1 has room for the control interface on part 1. Its six VDDO banks, each supply above
        // its outputs with a blank row between, take parts 2 and 3; HW_SW_CTRL goes with the mode pins
        // on part 2 (request 20261214-0030).
        var pins = new List<object>();
        int number = 1;
        void Add(string name, string role, string? group = null) =>
            pins.Add(group is null ? new { number = $"{number++}", name, role } : new { number = $"{number++}", name, role, group });
        foreach (string s in new[] { "IN0", "IN1", "IN2", "IN3", "XO", "TCXO", "APLL1", "APLL2", "DIG" })
        {
            Add($"VDD_{s}", "power.in", "VDD");
        }

        foreach (string s in new[] { "0", "1", "23", "45", "6", "7" })
        {
            Add($"VDDO_{s}", "power.in.io", "VDDO");
        }

        Add("PDN", "control.enable");
        Add("GPIO0/SYNCN", "control.other");
        Add("GND", "ground");
        Add("GPIO1/SCS", "bus.spi.cs", "SPI");
        Add("SCL/SCK", "bus.spi.sck", "SPI");
        Add("SDA/SDI", "bus.spi.mosi", "SPI");
        Add("GPIO2/SDO", "bus.spi.miso", "SPI");
        for (int i = 3; i <= 6; i++)
        {
            Add($"GPIO{i}", "io.port", "GPIO");
        }

        Add("STATUS0", "status.out", "STATUS");
        Add("STATUS1", "status.out", "STATUS");
        foreach (string s in new[] { "CAP_DIG", "CAP_APLL1", "LF1", "CAP_APLL2", "LF2" })
        {
            Add(s, "power.decouple", "CAP");
        }

        for (int i = 0; i < 4; i++)
        {
            Add($"IN{i}_P", "clock.in", $"IN{i}");
            Add($"IN{i}_N", "clock.in", $"IN{i}");
        }

        Add("TCXO_IN", "clock.in", "TCXO");
        Add("XO_P", "clock.in", "XO");
        Add("XO_N", "clock.in", "XO");
        Add("HW_SW_CTRL", "config.mode");
        foreach (string s in new[] { "0_0", "0_1", "1_0", "1_1" })
        {
            Add($"INSEL{s}", "config.mode", "INSEL");
        }

        for (int i = 0; i < 8; i++)
        {
            Add($"OUT{i}_P", "clock.out", $"OUT{i}");
            Add($"OUT{i}_N", "clock.out", $"OUT{i}");
        }

        (SymbolResult? r, IssueList issues) = Generate(pins, new { spi = "peripheral" });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        Assert.Equal(3, r!.Symbol.Parts.Count);
        Assert.All(r.Symbol.Parts, p => Assert.True(p.Body.Height <= 3000, $"part {p.Id} is {p.Body.Height} mil tall"));
        Assert.All(new[] { "GPIO1/SCS", "SCL/SCK", "SDA/SDI", "GPIO2/SDO", "STATUS0", "STATUS1", "PDN" }, n => Assert.Equal(1, PartOf(r, n)));
        Assert.All(new[] { "HW_SW_CTRL", "INSEL0_0", "IN0_P", "XO_N", "VDDO_0", "OUT0_P", "VDDO_23", "OUT3_N" }, n => Assert.Equal(2, PartOf(r, n)));
        Assert.All(new[] { "VDDO_45", "OUT4_P", "VDDO_7", "OUT7_N" }, n => Assert.Equal(3, PartOf(r, n)));
        Assert.Contains(r.Notes, n => n.Contains("part 3 carries the banks of VDDO_45, VDDO_6, VDDO_7", StringComparison.Ordinal));
    }

    [Fact]
    public void A_role_too_many_for_one_part_is_spread_evenly_in_whole_groups()
    {
        // TI LMK04828 (request 20261211-0150): 28 clock outputs in seven groups of four (DCLKout
        // with SDCLKout) fill two parts of their own, 16 and 12, rather than 24 and a lone 4, and
        // none goes on a left side.
        var pins = new List<object>
        {
            new { number = "1", name = "VCC", role = "power.in" },
            new { number = "2", name = "GND", role = "ground" },
            new { number = "3", name = "CLKin0", role = "clock.in" },
        };
        for (int i = 0; i < 14; i += 2)
        {
            foreach (string name in new[] { $"DCLKout{i}", $"DCLKout{i}*", $"SDCLKout{i + 1}", $"SDCLKout{i + 1}*" })
            {
                pins.Add(new { number = $"{pins.Count + 1}", name, role = "clock.out", group = $"CLKout{i}_{i + 1}" });
            }
        }

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 29 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        var outputs = r!.Symbol.AllPins.Where(p => p.Name.Contains("CLKout", StringComparison.Ordinal)).ToList();
        Assert.All(outputs, p => Assert.Equal(SymbolSide.Right, p.Side));
        var byPart = outputs.GroupBy(p => PartOf(r, p.Name)).OrderBy(g => g.Key).Select(g => g.Count()).ToList();
        Assert.Equal([16, 12], byPart);
        Assert.Equal(PartOf(r, "DCLKout6"), PartOf(r, "SDCLKout7*"));
        Assert.Equal(PartOf(r, "DCLKout8"), PartOf(r, "SDCLKout13*"));
        Assert.Contains(r.Notes, n => n.Contains("spread over 2 parts", StringComparison.Ordinal));
    }

    [Fact]
    public void A_full_part_1_moves_its_secondary_supplies_on_and_keeps_grounds_with_supplies()
    {
        // STM32F779 (request 20261211-0710): VDD, VCAP and VSS on part 1's left, too many for it;
        // VSS had gone to part 2 while VCAP stayed.
        var pins = new List<object>();
        int n = 0;
        string Next() => (++n).ToString(System.Globalization.CultureInfo.InvariantCulture);
        for (int i = 0; i < 8; i++)
        {
            pins.Add(new { number = Next(), name = "VDD", role = "power.in" });
        }

        pins.Add(new { number = Next(), name = "VCAP_1", role = "power.core" });
        pins.Add(new { number = Next(), name = "VCAP_2", role = "power.core" });
        pins.Add(new { number = Next(), name = "VDDA", role = "power.in.analog" });
        for (int i = 0; i < 12; i++)
        {
            pins.Add(new { number = Next(), name = "VSS", role = "ground" });
        }

        foreach (string port in new[] { "PA", "PB", "PC" })
        {
            for (int i = 0; i < 16; i++)
            {
                pins.Add(new { number = Next(), name = $"{port}{i}", role = "io.port", group = port, index = i });
            }
        }

        (SymbolResult? r, IssueList issues) = Generate(pins, new { maxPinsPerSide = 22 });
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        int Part(string name) => r!.Symbol.Parts.First(p => p.Pins.Any(x => x.Name == name)).Id;
        Assert.Equal(1, Part("VDD"));
        Assert.Equal(1, Part("VSS"));
        Assert.NotEqual(1, Part("VCAP_1"));
    }

    [Fact]
    public void Pins_of_one_name_stay_together_within_a_role()
    {
        // STM32U5 VFBGA (request 20261211-2215): VDDSMPS on H1-H4 had landed between the VDDCORE
        // balls G7 and H6, as one role's pins sorted by ball.
        object[] pins =
        [
            new { number = "G7", name = "VDDCORE", role = "power.in" },
            new { number = "H1", name = "VDDSMPS", role = "power.in" },
            new { number = "H2", name = "VDDSMPS", role = "power.in" },
            new { number = "H3", name = "VDDSMPS", role = "power.in" },
            new { number = "H4", name = "VDDSMPS", role = "power.in" },
            new { number = "H6", name = "VDDCORE", role = "power.in" },
            new { number = "J1", name = "VSS", role = "ground" },
            new { number = "J2", name = "PA0", role = "io.port", group = "PA", index = 0 },
        ];
        (SymbolResult? r, IssueList issues) = Generate(pins);
        Assert.False(issues.HasErrors, string.Join("; ", issues.All));
        List<string> down = [.. r!.Symbol.Parts.SelectMany(p => p.Pins).Where(p => p.Name.StartsWith("VDD", StringComparison.Ordinal))
            .OrderByDescending(p => p.Location.Y).Select(p => p.Name)];
        int last = down.LastIndexOf("VDDCORE"), firstSmps = down.IndexOf("VDDSMPS");
        Assert.True(last < firstSmps || down.IndexOf("VDDCORE") > down.LastIndexOf("VDDSMPS"), string.Join(", ", down));
    }
}
